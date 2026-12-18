using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[RequireComponent(typeof(Rigidbody2D))]
public class ToroController : MonoBehaviour
{
    private enum ToroState
    {
        Warning,
        Charge,
        Turn
    }

    [Header("Patrulla")]
    [SerializeField] private float chargeSpeed = 7.5f;
    [SerializeField] private float warningDuration = 1f;
    [SerializeField] private float turnDuration = 0.5f;
    [SerializeField] private int startingDirection = 1;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private string boundaryTag = "Limite";
    [SerializeField] private Camera patrolCamera;
    [SerializeField] private int passesPerSpeedIncrease = 5;
    [SerializeField] private float speedIncreasePerLevel = 0.75f;

    [Header("Animación")]
    [SerializeField] private Sprite[] warningFrames;
    [SerializeField] private Sprite[] movementFrames;
    [SerializeField] private float animationFramesPerSecond = 8f;

    private readonly HashSet<ToreroController> handledPlayers = new HashSet<ToreroController>();
    private readonly HashSet<ToreroController> scoredPlayers = new HashSet<ToreroController>();
    private Rigidbody2D body;
    private Collider2D toroCollider;
    private BoxCollider2D oleSensorCollider;
    private ToroOleSensor oleSensor;
    private int direction;
    private ToroState state;
    private float stateTimer;
    private float animationTimer;
    private int animationFrame;
    private int passesSinceSpeedIncrease;
    private Sprite[] currentAnimationFrames;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (patrolCamera == null)
            patrolCamera = Camera.main;

        toroCollider = FindBodyCollider();
        if (toroCollider == null && spriteRenderer != null && spriteRenderer.sprite != null)
        {
            BoxCollider2D autoCollider = gameObject.AddComponent<BoxCollider2D>();
            autoCollider.size = spriteRenderer.sprite.bounds.size;
            toroCollider = autoCollider;
            Debug.LogWarning("Se añadió un BoxCollider2D al toro para habilitar sus colisiones.", this);
        }

        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.useFullKinematicContacts = true;

        if (toroCollider == null)
            Debug.LogError("ToroController necesita un SpriteRenderer con un sprite para crear su collider.", this);

        CreateOleSensor();
        direction = startingDirection < 0 ? -1 : 1;
        if (TryGetPatrolBounds(out float leftEdge, out float rightEdge))
        {
            ToreroController player = FindFirstObjectByType<ToreroController>();
            Collider2D playerCollider = player != null ? player.GetComponentInChildren<Collider2D>() : null;
            float referenceX = playerCollider != null
                ? playerCollider.bounds.center.x
                : player != null ? player.transform.position.x : body.position.x;
            float leftDistance = Mathf.Abs(referenceX - leftEdge);
            float rightDistance = Mathf.Abs(referenceX - rightEdge);
            bool startAtRight = rightDistance > leftDistance;
            float spawnX = startAtRight ? rightEdge : leftEdge;
            bool spawnNeedsOffset = false;

            if (playerCollider != null && toroCollider != null)
            {
                float minimumDistance = toroCollider.bounds.extents.x + playerCollider.bounds.extents.x + 0.5f;
                bool leftIsSafe = leftDistance >= minimumDistance;
                bool rightIsSafe = rightDistance >= minimumDistance;

                if (leftIsSafe || rightIsSafe)
                    startAtRight = rightIsSafe && (!leftIsSafe || rightDistance >= leftDistance);
                else
                {
                    startAtRight = rightDistance >= leftDistance;
                    spawnX = referenceX + (startAtRight ? minimumDistance : -minimumDistance);
                    spawnNeedsOffset = true;
                    Debug.LogWarning("No cabe el toro junto al borde sin solaparse con el torero; se ha separado de él al aparecer.", this);
                }
            }

            direction = startAtRight ? -1 : 1;
            float startX = spawnNeedsOffset ? spawnX : (startAtRight ? rightEdge : leftEdge);
            body.position = new Vector2(startX, body.position.y);
        }
        else
        {
            Debug.LogError("ToroController necesita una Main Camera para limitar su recorrido a la pantalla.", this);
        }

