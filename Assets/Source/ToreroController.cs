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

    [Header("Referencias opcionales")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;
    [SerializeField] private string oleTrigger = "Spin";
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Sprite[] animationFrames;
    [SerializeField] private float idleFramesPerSecond = 2f;
    [SerializeField] private float movementFramesPerSecond = 10f;

    private readonly Collider2D[] groundHits = new Collider2D[8];
    private Rigidbody2D body;
    private Collider2D playerCollider;
    private ContactFilter2D groundFilter;
    private float horizontalInput;
    private float nextDamageTime;
    private int jumpsUsed;
    private int lives;
    private float animationTimer;
    private int animationFrame;
    private int animationRangeStart = -1;
    private int animationRangeEnd = -1;
    private bool isGrounded;
    private bool isOleActive;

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
        body.linearVelocity = new Vector2(horizontalInput * moveSpeed, body.linearVelocity.y);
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
            isOleActive = false;
        }
    }

    private void TryJump()
    {
        if (jumpsUsed >= 2 || (jumpsUsed == 0 && !isGrounded))
            return;

        jumpsUsed++;
        body.linearVelocity = new Vector2(body.linearVelocity.x, 0f);
        body.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);

        if (jumpsUsed == 2)
        {
            isOleActive = true;
            if (animator != null && animator.runtimeAnimatorController != null &&
                !string.IsNullOrEmpty(oleTrigger))
                animator.SetTrigger(oleTrigger);

            if (gameManager != null)
                gameManager.ShowOle();
        }
    }

    private void UpdateSpriteAnimation()
    {
        if (spriteRenderer == null || animationFrames == null || animationFrames.Length < 2)
            return;

        int firstFrame;
        int lastFrame;
        float framesPerSecond;

        if (isOleActive && animationFrames.Length > 8)
        {
            firstFrame = 8;
            lastFrame = Mathf.Min(13, animationFrames.Length - 1);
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

    public bool TryScoreOle(Bounds toroBounds)
    {
        if (!isOleActive || playerCollider == null || body.linearVelocity.y > 0.15f)
            return false;

        if (playerCollider.bounds.center.y <= toroBounds.center.y)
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

        if (gameManager != null)
            gameManager.SetLives(lives);

        if (lives > 0)
            return;

        enabled = false;
        body.simulated = false;

        if (gameManager != null)
            gameManager.GameOver();
        else
            Debug.LogError("Asigna un GameManager al ToreroController para gestionar el fin de partida.", this);
    }

    public void AwardPass()
    {
        if (gameManager != null)
            gameManager.AddPassPoint();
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
