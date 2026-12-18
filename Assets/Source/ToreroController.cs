using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[RequireComponent(typeof(Rigidbody2D))]
public class ToreroController : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 8f;
    [SerializeField] private float groundCheckRadius = 0.12f;
    [SerializeField] private LayerMask groundLayers = ~0;

    [Header("Vidas")]
    [SerializeField] private int startingLives = 3;
    [SerializeField] private float invulnerabilityDuration = 1f;
    [SerializeField] private float hitBlinkInterval = 0.1f;

    [Header("Referencias opcionales")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;
    [SerializeField] private string oleTrigger = "Spin";
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Sprite[] animationFrames;
    [SerializeField] private float idleFramesPerSecond = 2f;
    [SerializeField] private float movementFramesPerSecond = 10f;
    [SerializeField] private int hitAnimationStartFrame = 12;
    [SerializeField] private int hitAnimationEndFrame = 13;

    private readonly Collider2D[] groundHits = new Collider2D[8];
    private readonly HashSet<Collider2D> ignoredToroColliders = new HashSet<Collider2D>();
    private readonly List<Collider2D> toroCollidersToRestore = new List<Collider2D>();
    private Rigidbody2D body;
    private Collider2D playerCollider;
    private ContactFilter2D groundFilter;
    private float horizontalInput;
    private float nextDamageTime;
    private int jumpsUsed;
    private int lives;
    private float animationTimer;
    private float hitAnimationTimer;
    private float nextBlinkTime;
    private int animationFrame;
    private int hitAnimationFrame;
    private int animationRangeStart = -1;
    private int animationRangeEnd = -1;
    private bool isGrounded;
    private bool isOleActive;
    private bool isHitAnimation;
    private bool isFlashing;
    private bool isJumping;

    public int Lives => lives;
    public bool IsOleActive => isOleActive;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        playerCollider = GetComponentInChildren<Collider2D>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        groundFilter.SetLayerMask(groundLayers);
        groundFilter.useTriggers = false;
        lives = Mathf.Max(1, startingLives);

        if (playerCollider == null)
            Debug.LogError("ToreroController necesita un Collider2D en el objeto o en uno de sus hijos.", this);
    }

    private void Start()
    {
        if (gameManager != null)
            gameManager.SetLives(lives);
    }

    private void Update()
    {
        UpdateHitFlash();

        Keyboard keyboard = Keyboard.current;
        horizontalInput = 0f;
        if (keyboard != null)
        {
            if (keyboard.leftArrowKey.isPressed)
                horizontalInput -= 1f;
            if (keyboard.rightArrowKey.isPressed)
                horizontalInput += 1f;
        }

        if (spriteRenderer != null && Mathf.Abs(horizontalInput) > 0.01f)
            spriteRenderer.flipX = horizontalInput < 0f;

        if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            TryJump();

        UpdateSpriteAnimation();
    }

    private void FixedUpdate()
    {
        float horizontalVelocity = isHitAnimation ? 0f : horizontalInput * moveSpeed;
        body.linearVelocity = new Vector2(horizontalVelocity, body.linearVelocity.y);
        UpdateGrounded();
    }

    private void UpdateGrounded()
    {
        if (playerCollider == null)
            return;

        if (body.linearVelocity.y > 0.05f)
        {
            isGrounded = false;
            return;
        }

        Bounds bounds = playerCollider.bounds;
        Vector2 feet = new Vector2(bounds.center.x, bounds.min.y - groundCheckRadius * 0.5f);
        int hitCount = Physics2D.OverlapCircle(feet, groundCheckRadius, groundFilter, groundHits);
        isGrounded = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = groundHits[i];
            if (hit == null || hit.GetComponentInParent<ToreroController>() != null ||
                hit.GetComponentInParent<ToroController>() != null)
                continue;

            isGrounded = true;
            break;
        }

        if (isGrounded)
        {
            jumpsUsed = 0;
            isJumping = false;
            EndOleAfterLanding();
        }
    }

    private void TryJump()
    {
        if (isHitAnimation || lives <= 0 || jumpsUsed >= 2 || (jumpsUsed == 0 && !isGrounded))
            return;

        jumpsUsed++;
        isJumping = true;
        body.linearVelocity = new Vector2(body.linearVelocity.x, 0f);
        body.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);
        isOleActive = true;
        IgnoreToroCollisions();

        if (animator != null && animator.runtimeAnimatorController != null &&
            !string.IsNullOrEmpty(oleTrigger))
            animator.SetTrigger(oleTrigger);
    }

    private void UpdateSpriteAnimation()
    {
        if (isHitAnimation)
        {
            UpdateHitAnimation();
            return;
        }

        if (spriteRenderer == null || animationFrames == null || animationFrames.Length < 2)
            return;

        if (isJumping)
        {
            if (animationFrames.Length > 6 && animationFrames[6] != null &&
                (animationRangeStart != 6 || animationRangeEnd != 6))
            {
                animationRangeStart = 6;
                animationRangeEnd = 6;
                animationFrame = 6;
                animationTimer = 0f;
                spriteRenderer.sprite = animationFrames[6];
            }

            return;
        }

        int firstFrame;
        int lastFrame;
        float framesPerSecond;

        if (isOleActive && animationFrames.Length > 8)
        {
            firstFrame = 8;
            lastFrame = Mathf.Min(11, animationFrames.Length - 1);
            framesPerSecond = movementFramesPerSecond;
        }
        else if (!isGrounded && animationFrames.Length > 6)
        {
            firstFrame = 6;
            lastFrame = Mathf.Min(7, animationFrames.Length - 1);
            framesPerSecond = movementFramesPerSecond;
        }
        else if (Mathf.Abs(horizontalInput) > 0.01f && animationFrames.Length > 2)
        {
            firstFrame = 2;
            lastFrame = Mathf.Min(5, animationFrames.Length - 1);
            framesPerSecond = movementFramesPerSecond;
        }
        else
        {
            firstFrame = 0;
            lastFrame = Mathf.Min(1, animationFrames.Length - 1);
            framesPerSecond = idleFramesPerSecond;
        }

        if (animationRangeStart != firstFrame || animationRangeEnd != lastFrame)
        {
            animationRangeStart = firstFrame;
            animationRangeEnd = lastFrame;
            animationFrame = firstFrame;
            animationTimer = 0f;
            spriteRenderer.sprite = animationFrames[animationFrame];
        }

        float frameDuration = 1f / Mathf.Max(1f, framesPerSecond);
        animationTimer += Time.deltaTime;
        if (animationTimer < frameDuration)
            return;

        animationTimer -= frameDuration;
        animationFrame = animationFrame >= lastFrame ? firstFrame : animationFrame + 1;
        if (animationFrames[animationFrame] != null)
            spriteRenderer.sprite = animationFrames[animationFrame];
    }

    private void UpdateHitAnimation()
    {
        hitAnimationTimer += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(1f, movementFramesPerSecond);
        if (hitAnimationTimer < frameDuration)
            return;

        hitAnimationTimer -= frameDuration;
        if (hitAnimationFrame < hitAnimationEndFrame)
        {
            hitAnimationFrame++;
            if (animationFrames[hitAnimationFrame] != null)
                spriteRenderer.sprite = animationFrames[hitAnimationFrame];
            return;
        }

        isHitAnimation = false;
        animationRangeStart = -1;
        if (lives <= 0)
        {
            if (spriteRenderer != null)
                spriteRenderer.enabled = true;
            FinishGameOver();
        }
    }

    public bool TryScoreOle()
    {
        if (!isOleActive || playerCollider == null)
            return false;

        isOleActive = false;
        return true;
    }

    public void TakeHit()
    {
        if (lives <= 0 || Time.time < nextDamageTime)
            return;

        nextDamageTime = Time.time + invulnerabilityDuration;
        lives--;
        EndOle();

        if (gameManager != null)
            gameManager.SetLives(lives);

        isHitAnimation = lives <= 0 && HasFallAnimation();
        hitAnimationTimer = 0f;
        hitAnimationFrame = hitAnimationStartFrame;
        animationRangeStart = -1;
        isFlashing = lives > 0 && spriteRenderer != null && invulnerabilityDuration > 0f;
        nextBlinkTime = Time.time + Mathf.Max(0.03f, hitBlinkInterval);

        if (spriteRenderer != null)
            spriteRenderer.enabled = true;

        if (isHitAnimation && animationFrames[hitAnimationFrame] != null)
        {
            spriteRenderer.sprite = animationFrames[hitAnimationFrame];
            body.linearVelocity = new Vector2(0f, Mathf.Min(0f, body.linearVelocity.y));
        }
        else if (lives <= 0)
        {
            Debug.LogWarning("No hay una animación de caída válida; se finalizará la partida sin reproducirla.", this);
            FinishGameOver();
        }
    }

    private bool HasFallAnimation()
    {
        if (animationFrames == null || spriteRenderer == null ||
            hitAnimationStartFrame < 0 || hitAnimationEndFrame < hitAnimationStartFrame ||
            hitAnimationEndFrame >= animationFrames.Length)
            return false;

        for (int i = hitAnimationStartFrame; i <= hitAnimationEndFrame; i++)
        {
            if (animationFrames[i] == null)
                return false;
        }

        return true;
    }

    private void UpdateHitFlash()
    {
        if (!isFlashing || spriteRenderer == null)
            return;

        if (Time.time >= nextDamageTime)
        {
            isFlashing = false;
            spriteRenderer.enabled = true;
            animationRangeStart = -1;
            return;
        }

        if (Time.time < nextBlinkTime)
            return;

        spriteRenderer.enabled = !spriteRenderer.enabled;
        nextBlinkTime = Time.time + Mathf.Max(0.03f, hitBlinkInterval);
    }

    private void FinishGameOver()
    {
        enabled = false;
        body.simulated = false;

        if (gameManager != null)
            gameManager.GameOver();
        else
            Debug.LogError("Asigna un GameManager al ToreroController para gestionar el fin de partida.", this);
    }

    private void IgnoreToroCollisions()
    {
        ToroController[] toros = FindObjectsByType<ToroController>(FindObjectsSortMode.None);
        foreach (ToroController toro in toros)
        {
            if (toro != null)
                toro.SetPlayerOleCollision(this, true);
        }
    }

    private void EndOle()
    {
        isOleActive = false;
        foreach (Collider2D toroCollider in ignoredToroColliders)
        {
            if (playerCollider != null && toroCollider != null)
                Physics2D.IgnoreCollision(playerCollider, toroCollider, false);
        }

        ignoredToroColliders.Clear();
    }

    private void EndOleAfterLanding()
    {
        isOleActive = false;
        if (ignoredToroColliders.Count == 0)
            return;

        toroCollidersToRestore.Clear();
        foreach (Collider2D toroCollider in ignoredToroColliders)
        {
            if (toroCollider == null || playerCollider == null ||
                !playerCollider.bounds.Intersects(toroCollider.bounds))
                toroCollidersToRestore.Add(toroCollider);
        }

        foreach (Collider2D toroCollider in toroCollidersToRestore)
            SetToroCollisionIgnored(toroCollider, false);

        toroCollidersToRestore.Clear();
    }

    public void SetToroCollisionIgnored(Collider2D toroCollider, bool ignored)
    {
        if (playerCollider == null || toroCollider == null)
            return;

        Physics2D.IgnoreCollision(playerCollider, toroCollider, ignored);
        if (ignored)
            ignoredToroColliders.Add(toroCollider);
        else
            ignoredToroColliders.Remove(toroCollider);
    }

    public void AwardPass()
    {
        if (gameManager != null)
            gameManager.AddPassPoint();
    }

    private void OnDisable()
    {
        EndOle();
        isFlashing = false;
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;
    }

    private void OnDrawGizmosSelected()
    {
        Collider2D col = playerCollider != null ? playerCollider : GetComponentInChildren<Collider2D>();
        if (col == null)
            return;

        Bounds bounds = col.bounds;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            new Vector3(bounds.center.x, bounds.min.y - groundCheckRadius * 0.5f, 0f),
            groundCheckRadius);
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
            Sprite[] newFrames = frames.ToArray();
            if (!SameFrames(animationFrames, newFrames))
            {
                animationFrames = newFrames;
                EditorUtility.SetDirty(this);
                if (gameObject.scene.IsValid())
                    EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
        }
    }

    private static int GetFrameNumber(string frameName)
    {
        int separator = frameName.LastIndexOf('_');
        return separator >= 0 && int.TryParse(frameName.Substring(separator + 1), out int number)
            ? number
            : int.MaxValue;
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
#endif
}