        state = ToroState.Warning;
        stateTimer = 0f;
        UpdateFacing();
        SetAnimationFrames(warningFrames);
    }

    private void FixedUpdate()
    {
        switch (state)
        {
            case ToroState.Warning:
                stateTimer += Time.fixedDeltaTime;
                if (stateTimer >= warningDuration)
                    BeginCharge();
                break;

            case ToroState.Charge:
                Charge();
                break;

            case ToroState.Turn:
                stateTimer += Time.fixedDeltaTime;
                if (stateTimer >= turnDuration)
                    BeginWarning();
                break;
        }

        AnimateCurrentState();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider.tag == boundaryTag)
        {
            if (state == ToroState.Charge)
                BeginTurn(collision.collider.bounds.center.x > body.position.x);
            return;
        }

        HandlePlayer(collision.collider);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        ReleasePlayer(collision.collider);
    }

    private void HandlePlayer(Collider2D other)
    {
        ToreroController player = other.GetComponentInParent<ToreroController>();
        if (player == null || scoredPlayers.Contains(player) || !handledPlayers.Add(player))
            return;

        if (player.TryScoreOle())
        {
            scoredPlayers.Add(player);
            RegisterOle(player);
        }
        else
        {
            player.TakeHit();
            passesSinceSpeedIncrease = 0;
        }
    }

    private void ReleasePlayer(Collider2D other)
    {
        ToreroController player = other.GetComponentInParent<ToreroController>();
        if (player != null)
            handledPlayers.Remove(player);
    }

    private void UpdateFacing()
    {
        if (spriteRenderer != null)
            spriteRenderer.flipX = direction > 0;
    }

    private Collider2D FindBodyCollider()
    {
        foreach (Collider2D collider in GetComponentsInChildren<Collider2D>())
        {
            if (collider != null && !collider.isTrigger)
                return collider;
        }

        return null;
    }

    private void CreateOleSensor()
    {
        if (toroCollider == null)
            return;

        Transform sensorTransform = transform.Find("OleSensor");
        if (sensorTransform == null)
        {
            GameObject sensorObject = new GameObject("OleSensor");
            sensorTransform = sensorObject.transform;
            sensorTransform.SetParent(transform, false);
        }

        oleSensorCollider = sensorTransform.GetComponent<BoxCollider2D>();
        if (oleSensorCollider == null)
            oleSensorCollider = sensorTransform.gameObject.AddComponent<BoxCollider2D>();

        oleSensorCollider.isTrigger = true;
        Bounds bullBounds = toroCollider.bounds;
        Vector3 sensorCenter = bullBounds.center;
        sensorTransform.localPosition = transform.InverseTransformPoint(sensorCenter);

        Vector3 rootScale = transform.lossyScale;
        float scaleX = Mathf.Max(0.001f, Mathf.Abs(rootScale.x));
        float scaleY = Mathf.Max(0.001f, Mathf.Abs(rootScale.y));
        oleSensorCollider.size = new Vector2(
            bullBounds.size.x / scaleX,
            bullBounds.size.y / scaleY);

        oleSensor = sensorTransform.GetComponent<ToroOleSensor>();
        if (oleSensor == null)
            oleSensor = sensorTransform.gameObject.AddComponent<ToroOleSensor>();
        oleSensor.Initialize(this);
    }

    private bool TryGetPatrolBounds(out float leftEdge, out float rightEdge)
    {
        leftEdge = 0f;
        rightEdge = 0f;
        if (patrolCamera == null)
            return false;

        Vector3 viewportPosition = patrolCamera.WorldToViewportPoint(body.position);
        if (viewportPosition.z <= 0f)
            return false;

        float halfWidth = toroCollider != null
            ? toroCollider.bounds.extents.x
            : spriteRenderer != null ? spriteRenderer.bounds.extents.x : 0f;

        leftEdge = patrolCamera.ViewportToWorldPoint(
            new Vector3(0f, viewportPosition.y, viewportPosition.z)).x + halfWidth;
        rightEdge = patrolCamera.ViewportToWorldPoint(
            new Vector3(1f, viewportPosition.y, viewportPosition.z)).x - halfWidth;
        return leftEdge < rightEdge;
    }

    private void BeginCharge()
    {
        state = ToroState.Charge;
        stateTimer = 0f;
        SetAnimationFrames(movementFrames);
    }

    private void Charge()
    {
        float nextX = body.position.x + direction * chargeSpeed * Time.fixedDeltaTime;
        if (TryGetPatrolBounds(out float leftEdge, out float rightEdge))
        {
            if (nextX >= rightEdge)
            {
                body.MovePosition(new Vector2(rightEdge, body.position.y));
                BeginTurn(true);
                return;
            }

            if (nextX <= leftEdge)
            {
                body.MovePosition(new Vector2(leftEdge, body.position.y));
                BeginTurn(false);
                return;
            }
        }

        body.MovePosition(new Vector2(nextX, body.position.y));
    }

    private void BeginTurn(bool wallIsOnRight)
    {
        direction = wallIsOnRight ? -1 : 1;
        state = ToroState.Turn;
        stateTimer = 0f;
        UpdateFacing();
        SetAnimationFrames(warningFrames);
    }

    private void BeginWarning()
    {
        state = ToroState.Warning;
        stateTimer = 0f;
        SetAnimationFrames(warningFrames);
    }

    public void ReleaseOlePass(ToreroController player)
    {
        if (player != null)
        {
            scoredPlayers.Remove(player);
            SetPlayerOleCollision(player, false);
        }
    }

    public void SetPlayerOleCollision(ToreroController player, bool ignored)
    {
        if (player != null && toroCollider != null)
            player.SetToroCollisionIgnored(toroCollider, ignored);
    }

    private void SetAnimationFrames(Sprite[] frames)
    {
        currentAnimationFrames = frames;
        animationFrame = 0;
        animationTimer = 0f;
        if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[0] != null)
            spriteRenderer.sprite = frames[0];
    }

    private void AnimateCurrentState()
    {
        if (spriteRenderer == null || currentAnimationFrames == null || currentAnimationFrames.Length < 2)
            return;

        float frameDuration = 1f / Mathf.Max(1f, animationFramesPerSecond);
        animationTimer += Time.fixedDeltaTime;
        if (animationTimer < frameDuration)
            return;

        animationTimer -= frameDuration;
        animationFrame = (animationFrame + 1) % currentAnimationFrames.Length;
        if (currentAnimationFrames[animationFrame] != null)
            spriteRenderer.sprite = currentAnimationFrames[animationFrame];
    }

    public void TryAwardOle(ToreroController player)
    {
        if (player == null || toroCollider == null)
            return;

        if (!player.TryScoreOle())
            return;

        scoredPlayers.Add(player);
        RegisterOle(player);
    }

    private void RegisterOle(ToreroController player)
    {
        player.AwardPass();
        passesSinceSpeedIncrease++;
        if (passesPerSpeedIncrease > 0 && passesSinceSpeedIncrease >= passesPerSpeedIncrease)
        {
            chargeSpeed += speedIncreasePerLevel;
            passesSinceSpeedIncrease = 0;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer == null || spriteRenderer.sprite == null)
            return;

        string assetPath = AssetDatabase.GetAssetPath(spriteRenderer.sprite);
        string spriteName = spriteRenderer.sprite.name;
        int separator = spriteName.LastIndexOf('_');
        if (separator < 0)
            return;

        string framePrefix = spriteName.Substring(0, separator + 1);
        List<Sprite> frames = new List<Sprite>();
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            Sprite frame = asset as Sprite;
            if (frame != null && frame.name.StartsWith(framePrefix, StringComparison.Ordinal))
                frames.Add(frame);
        }

        frames.Sort((left, right) => GetFrameNumber(left.name).CompareTo(GetFrameNumber(right.name)));
        if (frames.Count > 0)
        {
            Sprite[] newWarningFrames = frames.GetRange(0, Mathf.Min(2, frames.Count)).ToArray();
            Sprite[] newMovementFrames = frames.Count > 2
                ? frames.GetRange(2, frames.Count - 2).ToArray()
                : newWarningFrames;

            if (!SameFrames(warningFrames, newWarningFrames) ||
                !SameFrames(movementFrames, newMovementFrames))
            {
                warningFrames = newWarningFrames;
                movementFrames = newMovementFrames;
                EditorUtility.SetDirty(this);
                if (gameObject.scene.IsValid())
                    EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
        }
    }

    private static bool SameFrames(Sprite[] current, Sprite[] expected)
    {
        if (current == null || current.Length != expected.Length)
            return false;

        for (int i = 0; i < current.Length; i++)
        {
            if (current[i] != expected[i])
                return false;
        }

        return true;
    }

    private static int GetFrameNumber(string frameName)
    {
        int separator = frameName.LastIndexOf('_');
        return separator >= 0 && int.TryParse(frameName.Substring(separator + 1), out int number)
            ? number
            : int.MaxValue;
    }
#endif
}
