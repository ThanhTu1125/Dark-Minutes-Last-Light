using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

public class GameOverUIController : MonoBehaviour
{
    [Header("Tham chiếu Đối tượng")]
    [SerializeField] private PlayerStatus playerStatus;
    [SerializeField] private HUDController hudController;
    [SerializeField] private GameTimer gameTimer;

    [Header("Bảng Thất Bại (Defeat Panel)")]
    [SerializeField] private GameObject defeatPanel;
    [SerializeField] private TextMeshProUGUI defeatTimeText;
    [SerializeField] private TextMeshProUGUI defeatKillCountText;
    [SerializeField] private TextMeshProUGUI defeatLevelText;
    [SerializeField] private Button defeatRetryBtn;
    [SerializeField] private Button defeatHubBtn;
    [SerializeField] private TextMeshProUGUI defeatRewardText;

    [Header("Bảng Chiến Thắng (Victory Panel)")]
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private TextMeshProUGUI victoryTimeText;
    [SerializeField] private TextMeshProUGUI victoryKillCountText;
    [SerializeField] private TextMeshProUGUI victoryLevelText;
    [SerializeField] private Button victoryRetryBtn;
    [SerializeField] private Button victoryHubBtn;
    [SerializeField] private TextMeshProUGUI victoryRewardText;

    [Header("Cài đặt")]
    [SerializeField] private float targetSurvivalSeconds = 1200f; // Fallback khi không có GameTimer
    [SerializeField] private bool enableDebugHotkeys = true;

    private bool isGameOver = false;
    private bool isSubscribedToGameManager = false;
    private bool isSubscribedToFallbackPlayerDeath = false;

    public bool IsGameOver => isGameOver;

    private void Awake()
    {
        if (playerStatus == null) playerStatus = FindFirstObjectByType<PlayerStatus>();
        if (hudController == null) hudController = FindFirstObjectByType<HUDController>();
        if (gameTimer == null) gameTimer = GameTimer.Instance != null ? GameTimer.Instance : FindFirstObjectByType<GameTimer>();
    }

    private void Start()
    {
        if (gameTimer == null)
        {
            gameTimer = GameTimer.Instance != null ? GameTimer.Instance : FindFirstObjectByType<GameTimer>();
        }

        // Ẩn cả 2 bảng khi mới vào trận
        if (defeatPanel != null) defeatPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);

