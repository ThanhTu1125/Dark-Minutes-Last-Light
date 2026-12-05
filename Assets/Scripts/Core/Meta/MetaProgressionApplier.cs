using System;
using UnityEngine;

/// <summary>
/// Áp dụng Meta-Progression (Runes, Vũ khí đã chọn, Độ khó Darkness 0-15) vào GameScene
/// và chốt thưởng Soul Shards / mở khóa Darkness an toàn đúng 1 lần khi kết thúc trận.
/// </summary>
public class MetaProgressionApplier : MonoBehaviour
{
    public static MetaProgressionApplier Instance { get; private set; }
    public static DarknessModifiers ActiveDarkness { get; private set; } = DarknessModifiers.Neutral;

    [Header("Cấu hình Meta Catalog")]
    [SerializeField] private MetaProgressionCatalogSO catalog;

    [Header("Tham chiếu Hệ thống (Tự tìm nếu để trống)")]
    [SerializeField] private PlayerStatsContainer playerStats;
    [SerializeField] private PlayerStatus playerStatus;
    [SerializeField] private WeaponController weaponController;
    [SerializeField] private HUDController hudController;
    [SerializeField] private GameManager gameManager;

    private readonly object runeModifierSource = new object();
    private bool isSubscribedToGameManager;
    private bool hasSettledCurrentRun;

    public MetaProgressionCatalogSO Catalog => catalog;
    public bool HasSettledCurrentRun => hasSettledCurrentRun;
    public RunRewardSummary LastRunReward { get; private set; }

    public event Action<RunRewardSummary> OnRunRewardSettled;

    public void SetCatalog(MetaProgressionCatalogSO metaCatalog)
    {
        catalog = metaCatalog;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ActiveDarkness = DarknessModifiers.Neutral;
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
        ApplyMetaToRun();
    }

    private void OnDisable()
    {
        UnsubscribeGameManager();
    }

    private void OnDestroy()
    {
        UnsubscribeGameManager();
        if (Instance == this)
        {
            ActiveDarkness = DarknessModifiers.Neutral;
            Instance = null;
        }
    }

    public void ApplyMetaToRun()
    {
        ResolveReferences();
        hasSettledCurrentRun = false;

        int maxDarkness = catalog != null ? catalog.MaxDarknessLevel : 15;
        PlayerSaveData saveData = SaveManager.Load(maxDarkness);

        // Nếu chạy trực tiếp từ GameScene.unity (không đi qua Hub), đồng bộ lựa chọn từ file save
        if (!GameSessionData.HasHubSelection)
        {
            SaveManager.SyncSessionFromSave(maxDarkness);
        }

        int clampedDarkness = Mathf.Clamp(
            GameSessionData.SelectedDarkness,
            0,
            Mathf.Min(maxDarkness, saveData.highestUnlockedDarkness)
        );
        GameSessionData.SelectedDarkness = clampedDarkness;

        ActiveDarkness = catalog != null
            ? catalog.GetDarknessModifiers(clampedDarkness)
            : DarknessModifiers.Neutral;

        // 1. Áp đúng WeaponDataSO trước để PlayerStatsContainer có BaseValue chuẩn của vũ khí
        if (weaponController != null)
        {
            weaponController.ApplyWeapon(GameSessionData.SelectedWeapon);
        }

        // 2. Xóa modifier Rune cũ (chống cộng dồn) và áp dụng Runes đã nâng từ SaveData
        if (playerStats != null)
        {
            playerStats.EnsureStatsCreated();
            playerStats.SyncPlayerBaseStatsOnce();
            playerStats.RemoveAllModifiersFromSource(runeModifierSource);

            if (catalog != null && catalog.runes != null)
            {
                for (int i = 0; i < catalog.runes.Count; i++)
                {
                    RuneDataSO rune = catalog.runes[i];
                    if (rune == null || string.IsNullOrWhiteSpace(rune.runeId)) continue;

                    int level = SaveManager.GetRuneLevel(rune.runeId);
                    if (level > 0)
                    {
                        rune.ApplyToStats(playerStats, level, runeModifierSource);
                    }
                }
            }
        }

        // 3. Đồng bộ máu đầy theo EffectiveMaxHP sau khi cộng Rune_Vitality & cập nhật HUD trái tim
        if (playerStatus != null)
        {
            int effectiveMaxHp = playerStats != null
                ? Mathf.Max(1, playerStats.GetIntValue(StatType.MaxHP))
                : Mathf.Max(1, playerStatus.maxHealth);

            playerStatus.SyncMaxHealthFromStat(effectiveMaxHp, true);
            playerStatus.currentHealth = playerStatus.maxHealth;

            if (hudController != null)
            {
                hudController.UpdateHealthUI(playerStatus.currentHealth, playerStatus.maxHealth);
            }
        }

        // 4. Reset băng đạn theo WeaponDataSO + Rune_QuickHands
        if (weaponController != null)
        {
            weaponController.ResetWeapon();
        }
    }

