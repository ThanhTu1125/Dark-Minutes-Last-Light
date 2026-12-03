using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Quản lý giao diện Pause_Panel theo trạng thái GameState.Paused từ GameManager.
/// Lưu ý: Phím Escape đã được xử lý tập trung tại GameManager.Update(), không lặp lại ở đây.
/// </summary>
public class PauseUIController : MonoBehaviour
{
    [Header("Tham chiếu UI")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button hubButton;

    [Header("Fallback khi chạy Scene không có GameManager")]
    [SerializeField] private string hubSceneName = "Hub";

    private GameManager subscribedGameManager;
    private bool isSubscribed;

    private void Awake()
    {
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        SubscribeToGameManager();
    }

    private void Start()
    {
        // Đảm bảo đăng ký được nếu GameManager khởi tạo sau OnEnable
        SubscribeToGameManager();
        BindButtons();

        if (subscribedGameManager != null)
        {
            HandleGameStateChanged(subscribedGameManager.CurrentState);
        }
        else if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromGameManager();
    }

    private void OnDestroy()
    {
        UnsubscribeFromGameManager();
        UnbindButtons();
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (pausePanel == null)
        {
            return;
        }

        bool shouldShow = newState == GameState.Paused;
        if (pausePanel.activeSelf != shouldShow)
        {
            pausePanel.SetActive(shouldShow);
        }
    }

    public void OnResumeClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResumeGame();
            return;
        }

        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
        Time.timeScale = 1f;
    }

    public void OnRestartClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartGame();
            return;
        }

        Time.timeScale = 1f;
        GameSessionData.ResetStats();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void OnHubClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnToHub();
            return;
        }

        Time.timeScale = 1f;
        GameSessionData.ResetStats();
        SceneManager.LoadScene(hubSceneName);
    }

    public void SetComponents(GameObject panel, Button resumeBtn, Button restartBtn, Button hubBtn)
    {
        UnbindButtons();
        pausePanel = panel;
        resumeButton = resumeBtn;
        restartButton = restartBtn;
        hubButton = hubBtn;
        BindButtons();
    }

    private void SubscribeToGameManager()
    {
        if (isSubscribed)
        {
            return;
        }

        GameManager gm = GameManager.Instance != null
            ? GameManager.Instance
            : FindFirstObjectByType<GameManager>();

        if (gm == null)
        {
            return;
        }

        subscribedGameManager = gm;
        subscribedGameManager.OnGameStateChanged += HandleGameStateChanged;
        isSubscribed = true;
    }

    private void UnsubscribeFromGameManager()
    {
        if (!isSubscribed)
        {
            return;
        }

        if (subscribedGameManager != null)
        {
            subscribedGameManager.OnGameStateChanged -= HandleGameStateChanged;
        }

        subscribedGameManager = null;
        isSubscribed = false;
    }

    private void BindButtons()
    {
        UnbindButtons();

        if (resumeButton != null) resumeButton.onClick.AddListener(OnResumeClicked);
        if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
        if (hubButton != null) hubButton.onClick.AddListener(OnHubClicked);
    }

    private void UnbindButtons()
    {
        if (resumeButton != null) resumeButton.onClick.RemoveListener(OnResumeClicked);
        if (restartButton != null) restartButton.onClick.RemoveListener(OnRestartClicked);
        if (hubButton != null) hubButton.onClick.RemoveListener(OnHubClicked);
    }
}
