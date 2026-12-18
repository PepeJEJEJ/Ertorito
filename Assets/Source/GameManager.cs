using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [Header("Interfaz opcional")]
    [SerializeField] private Text scoreText;
    [SerializeField] private Text livesText;
    [SerializeField] private GameObject[] lifeIcons;
    [SerializeField] private GameObject oleMessage;
    [SerializeField] private float oleMessageDuration = 1f;
    [SerializeField] private GameObject gameOverPanel;

    [Header("Fin de partida")]
    [SerializeField] private bool pauseOnGameOver = true;
    [SerializeField] private bool restartSceneWhenNoPanel = true;
    [SerializeField] private float restartDelay = 1f;

    private int score;
    private Coroutine oleRoutine;
    private Transform oleTransform;
    private SpriteRenderer oleSpriteRenderer;
    private Vector3 oleOriginalPosition;
    private Vector3 oleOriginalScale;
    private Color oleOriginalColor;

    private void Awake()
    {
        score = 0;
        if (scoreText == null || livesText == null)
            CreateHudDisplay();

        if (oleMessage == null)
            oleMessage = GameObject.Find("YOLEIH_0");

        if (oleMessage != null)
        {
            oleTransform = oleMessage.transform;
            oleSpriteRenderer = oleMessage.GetComponentInChildren<SpriteRenderer>(true);
            oleOriginalPosition = oleTransform.localPosition;
            oleOriginalScale = oleTransform.localScale;
            if (oleSpriteRenderer != null)
                oleOriginalColor = oleSpriteRenderer.color;
            oleMessage.SetActive(false);
        }

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        UpdateScoreDisplay();
        UpdateLivesDisplay(0);
    }

    public void SetLives(int lives)
    {
        if (lifeIcons != null)
        {
            for (int i = 0; i < lifeIcons.Length; i++)
            {
                if (lifeIcons[i] != null)
                    lifeIcons[i].SetActive(i < lives);
            }
        }

        UpdateLivesDisplay(lives);
    }

    public void AddPassPoint()
    {
        AddPoints(2);
        ShowOle();
    }

    public void ShowOle()
    {
        if (oleMessage == null)
            return;

        if (oleRoutine != null)
            StopCoroutine(oleRoutine);

        oleRoutine = StartCoroutine(ShowOleForDuration());
    }

    public void GameOver()
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            if (pauseOnGameOver)
                Time.timeScale = 0f;
            return;
        }

        if (!restartSceneWhenNoPanel)
        {
            Debug.LogWarning("No hay panel de Game Over asignado y el reinicio automático está desactivado.", this);
            return;
        }

        if (SceneManager.GetActiveScene().buildIndex < 0)
        {
            Debug.LogError("Añade la escena actual a Build Settings para poder reiniciarla automáticamente.", this);
            return;
        }

        Invoke(nameof(RestartGame), Mathf.Max(0f, restartDelay));
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex < 0)
        {
            Debug.LogError("No se puede reiniciar: la escena actual no está en Build Settings.", this);
            return;
        }

        SceneManager.LoadScene(activeScene.buildIndex);
    }

    private IEnumerator ShowOleForDuration()
    {
        float duration = Mathf.Max(0.15f, oleMessageDuration);
        float elapsed = 0f;
        if (oleTransform != null)
            oleTransform.localScale = oleOriginalScale * 0.55f;
        if (oleSpriteRenderer != null)
        {
            Color color = oleOriginalColor;
            color.a = 1f;
            oleSpriteRenderer.color = color;
        }

        oleMessage.SetActive(true);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float scale = progress < 0.2f
                ? Mathf.Lerp(0.55f, 1.12f, progress / 0.2f)
                : progress < 0.4f
                    ? Mathf.Lerp(1.12f, 1f, (progress - 0.2f) / 0.2f)
                    : 1f;

            if (oleTransform != null)
            {
                oleTransform.localScale = oleOriginalScale * scale;
                oleTransform.localPosition = oleOriginalPosition + Vector3.up * (0.25f * progress);
            }

            if (oleSpriteRenderer != null && progress > 0.75f)
            {
                Color color = oleOriginalColor;
                color.a = 1f - (progress - 0.75f) / 0.25f;
                oleSpriteRenderer.color = color;
            }

            yield return null;
        }

        oleMessage.SetActive(false);
        if (oleTransform != null)
        {
            oleTransform.localPosition = oleOriginalPosition;
            oleTransform.localScale = oleOriginalScale;
        }
        if (oleSpriteRenderer != null)
            oleSpriteRenderer.color = oleOriginalColor;
        oleRoutine = null;
    }

    private void UpdateScoreDisplay()
    {
        if (scoreText != null)
            scoreText.text = "Puntos: " + score;
    }

    private void AddPoints(int points)
    {
        score += points;
        UpdateScoreDisplay();
    }

    private void UpdateLivesDisplay(int lives)
    {
        if (livesText != null)
            livesText.text = "Vidas: " + lives;
    }

    private void CreateHudDisplay()
    {
        Canvas canvas = scoreText != null ? scoreText.GetComponentInParent<Canvas>() : null;
        if (canvas == null && livesText != null)
            canvas = livesText.GetComponentInParent<Canvas>();

        if (canvas == null)
        {
            GameObject canvasObject = new GameObject("GameHudCanvas");
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasObject.AddComponent<GraphicRaycaster>();
        }

        if (scoreText == null)
            scoreText = CreateHudText(canvas.transform, "ScoreText", "Puntos: 0", -24f);
        if (livesText == null)
            livesText = CreateHudText(canvas.transform, "LivesText", "Vidas: 0", -68f);
    }

    private static Text CreateHudText(Transform parent, string objectName, string initialText, float topOffset)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(0f, 1f);
        textRect.pivot = new Vector2(0f, 1f);
        textRect.anchoredPosition = new Vector2(24f, topOffset);
        textRect.sizeDelta = new Vector2(300f, 60f);

        Text text = textObject.GetComponent<Text>();
        text.text = initialText;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 36;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1f, -1f);

        return text;
    }
}
