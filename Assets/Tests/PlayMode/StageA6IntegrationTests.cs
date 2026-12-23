using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class StageA6IntegrationTests
{
    private const string GameSceneName = "GameScene";
    private const string HubSceneName = "Hub";

    private int capturedErrors;
    private string firstCapturedError;
    private bool isLogHookRegistered;
    private string isolatedSavePath;
    private readonly List<Object> tempObjects = new List<Object>();

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        capturedErrors = 0;
        firstCapturedError = null;
        RegisterLogHook();

        isolatedSavePath = Path.Combine(Path.GetTempPath(), $"dm_test_{nameof(StageA6IntegrationTests)}_{Guid.NewGuid():N}.json");
        SaveManager.UseCustomPathForTesting(isolatedSavePath);
        GameSessionData.ResetToDefaults();

        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        UnregisterLogHook();
        GameSessionData.ResetToDefaults();
        SaveManager.ResetToDefaultPath();

        TryDeleteTempFile(isolatedSavePath);
        TryDeleteTempFile(isolatedSavePath + ".tmp");

        for (int i = 0; i < tempObjects.Count; i++)
        {
            if (tempObjects[i] != null)
            {
                Object.DestroyImmediate(tempObjects[i]);
            }
        }
        tempObjects.Clear();

        CleanupSingletonIfDontDestroyOnLoad(GameManager.Instance);
        CleanupSingletonIfDontDestroyOnLoad(ObjectPoolManager.Instance);
        CleanupSingletonIfDontDestroyOnLoad(XPSystem.Instance);
        CleanupSingletonIfDontDestroyOnLoad(UpgradeSystem.Instance);
        CleanupSingletonIfDontDestroyOnLoad(GameTimer.Instance);
        CleanupSingletonIfDontDestroyOnLoad(BossPhaseManager.Instance);
        CleanupSingletonIfDontDestroyOnLoad(BossArenaController.Instance);
        CleanupSingletonIfDontDestroyOnLoad(PlayerStatsContainer.Instance);
        CleanupSingletonIfDontDestroyOnLoad(LightningChainSystem.Instance);
        CleanupSingletonIfDontDestroyOnLoad(ElementalCombatSystem.Instance);
        CleanupSingletonIfDontDestroyOnLoad(SoundManager.Instance);
        CleanupSingletonIfDontDestroyOnLoad(LastLightAtmosphereController.Instance);
        CleanupSingletonIfDontDestroyOnLoad(MetaProgressionApplier.Instance);

        yield return null;
    }

    [UnityTest]
    public IEnumerator A6_01_GameSceneAppliesRunesAndDarknessMultipliersToStatsAndSpawner()
    {
        RuneDataSO tempVitality = ScriptableObject.CreateInstance<RuneDataSO>();
        tempVitality.runeId = "rune_vitality";
        tempVitality.maxLevel = 3;
        tempVitality.baseCost = 60;
        tempObjects.Add(tempVitality);

        RuneDataSO tempMight = ScriptableObject.CreateInstance<RuneDataSO>();
        tempMight.runeId = "rune_might";
        tempMight.maxLevel = 5;
        tempMight.baseCost = 50;
        tempObjects.Add(tempMight);

        SaveManager.AddSoulShards(500);
        Assert.IsTrue(SaveManager.TryUpgradeRune(tempVitality));
        Assert.IsTrue(SaveManager.TryUpgradeRune(tempMight));

        SaveManager.Current.highestUnlockedDarkness = 5;
        SaveManager.SetSelectedDarkness(2);
        SaveManager.SyncSessionFromSave();
        GameSessionData.HasHubSelection = true;

        yield return LoadSceneAndDisableSmokeTester(GameSceneName);

        MetaProgressionApplier applier = MetaProgressionApplier.Instance != null
            ? MetaProgressionApplier.Instance
            : Object.FindFirstObjectByType<MetaProgressionApplier>();
        Assert.IsNotNull(applier, "Thiếu MetaProgressionApplier. Hãy chạy AlphaA6Setup.");
        Assert.IsNotNull(applier.Catalog, "MetaProgressionApplier chưa được gắn MetaCatalog_Alpha.");

        PlayerStatsContainer stats = PlayerStatsContainer.Instance != null
            ? PlayerStatsContainer.Instance
            : Object.FindFirstObjectByType<PlayerStatsContainer>();
        PlayerStatus status = Object.FindFirstObjectByType<PlayerStatus>();
        WeaponController weapon = Object.FindFirstObjectByType<WeaponController>();

        Assert.IsNotNull(stats);
        Assert.IsNotNull(status);
        Assert.IsNotNull(weapon);

        // Darkness = 2
        Assert.AreEqual(2, MetaProgressionApplier.ActiveDarkness.Level);
        Assert.Greater(MetaProgressionApplier.ActiveDarkness.EnemyHpMultiplier, 1.2f);

        // Rune_Vitality (+1 MaxHP) & PlayerStatus synced đầy máu
        Assert.AreEqual(4, stats.GetIntValue(StatType.MaxHP));
        Assert.AreEqual(4, status.maxHealth);
        Assert.AreEqual(4f, status.currentHealth, 0.001f);

        // Rune_Might (+8% Damage) tăng Damage trên BaseValue vũ khí
        Assert.Greater(stats.GetValue(StatType.Damage), stats.GetStat(StatType.Damage).BaseValue);

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator A6_02_VictorySettlesShardsAndUnlocksNextDarknessOnceOnly()
    {
        yield return LoadSceneAndDisableSmokeTester(GameSceneName);

        GameManager gm = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        MetaProgressionApplier applier = MetaProgressionApplier.Instance != null
            ? MetaProgressionApplier.Instance
            : Object.FindFirstObjectByType<MetaProgressionApplier>();

        Assert.IsNotNull(gm);
        Assert.IsNotNull(applier);

        float wait = 0f;
        while (!gm.IsCombatActive && wait < 2f)
        {
            yield return null;
            wait += Time.unscaledDeltaTime;
        }
        Assert.IsTrue(gm.IsCombatActive, "GameManager không ở trạng thái Playing.");

        int shardsBeforeVictory = SaveManager.Current.soulShards;
        Assert.AreEqual(0, SaveManager.Current.highestUnlockedDarkness);

        GameSessionData.EnemiesKilled = 12;
        gm.Victory();
        yield return null;

        Assert.IsTrue(applier.HasSettledCurrentRun);
        int shardsAfterVictory = SaveManager.Current.soulShards;
        Assert.Greater(shardsAfterVictory, shardsBeforeVictory);
        Assert.AreEqual(1, SaveManager.Current.highestUnlockedDarkness);

        // Gọi lại lần 2 không được cộng đúp thưởng
        RunRewardSummary secondCall = applier.EnsureRunSettled(true);
        Assert.AreEqual(shardsAfterVictory, SaveManager.Current.soulShards);
        Assert.AreEqual(shardsAfterVictory, secondCall.TotalShardsAfter);

        // File JSON tạm phải tồn tại và lưu đúng dữ liệu mới
        Assert.IsTrue(File.Exists(isolatedSavePath));
        SaveManager.UseCustomPathForTesting(isolatedSavePath);
        PlayerSaveData reloaded = SaveManager.Load();
        Assert.AreEqual(shardsAfterVictory, reloaded.soulShards);
        Assert.AreEqual(1, reloaded.highestUnlockedDarkness);

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator A6_03_HubSceneLoadsWithMetaUIAndNoErrors()
    {
        SceneManager.LoadScene(HubSceneName, LoadSceneMode.Single);
        yield return null;
        yield return null;

        HubManager hub = Object.FindFirstObjectByType<HubManager>();
        HubMetaUIController metaUI = Object.FindFirstObjectByType<HubMetaUIController>();

        Assert.IsNotNull(hub, "Không tìm thấy HubManager trong Hub.unity.");
        Assert.IsNotNull(metaUI, "Thiếu HubMetaUIController trong Hub.unity. Hãy chạy AlphaA6Setup.");
        Assert.IsNotNull(metaUI.Catalog, "HubMetaUIController chưa được gắn MetaCatalog_Alpha.");
        Assert.IsNotNull(metaUI.RunesOverlayPanel, "Thiếu RunesOverlay_Panel trong Hub.unity.");
        Assert.IsFalse(metaUI.RunesOverlayPanel.activeSelf, "RunesOverlay_Panel phải ẩn mặc định khi mở Hub.");
        Assert.GreaterOrEqual(metaUI.RuneSlotCount, 6, "Hub.unity chưa có đủ 6 ô Ngọc (RuneSlots). Hãy chạy lại menu Dark Minutes/Alpha Setup/Stage A6.");

        AssertZeroCapturedErrors();
    }

    private static IEnumerator LoadSceneAndDisableSmokeTester(string sceneName)
    {
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        yield return null;
        yield return null;

        AlphaA3SmokeTester[] testers = Object.FindObjectsByType<AlphaA3SmokeTester>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < testers.Length; i++)
        {
            if (testers[i] != null)
            {
                testers[i].StopAllCoroutines();
                testers[i].enabled = false;
            }
        }
    }

    private static void CleanupSingletonIfDontDestroyOnLoad(Component comp)
    {
        if (comp == null || comp.gameObject == null) return;
        if (comp.gameObject.scene.name == "DontDestroyOnLoad")
        {
            Object.DestroyImmediate(comp.gameObject);
        }
    }

    private void RegisterLogHook()
    {
        if (!isLogHookRegistered)
        {
            Application.logMessageReceived += HandleLogMessage;
            isLogHookRegistered = true;
        }
    }

    private void UnregisterLogHook()
    {
        if (isLogHookRegistered)
        {
            Application.logMessageReceived -= HandleLogMessage;
            isLogHookRegistered = false;
        }
    }

    private void HandleLogMessage(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
        {
            capturedErrors++;
            if (string.IsNullOrEmpty(firstCapturedError))
            {
                firstCapturedError = condition;
            }
        }
    }

    private void AssertZeroCapturedErrors()
    {
        Assert.AreEqual(0, capturedErrors, $"Phát sinh {capturedErrors} Error/Exception: {firstCapturedError}");
    }

    private static void TryDeleteTempFile(string path)
    {
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
