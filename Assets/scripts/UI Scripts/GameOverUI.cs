using UnityEngine;
using UnityEngine.SceneManagement;

public class GameOverUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject[] hideOnGameOver;
    [SerializeField] private MonoBehaviour[] disableOnGameOver;

    [Header("Options")]
    [SerializeField] private bool pauseOnGameOver = true;

    private float defaultFixedDeltaTime;
    private bool isRestarting = false;

    void Awake()
    {
        defaultFixedDeltaTime = Time.timeScale > 0f
            ? Time.fixedDeltaTime / Time.timeScale
            : 0.02f;

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
    }

    void OnEnable()
    {
        if (playerHealth == null) return;
        playerHealth.OnDeath += HandleDeath;
    }

    void OnDisable()
    {
        if (playerHealth == null) return;
        playerHealth.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        if (hideOnGameOver != null)
        {
            foreach (GameObject obj in hideOnGameOver)
            {
                if (obj != null) obj.SetActive(false);
            }
        }

        if (disableOnGameOver != null)
        {
            foreach (MonoBehaviour script in disableOnGameOver)
            {
                if (script != null) script.enabled = false;
            }
        }

        if (pauseOnGameOver)
        {
            Time.timeScale = 0f;
        }
    }

    public void RestartGame()
    {
        if (isRestarting) return;
        isRestarting = true;

        Time.timeScale = 1f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