    public void ResetRunStateAndReapply()
    {
        ApplyMetaToRun();
    }

    /// <summary>
    /// Chốt thưởng Soul Shards & mở khóa Darkness đúng 1 lần duy nhất cho trận hiện tại (idempotent).
    /// An toàn khi gọi từ cả GameManager event lẫn GameOverUIController để tránh Race Condition.
    /// </summary>
    public RunRewardSummary EnsureRunSettled(bool isVictory)
    {
        if (hasSettledCurrentRun)
        {
            return LastRunReward;
        }

        hasSettledCurrentRun = true;
        ResolveReferences();

        float survivalTime = GameTimer.Instance != null
            ? GameTimer.Instance.ElapsedTime
            : (hudController != null ? hudController.CurrentSurvivalTime : GameSessionData.SurvivalTime);

        int kills = GameSessionData.EnemiesKilled;
        int levelReached = playerStatus != null ? Mathf.Max(1, playerStatus.currentLevel) : 1;
        int maxDarkness = catalog != null ? catalog.MaxDarknessLevel : 15;

        RunRewardSummary summary = SaveManager.RecordRunResult(
            isVictory,
            survivalTime,
            kills,
            levelReached,
            ActiveDarkness.Level,
            ActiveDarkness.ShardRewardMultiplier,
            maxDarkness
        );

        LastRunReward = summary;
        GameSessionData.LastRunShardsEarned = summary.ShardsEarned;
        GameSessionData.LastRunUnlockedDarkness = summary.UnlockedNewDarkness;
        GameSessionData.LastRunNewHighestDarkness = summary.NewHighestDarkness;

        OnRunRewardSettled?.Invoke(summary);
        return summary;
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (newState == GameState.Victory)
        {
            EnsureRunSettled(true);
        }
        else if (newState == GameState.GameOver)
        {
            EnsureRunSettled(false);
        }
    }

    private void ResolveReferences()
    {
        if (playerStats == null)
        {
            playerStats = PlayerStatsContainer.Instance != null
                ? PlayerStatsContainer.Instance
                : FindFirstObjectByType<PlayerStatsContainer>();
        }

        if (playerStatus == null)
        {
            playerStatus = FindFirstObjectByType<PlayerStatus>();
        }

        if (weaponController == null)
        {
            weaponController = FindFirstObjectByType<WeaponController>();
        }

        if (hudController == null)
        {
            hudController = FindFirstObjectByType<HUDController>();
        }

        if (gameManager == null)
        {
            gameManager = GameManager.Instance != null
                ? GameManager.Instance
                : FindFirstObjectByType<GameManager>();
        }
    }

    private void SubscribeGameManager()
    {
        if (gameManager == null || isSubscribedToGameManager)
        {
            return;
        }

        gameManager.OnGameStateChanged += HandleGameStateChanged;
        isSubscribedToGameManager = true;
    }

    private void UnsubscribeGameManager()
    {
        if (gameManager == null || !isSubscribedToGameManager)
        {
            return;
        }

        gameManager.OnGameStateChanged -= HandleGameStateChanged;
        isSubscribedToGameManager = false;
    }
}
