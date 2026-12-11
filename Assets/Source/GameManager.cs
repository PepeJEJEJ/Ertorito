using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [Header("Interfaz opcional")]
    [SerializeField] private Text scoreText;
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

    private void Awake()
    {
        score = 0;
        if (oleMessage != null)
            oleMessage.SetActive(false);
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        UpdateScoreDisplay();
    }

    public void SetLives(int lives)
    {
        if (lifeIcons == null)
            return;

        for (int i = 0; i < lifeIcons.Length; i++)
        {
            if (lifeIcons[i] != null)
                lifeIcons[i].SetActive(i < lives);
        }
    }

    public void AddPassPoint()
    {
        score++;
        UpdateScoreDisplay();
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
        oleMessage.SetActive(true);
        yield return new WaitForSeconds(oleMessageDuration);
        oleMessage.SetActive(false);
        oleRoutine = null;
    }

    private void UpdateScoreDisplay()
    {
        if (scoreText != null)
            scoreText.text = "Pases: " + score;
    }
}
