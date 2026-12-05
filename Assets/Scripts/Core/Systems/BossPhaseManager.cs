using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Điều phối vòng đời BossPhase (Chặng A3):
/// - Kích hoạt BossArenaController (vòng khóa LineRenderer).
/// - Dọn quái ngoài phạm vi đấu trường, sinh Final Boss (Orange Golem) bên trong vòng khóa qua ObjectPoolManager.
/// - Gắn BossHealthBarUI & hủy sạch luồng chờ Victory nếu Restart giữa chừng.
/// - Phím nóng debug F7: Sinh ngay Elite Golem (tránh trùng F8/F9 của CombatEventDebugMonitor).
/// </summary>
public class BossPhaseManager : MonoBehaviour
{
    public static BossPhaseManager Instance { get; private set; }

    [Header("Tham chiếu Hệ thống (Tự tìm nếu trống)")]
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private BossArenaController arenaController;
    [SerializeField] private BossHealthBarUI bossHealthBarUI;
    [SerializeField] private HUDController hudController;
    [SerializeField] private ObjectPoolManager poolManager;
    [SerializeField] private Transform playerTransform;

    [Header("Cấu hình Fallback (Khi thiếu WaveDataSO)")]
    [SerializeField] private GameObject fallbackBossPrefab;
    [SerializeField] private string fallbackBossName = "SOLAR GOLEM — ECLIPSE WARDEN";
    [SerializeField] private float fallbackArenaRadius = 9.5f;

    [Header("Debug")]
    [SerializeField] private bool enableDebugHotkeys = true;
    [SerializeField] private bool enableLogs = true;

    private EnemyController activeBoss;
    private bool isSubscribedToGameManager;
    private bool isBossEncounterActive;
    private bool pendingVictoryAfterBossDeath;