        // Ưu tiên nhận trạng thái GameOver / Victory tập trung từ GameManager (TV2)
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            isSubscribedToGameManager = true;
        }
        else if (playerStatus != null)
        {
            // Fallback chỉ dùng khi chạy scene test độc lập không có GameManager
            playerStatus.OnDied += OnPlayerDiedFallback;
            isSubscribedToFallbackPlayerDeath = true;
        }

        // Gán sự kiện click cho các nút
        if (defeatRetryBtn != null) defeatRetryBtn.onClick.AddListener(OnRetryClicked);
        if (defeatHubBtn != null) defeatHubBtn.onClick.AddListener(OnHubClicked);
        if (victoryRetryBtn != null) victoryRetryBtn.onClick.AddListener(OnRetryClicked);
        if (victoryHubBtn != null) victoryHubBtn.onClick.AddListener(OnHubClicked);
    }

    private void OnDestroy()
    {
        if (isSubscribedToGameManager && GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            isSubscribedToGameManager = false;
        }

        if (isSubscribedToFallbackPlayerDeath && playerStatus != null)
        {
            playerStatus.OnDied -= OnPlayerDiedFallback;
            isSubscribedToFallbackPlayerDeath = false;
        }
    }

    private void Update()
    {
        if (isGameOver) return;

        // Chỉ dùng fallback kiểm tra Victory khi Scene không có GameTimer
        if (gameTimer == null)
        {
            if (hudController != null)
            {
                GameSessionData.SurvivalTime = hudController.CurrentSurvivalTime;
            }

            if (GameSessionData.SurvivalTime >= targetSurvivalSeconds)
            {
                TriggerVictory();
            }
        }

        // Phím tắt Debug để kiểm tra nhanh giao diện
        if (enableDebugHotkeys && Keyboard.current != null)
        {
            // Phím K: Test ngay màn hình Thất bại (Defeat) qua GameManager
            if (Keyboard.current.kKey.wasPressedThisFrame)
            {
                Debug.Log("<color=red>[DEBUG]</color> Mở thử Màn hình Thất bại (Phím K)");
                TriggerDefeat();
            }

            // Phím V: Test ngay màn hình Chiến thắng (Victory) qua GameManager
            if (Keyboard.current.vKey.wasPressedThisFrame)
            {
                Debug.Log("<color=green>[DEBUG]</color> Mở thử Màn hình Chiến thắng (Phím V)");
                TriggerVictory();
            }
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (newState == GameState.Victory)
        {
            ShowVictoryPanel();
        }
        else if (newState == GameState.GameOver)
        {
            ShowDefeatPanel();
        }
        else if (newState == GameState.Playing || newState == GameState.BossPhase)
        {
            isGameOver = false;
            if (defeatPanel != null) defeatPanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
        }
    }

    private void OnPlayerDiedFallback()
    {
        if (isGameOver) return;
        StartCoroutine(ShowDefeatWithDelay(1.2f));
    }

    private IEnumerator ShowDefeatWithDelay(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        TriggerDefeat();
    }

    public void TriggerDefeat()
    {
        if (isGameOver) return;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.IsCombatActive)
            {
                GameManager.Instance.GameOver();
            }
            return;
        }

        ShowDefeatPanel();
    }

    public void TriggerVictory()
    {
        if (isGameOver) return;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.IsCombatActive)
            {
                GameManager.Instance.Victory();
            }
            return;
        }

        ShowVictoryPanel();
    }

    private void ShowDefeatPanel()
    {
        if (isGameOver) return;
        isGameOver = true;

        Time.timeScale = 0f;

        float elapsed = GetCurrentSurvivalTime();
        GameSessionData.SurvivalTime = elapsed;
        RunRewardSummary reward = SettleAndFormatMetaReward(false);

        if (defeatTimeText != null)
        {
            defeatTimeText.text = $"THỜI GIAN SỐNG: <color=#FFAA00>{GameTimer.FormatTime(elapsed)}</color>";
        }

        if (defeatKillCountText != null)
        {
            defeatKillCountText.text = $"QUÁI ĐÃ TIÊU DIỆT: <color=#FF4444>{GameSessionData.EnemiesKilled}</color>";
        }

        if (defeatLevelText != null)
        {
            int lvl = playerStatus != null ? playerStatus.currentLevel : 1;
            defeatLevelText.text = $"CẤP ĐỘ ĐẠT ĐƯỢC: <color=#00EEFF>CẤP {lvl}</color>";
        }

        if (defeatRewardText != null)
        {
            defeatRewardText.text = BuildRewardDisplayString(reward);
        }

        if (defeatPanel != null)
        {
            defeatPanel.SetActive(true);
        }
    }

    private void ShowVictoryPanel()
    {
        if (isGameOver) return;
        isGameOver = true;

        Time.timeScale = 0f;

        float totalTime = gameTimer != null
            ? gameTimer.SurvivalDuration
            : GetCurrentSurvivalTime();
        RunRewardSummary reward = SettleAndFormatMetaReward(true);

        if (victoryTimeText != null)
        {
            victoryTimeText.text = $"TỔNG THỜI GIAN: <color=#00FF88>{GameTimer.FormatTime(totalTime)} (HOÀN THÀNH)</color>";
        }

        if (victoryKillCountText != null)
        {
            victoryKillCountText.text = $"QUÁI ĐÃ TIÊU DIỆT: <color=#FFAA00>{GameSessionData.EnemiesKilled}</color>";
        }

        if (victoryLevelText != null)
        {
            int lvl = playerStatus != null ? playerStatus.currentLevel : 1;
            victoryLevelText.text = $"CẤP ĐỘ HOÀN THÀNH: <color=#00EEFF>CẤP {lvl}</color>";
        }

        if (victoryRewardText != null)
        {
            victoryRewardText.text = BuildRewardDisplayString(reward);
        }

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(true);
        }
    }

    private float GetCurrentSurvivalTime()
    {
        if (gameTimer != null) return gameTimer.ElapsedTime;
        if (hudController != null) return hudController.CurrentSurvivalTime;
        return GameSessionData.SurvivalTime;
    }

    public void OnRetryClicked()
    {
        Debug.Log("Chơi lại trận đấu...");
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
        Debug.Log("Quay về Hub...");
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnToHub();
            return;
        }

        Time.timeScale = 1f;
        GameSessionData.ResetStats();
        SceneManager.LoadScene("Hub");
    }

    private RunRewardSummary SettleAndFormatMetaReward(bool isVictory)
    {
        if (MetaProgressionApplier.Instance != null)
        {
            return MetaProgressionApplier.Instance.EnsureRunSettled(isVictory);
        }

        return new RunRewardSummary(
            GameSessionData.LastRunShardsEarned,
            GameSessionData.LastRunUnlockedDarkness,
            GameSessionData.LastRunNewHighestDarkness,
            GameSessionData.SelectedDarkness,
            isVictory,
            SaveManager.Current.soulShards
        );
    }

    private static string BuildRewardDisplayString(RunRewardSummary reward)
    {
        string baseLine = $"NHẬN THƯỞNG: <color=#BB88FF>+{reward.ShardsEarned} SOUL SHARDS</color>  |  DARKNESS {reward.DarknessCleared}";
        if (reward.UnlockedNewDarkness)
        {
            return $"{baseLine}\n<color=#FFD700>★ ĐÃ MỞ KHÓA DARKNESS {reward.NewHighestDarkness}! ★</color>";
        }
        return baseLine;
    }

    public void SetRewardTexts(TextMeshProUGUI defeatReward, TextMeshProUGUI victoryReward)
    {
        defeatRewardText = defeatReward;
        victoryRewardText = victoryReward;
    }

    public void SetComponents(
        GameObject dPanel, TextMeshProUGUI dTime, TextMeshProUGUI dKills, TextMeshProUGUI dLvl, Button dRetry, Button dHub,
        GameObject vPanel, TextMeshProUGUI vTime, TextMeshProUGUI vKills, TextMeshProUGUI vLvl, Button vRetry, Button vHub)
    {
        defeatPanel = dPanel;
        defeatTimeText = dTime;
        defeatKillCountText = dKills;
        defeatLevelText = dLvl;
        defeatRetryBtn = dRetry;
        defeatHubBtn = dHub;

        victoryPanel = vPanel;
        victoryTimeText = vTime;
        victoryKillCountText = vKills;
        victoryLevelText = vLvl;
        victoryRetryBtn = vRetry;
        victoryHubBtn = vHub;
    }
}
