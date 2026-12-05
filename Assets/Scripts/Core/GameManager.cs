using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Cấu hình khởi chạy & Điều khiển")]
    [Tooltip("Bật khi GameManager đặt trong GameScene để tự chuyển sang Playing sau khi các hệ thống đăng ký event ở OnEnable.")]
    [SerializeField] private bool autoStartOnSceneLoad = true;
    [Tooltip("Cho phép nhấn phím Escape để bật/tắt trạng thái Paused khi đang Playing.")]
    [SerializeField] private bool allowEscapeToPause = true;
    [Tooltip("Bật để nạp lại Scene sau khi reset toàn bộ hệ thống (đảm bảo hồi sinh Player/Weapon/Map sạch 100%).")]
    [SerializeField] private bool reloadSceneOnRestart = true;
    [SerializeField] private string hubSceneName = "Hub";

    [Header("Tham chiếu Hệ thống (Tự tìm nếu để trống)")]
    [SerializeField] private PlayerStatus playerStatus;
    [SerializeField] private XPSystem xpSystem;
    [SerializeField] private UpgradeSystem upgradeSystem;
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private GameTimer gameTimer;
    [SerializeField] private ObjectPoolManager objectPoolManager;
    [SerializeField] private HUDController hudController;
    [SerializeField] private BossPhaseManager bossPhaseManager;
    [SerializeField] private BossArenaController bossArenaController;
    [SerializeField] private BossHealthBarUI bossHealthBarUI;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private MetaProgressionApplier metaProgressionApplier;

    [Header("Debug")]
    [SerializeField] private bool enableStateLogs = true;

    private bool isSubscribedToPlayerDeath;
    private bool isRestarting;
    private GameState resumeCombatState = GameState.Playing;
    private WeaponController weaponController;

    public GameState CurrentState { get; private set; } = GameState.MainMenu;

    public bool IsBossPhase => CurrentState == GameState.BossPhase;
    public bool IsCombatActive => CurrentState == GameState.Playing || CurrentState == GameState.BossPhase;
    public bool IsPlaying => IsCombatActive;
    public bool IsGameEnded => CurrentState == GameState.GameOver || CurrentState == GameState.Victory;

    public event Action<GameState> OnGameStateChanged;
    public event Action OnGameRestarting;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CurrentState = GameState.MainMenu;
        resumeCombatState = GameState.Playing;
        Time.timeScale = 1f;
        isRestarting = false;

        // Đảm bảo trận đấu mới không mang dữ liệu tồn dư từ trận trước
        GameSessionData.ResetStats();
        ResolveSystemReferences();
    }

    private void OnEnable()
    {
        ResolveSystemReferences();
        SubscribePlayerDeathEvent();
    }

    private void Start()
    {
        ResolveSystemReferences();
        SubscribePlayerDeathEvent();

        if (autoStartOnSceneLoad && CurrentState == GameState.MainMenu)
        {
            StartGame();
        }
    }

    private void Update()
    {
        if (allowEscapeToPause && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsCombatActive || CurrentState == GameState.Paused)
            {
                TogglePause();
            }
        }
    }

    private void OnDisable()
    {
        UnsubscribePlayerDeathEvent();
    }

    private void OnDestroy()
    {
        UnsubscribePlayerDeathEvent();

        if (Instance == this)
        {
            // Khôi phục Time.timeScale để tránh đóng băng scene khi chuyển về MainMenu/Hub hoặc Reload
            Time.timeScale = 1f;
            Instance = null;
        }
    }

    /// <summary>
    /// Chuyển trạng thái game nếu hợp lệ. Không phát event nếu trạng thái không đổi hoặc chuyển đổi bị cấm.
    /// </summary>
    public bool ChangeState(GameState newState)
    {
        if (CurrentState == newState)
        {
            return false;
        }

        if (!IsValidTransition(CurrentState, newState))
        {
            if (enableStateLogs)
            {
                Debug.LogWarning($"[GameManager] Chuyển trạng thái không hợp lệ: {CurrentState} -> {newState}");
            }
            return false;
        }

        GameState previousState = CurrentState;
        CurrentState = newState;

        if (newState == GameState.Playing || newState == GameState.BossPhase)
        {
            resumeCombatState = newState;
        }

        bool shouldPauseTime =
            newState == GameState.Paused ||
            newState == GameState.LevelUp ||
            newState == GameState.GameOver ||
            newState == GameState.Victory;

        Time.timeScale = shouldPauseTime ? 0f : 1f;

        if (enableStateLogs)
        {
            Debug.Log($"[GameManager] State: {previousState} -> {CurrentState} | Time.timeScale = {Time.timeScale}");
        }

        OnGameStateChanged?.Invoke(CurrentState);
        return true;
    }

    private bool IsValidTransition(GameState from, GameState to)
    {
        return from switch
        {
            GameState.MainMenu => to == GameState.Playing,

            GameState.Playing => to == GameState.Paused
                              || to == GameState.LevelUp
                              || to == GameState.BossPhase
                              || to == GameState.GameOver
                              || to == GameState.Victory
                              || to == GameState.MainMenu,

            GameState.BossPhase => to == GameState.Paused
                                || to == GameState.LevelUp
                                || to == GameState.Playing
                                || to == GameState.GameOver
                                || to == GameState.Victory
                                || to == GameState.MainMenu,

            GameState.Paused => to == GameState.Playing
                             || to == GameState.BossPhase
                             || to == GameState.MainMenu,

            // Trong lúc chọn Upgrade (LevelUp) quay lại trạng thái chiến đấu trước đó hoặc thoát về MainMenu
            GameState.LevelUp => to == GameState.Playing
                              || to == GameState.BossPhase
                              || to == GameState.MainMenu,

            // Đã kết thúc trận (GameOver/Victory) tuyệt đối không chuyển chéo sang trạng thái kết thúc còn lại
            GameState.GameOver => to == GameState.Playing
                               || to == GameState.MainMenu,

            GameState.Victory => to == GameState.Playing
                              || to == GameState.MainMenu,

            _ => false
        };
    }

    public void StartGame() => ChangeState(GameState.Playing);

    public bool EnterBossPhase()
    {
        if (CurrentState == GameState.Playing)
        {
            return ChangeState(GameState.BossPhase);
        }

        return false;
    }

    public void PauseGame()
    {
        if (IsCombatActive)
        {
            ChangeState(GameState.Paused);
        }
    }

    public void ResumeGame()
    {
        if (CurrentState == GameState.Paused)
        {
            GameState target = resumeCombatState == GameState.BossPhase ? GameState.BossPhase : GameState.Playing;
            ChangeState(target);
        }
    }

    public void TogglePause()
    {
        if (IsCombatActive)
        {
            PauseGame();
        }
        else if (CurrentState == GameState.Paused)
        {
            ResumeGame();
        }
    }

    public void EnterLevelUp()
    {
        if (IsCombatActive)
        {
            ChangeState(GameState.LevelUp);
        }
    }

    public void ExitLevelUp()
    {
        if (CurrentState == GameState.LevelUp)
        {
            GameState target = resumeCombatState == GameState.BossPhase ? GameState.BossPhase : GameState.Playing;
            ChangeState(target);
        }
    }

    public void GameOver()
    {
        if (IsGameEnded)
        {
            return;
        }

        if (IsCombatActive)
        {
            ChangeState(GameState.GameOver);
        }
    }

    public void Victory()
    {
        if (IsGameEnded)
        {
            return;
        }

        if (IsCombatActive)
        {
            ChangeState(GameState.Victory);
        }
    }

    public void ReturnToMainMenu()
    {
        ChangeState(GameState.MainMenu);
    }

    /// <summary>
    /// Reset toàn bộ dữ liệu các hệ thống TV2 về trạng thái ban đầu của trận đấu.
    /// </summary>
    public void ResetAllSystems()
    {
        ResolveSystemReferences();

        if (enableStateLogs)
        {
            Debug.Log("[GameManager] Đang reset toàn bộ hệ thống trận đấu...");
        }

        GameSessionData.ResetStats();
        resumeCombatState = GameState.Playing;

        if (bossPhaseManager != null)
        {
            bossPhaseManager.ResetBossPhase();
        }

        if (bossArenaController != null)
        {
            bossArenaController.DeactivateArena();
        }

        if (playerController != null)
        {
            playerController.SetCircularArenaLock(false, Vector2.zero, 0f);
            playerController.ExternalSpeedMultiplier = 1f;
        }

        if (weaponController != null)
        {
            weaponController.ResetWeapon();
        }

        if (bossHealthBarUI != null)
        {
            bossHealthBarUI.HideAndReset();
        }

        if (enemySpawner != null)
        {
            enemySpawner.ResetSpawner();
        }

        if (objectPoolManager != null)
        {
            objectPoolManager.ReturnAll();
        }

        if (upgradeSystem != null)
        {
            upgradeSystem.ResetSystem();
        }

        if (xpSystem != null)
        {
            xpSystem.ResetSystem();
        }

        if (gameTimer != null)
        {
            gameTimer.ResetTimer();
        }

        if (hudController != null)
        {
            hudController.ResetHUD();
        }

        if (metaProgressionApplier != null)
        {
            metaProgressionApplier.ResetRunStateAndReapply();
        }
    }

    /// <summary>
    /// Khởi động lại trận đấu: reset toàn bộ hệ thống, khôi phục Time.timeScale và nạp lại GameScene.
    /// </summary>
    public void RestartGame()
    {
        if (isRestarting)
        {
            return;
        }

        isRestarting = true;
        OnGameRestarting?.Invoke();

        ResetAllSystems();
        Time.timeScale = 1f;

        if (reloadSceneOnRestart)
        {
            string activeSceneName = SceneManager.GetActiveScene().name;
            if (enableStateLogs)
            {
                Debug.Log($"[GameManager] RestartGame() -> Reloading Scene '{activeSceneName}'");
            }

            UnsubscribePlayerDeathEvent();
            SceneManager.LoadScene(activeSceneName);
            return;
        }

        // Chế độ Soft-Reset (nếu tắt reloadSceneOnRestart): chỉ dùng khi TV1 bổ sung API hồi sinh Player
        isRestarting = false;
        ChangeState(GameState.Playing);
    }

    /// <summary>
    /// Reset dữ liệu phiên và quay về Hub an toàn.
    /// </summary>
    public void ReturnToHub()
    {
        if (isRestarting)
        {
            return;
        }

        isRestarting = true;
        ResetAllSystems();
        Time.timeScale = 1f;
        UnsubscribePlayerDeathEvent();
        SceneManager.LoadScene(hubSceneName);
    }

    private void HandlePlayerDied()
    {
        if (IsGameEnded)
        {
            return;
        }

        if (enableStateLogs)
        {
            Debug.Log("[GameManager] Nhận sự kiện PlayerStatus.OnPlayerDied -> Kích hoạt GameOver!");
        }

        // Nếu người chơi chết ngay khi đang ở Playing/BossPhase
        if (IsCombatActive)
        {
            GameOver();
        }
    }

    private void SubscribePlayerDeathEvent()
    {
        if (playerStatus == null || isSubscribedToPlayerDeath)
        {
            return;
        }

        playerStatus.OnPlayerDied += HandlePlayerDied;
        isSubscribedToPlayerDeath = true;
    }

    private void UnsubscribePlayerDeathEvent()
    {
        if (playerStatus == null || !isSubscribedToPlayerDeath)
        {
            return;
        }

        playerStatus.OnPlayerDied -= HandlePlayerDied;
        isSubscribedToPlayerDeath = false;
    }

    private void ResolveSystemReferences()
    {
        if (playerStatus == null) playerStatus = FindFirstObjectByType<PlayerStatus>();
        if (xpSystem == null) xpSystem = XPSystem.Instance != null ? XPSystem.Instance : FindFirstObjectByType<XPSystem>();
        if (upgradeSystem == null) upgradeSystem = UpgradeSystem.Instance != null ? UpgradeSystem.Instance : FindFirstObjectByType<UpgradeSystem>();
        if (enemySpawner == null) enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (gameTimer == null) gameTimer = GameTimer.Instance != null ? GameTimer.Instance : FindFirstObjectByType<GameTimer>();
        if (objectPoolManager == null) objectPoolManager = ObjectPoolManager.Instance != null ? ObjectPoolManager.Instance : FindFirstObjectByType<ObjectPoolManager>();
        if (hudController == null) hudController = FindFirstObjectByType<HUDController>();
        if (bossPhaseManager == null) bossPhaseManager = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : FindFirstObjectByType<BossPhaseManager>();
        if (bossArenaController == null) bossArenaController = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();
        if (bossHealthBarUI == null) bossHealthBarUI = FindFirstObjectByType<BossHealthBarUI>();
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        if (weaponController == null) weaponController = FindFirstObjectByType<WeaponController>();
        if (metaProgressionApplier == null) metaProgressionApplier = MetaProgressionApplier.Instance != null ? MetaProgressionApplier.Instance : FindFirstObjectByType<MetaProgressionApplier>();
    }

#if UNITY_EDITOR
    // Các nút kiểm thử trực tiếp trong Unity Inspector (chuột phải vào component GameManager khi đang Play)
    [ContextMenu("Test / StartGame")]
    private void EditorTestStartGame() => StartGame();

    [ContextMenu("Test / EnterBossPhase")]
    private void EditorTestEnterBossPhase() => EnterBossPhase();

    [ContextMenu("Test / PauseGame")]
    private void EditorTestPauseGame() => PauseGame();

    [ContextMenu("Test / ResumeGame")]
    private void EditorTestResumeGame() => ResumeGame();

    [ContextMenu("Test / EnterLevelUp")]
    private void EditorTestEnterLevelUp() => EnterLevelUp();

    [ContextMenu("Test / ExitLevelUp")]
    private void EditorTestExitLevelUp() => ExitLevelUp();

    [ContextMenu("Test / GameOver")]
    private void EditorTestGameOver() => GameOver();

    [ContextMenu("Test / Victory")]
    private void EditorTestVictory() => Victory();

    [ContextMenu("Test / RestartGame")]
    private void EditorTestRestartGame() => RestartGame();
#endif
}