    public EnemyController ActiveBoss => activeBoss;
    public bool IsBossEncounterActive => isBossEncounterActive;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        SubscribeGameManager();
    }

    private void Start()
    {
        ResolveReferences();
        SubscribeGameManager();
    }

    private void OnDisable()
    {
        UnsubscribeGameManager();
    }

    private void OnDestroy()
    {
        UnsubscribeGameManager();
        UnbindActiveBossEvents();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!enableDebugHotkeys || Keyboard.current == null)
        {
            return;
        }

        // Phím F7: Spawn ngay Elite Golem để test (tránh F8/F9 của CombatEventDebugMonitor)
        if (Keyboard.current.f7Key.wasPressedThisFrame)
        {
            if (GameManager.Instance == null || GameManager.Instance.IsCombatActive)
            {
                SpawnEliteForTest();
            }
        }
    }

    public void SpawnEliteForTest()
    {
        ResolveReferences();
        if (enemySpawner == null)
        {
            Debug.LogWarning("[BossPhaseManager] Không tìm thấy EnemySpawner để spawn Elite Golem.");
            return;
        }

        bool ok = enemySpawner.SpawnEliteNow(closeForTest: false);
        if (enableLogs)
        {
            Debug.Log(ok
                ? "[BossPhaseManager] (Phím F7) Đã sinh Elite Blue Golem ở vành đai ngoài màn hình."
                : "[BossPhaseManager] (Phím F7) Chưa có Elite Prefab trong WaveDataSO.");
        }
    }

    public void ResetBossPhase()
    {
        pendingVictoryAfterBossDeath = false;
        isBossEncounterActive = false;

        UnbindActiveBossEvents();

        if (activeBoss != null)
        {
            GameObject bossGo = activeBoss.gameObject;
            activeBoss = null;

            if (poolManager != null)
            {
                poolManager.Return(bossGo);
            }
            else if (bossGo != null)
            {
                bossGo.SetActive(false);
            }
        }

        if (arenaController != null)
        {
            arenaController.DeactivateArena();
        }

        if (bossHealthBarUI != null)
        {
            bossHealthBarUI.HideAndReset();
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (newState == GameState.BossPhase)
        {
            if (!isBossEncounterActive)
            {
                BeginBossEncounter();
            }
        }
        else if (newState == GameState.MainMenu)
        {
            ResetBossPhase();
        }
    }

    private void BeginBossEncounter()
    {
        ResolveReferences();
        if (playerTransform == null)
        {
            Debug.LogWarning("[BossPhaseManager] Không tìm thấy Player để bắt đầu BossPhase!");
            return;
        }

        isBossEncounterActive = true;
        pendingVictoryAfterBossDeath = false;

        WaveDataSO waveData = enemySpawner != null ? enemySpawner.WaveData : null;
        WaveDataSO.BossEncounterConfig cfg = waveData != null ? waveData.bossEncounter : null;

        GameObject bossPrefab = (cfg != null && cfg.bossPrefab != null) ? cfg.bossPrefab : fallbackBossPrefab;
        string bossTitle = (cfg != null && !string.IsNullOrWhiteSpace(cfg.bossDisplayName)) ? cfg.bossDisplayName : fallbackBossName;
        float arenaRadius = (cfg != null && cfg.arenaRadius > 2f) ? cfg.arenaRadius : fallbackArenaRadius;
        float minDist = cfg != null ? Mathf.Max(2f, cfg.minSpawnDistanceFromPlayer) : 6.0f;
        float maxDist = cfg != null ? Mathf.Min(cfg.maxSpawnDistanceFromPlayer, arenaRadius - 1.5f) : Mathf.Min(7.5f, arenaRadius - 1.5f);
        if (maxDist < minDist) maxDist = minDist;
        float hpMult = (cfg != null ? cfg.bossHpMultiplier : 1f) * MetaProgressionApplier.ActiveDarkness.EnemyHpMultiplier;
        float speedMult = (cfg != null ? cfg.bossSpeedMultiplier : 1f) * MetaProgressionApplier.ActiveDarkness.EnemySpeedMultiplier;
        float clearBuffer = cfg != null ? cfg.clearOutsideBuffer : 4.0f;

        Vector2 center = playerTransform.position;

        if (arenaController != null)
        {
            arenaController.ActivateArena(center, arenaRadius);
        }

        if (enemySpawner != null)
        {
            enemySpawner.DespawnEnemiesOutsideRadius(center, arenaRadius + clearBuffer);
        }

        if (bossPrefab == null)
        {
            Debug.LogError("[BossPhaseManager] Chưa gán Boss Prefab (Boss_OrangeGolem)!");
            return;
        }

        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float spawnDist = Random.Range(minDist, maxDist);
        Vector3 spawnPos = new Vector3(
            center.x + Mathf.Cos(angle) * spawnDist,
            center.y + Mathf.Sin(angle) * spawnDist,
            0f
        );

        if (arenaController != null)
        {
            spawnPos = arenaController.ClampPositionInside(spawnPos, 1.0f);
        }

        GameObject bossGo = poolManager != null
            ? poolManager.Spawn(bossPrefab, spawnPos, Quaternion.identity)
            : Instantiate(bossPrefab, spawnPos, Quaternion.identity);

        if (bossGo == null)
        {
            return;
        }

        activeBoss = bossGo.GetComponent<EnemyController>();
        if (activeBoss != null)
        {
            if (Mathf.Abs(hpMult - 1f) > 0.001f || Mathf.Abs(speedMult - 1f) > 0.001f)
            {
                activeBoss.ApplyWaveMultipliers(hpMult, speedMult);
            }

            BindActiveBossEvents();

            if (bossHealthBarUI != null)
            {
                bossHealthBarUI.BindBoss(activeBoss, bossTitle);
            }
        }

        if (hudController != null)
        {
            hudController.ShowAnnouncement($"⚠ {bossTitle} ĐÃ XUẤT HIỆN! ⚠", new Color(1f, 0.25f, 0.15f, 1f), 4.0f);
        }

        if (enableLogs)
        {
            Debug.Log($"[BossPhaseManager] Bắt đầu BossPhase tại {center}, bán kính={arenaRadius:0.##}, Boss spawn cách Player {spawnDist:0.##}m.");
        }
    }

    private void HandleBossDeathStarted(EnemyController deadBoss)
    {
        if (deadBoss != activeBoss || !isBossEncounterActive)
        {
            return;
        }

        pendingVictoryAfterBossDeath = true;

        if (hudController != null)
        {
            hudController.ShowAnnouncement("SOLAR GOLEM ĐÃ BỊ HẠ GỤC!", new Color(0.25f, 1f, 0.55f, 1f), 2.5f);
        }
    }

    private void HandleBossDeathFinished(EnemyController deadBoss)
    {
        if (deadBoss != activeBoss)
        {
            return;
        }

        UnbindActiveBossEvents();
        activeBoss = null;

        if (!pendingVictoryAfterBossDeath || !isBossEncounterActive)
        {
            return;
        }

        pendingVictoryAfterBossDeath = false;
        isBossEncounterActive = false;

        if (arenaController != null)
        {
            arenaController.DeactivateArena();
        }

        if (bossHealthBarUI != null)
        {
            bossHealthBarUI.HideAndReset();
        }

        if (GameManager.Instance != null && GameManager.Instance.IsBossPhase && !GameManager.Instance.IsGameEnded)
        {
            GameManager.Instance.Victory();
        }
    }

    private void BindActiveBossEvents()
    {
        if (activeBoss == null) return;
        activeBoss.OnDeathStarted += HandleBossDeathStarted;
        activeBoss.OnDeathFinished += HandleBossDeathFinished;
    }

    private void UnbindActiveBossEvents()
    {
        if (activeBoss == null) return;
        activeBoss.OnDeathStarted -= HandleBossDeathStarted;
        activeBoss.OnDeathFinished -= HandleBossDeathFinished;
    }

    private void SubscribeGameManager()
    {
        if (isSubscribedToGameManager || GameManager.Instance == null)
        {
            return;
        }

        GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        isSubscribedToGameManager = true;
    }

    private void UnsubscribeGameManager()
    {
        if (!isSubscribedToGameManager)
        {
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
        }
        isSubscribedToGameManager = false;
    }

    private void ResolveReferences()
    {
        if (enemySpawner == null) enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (arenaController == null) arenaController = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();
        if (bossHealthBarUI == null) bossHealthBarUI = FindFirstObjectByType<BossHealthBarUI>();
        if (hudController == null) hudController = FindFirstObjectByType<HUDController>();
        if (poolManager == null) poolManager = ObjectPoolManager.Instance != null ? ObjectPoolManager.Instance : FindFirstObjectByType<ObjectPoolManager>();

        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Spawn Elite Golem (F7)")]
    private void EditorTestSpawnElite() => SpawnEliteForTest();

    [ContextMenu("Test / Start Boss Phase Now")]
    private void EditorTestStartBossPhase()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.EnterBossPhase();
        }
    }

    [ContextMenu("Test / Reset Boss Phase")]
    private void EditorTestResetBossPhase() => ResetBossPhase();
#endif
}
