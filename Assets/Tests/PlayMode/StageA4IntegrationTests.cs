using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class StageA4IntegrationTests
{
    private const string GameSceneName = "GameScene";
    private const float TestTimeScale = 3f;

    private int capturedErrors;
    private string firstCapturedError;
    private bool isLogHookRegistered;
    private string isolatedSavePath;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        capturedErrors = 0;
        firstCapturedError = null;
        RegisterLogHook();

        isolatedSavePath = Path.Combine(Path.GetTempPath(), $"dm_test_{nameof(StageA4IntegrationTests)}_{Guid.NewGuid():N}.json");
        SaveManager.UseCustomPathForTesting(isolatedSavePath);
        GameSessionData.ResetToDefaults();

        SceneManager.LoadScene(GameSceneName, LoadSceneMode.Single);
        yield return null;
        yield return null;

        DisableSceneSmokeTester();
        yield return EnsurePlayingStateRoutine();

        Time.timeScale = TestTimeScale;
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
        CleanupSingletonIfDontDestroyOnLoad(MetaProgressionApplier.Instance);

        yield return null;
    }

    [UnityTest]
    public IEnumerator A4_01_SystemsAndEnemyStatusControllerReady()
    {
        LightningChainSystem chainSys = LightningChainSystem.Instance != null
            ? LightningChainSystem.Instance
            : Object.FindFirstObjectByType<LightningChainSystem>();
        ElementalCombatSystem elemSys = ElementalCombatSystem.Instance != null
            ? ElementalCombatSystem.Instance
            : Object.FindFirstObjectByType<ElementalCombatSystem>();
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();

        Assert.IsNotNull(chainSys, "Thiếu LightningChainSystem. Hãy chạy menu 'Dark Minutes/Alpha Setup/Stage A4 - Status Effects & Lightning Chain'.");
        Assert.IsNotNull(elemSys, "Thiếu ElementalCombatSystem. Hãy chạy menu 'Dark Minutes/Alpha Setup/Stage A4 - Status Effects & Lightning Chain'.");
        Assert.IsNotNull(spawner);

        GameObject enemyPrefab = ResolveNormalEnemyPrefab(spawner);
        Assert.IsNotNull(enemyPrefab, "Không tìm thấy Enemy prefab trong WaveDataSO.");

        StatusEffectController prefabStatus = enemyPrefab.GetComponent<StatusEffectController>();
        Assert.IsNotNull(prefabStatus, "Enemy prefab chưa được gắn StatusEffectController.");
        Assert.IsNotNull(prefabStatus.Config, "StatusEffectController chưa được gán StatusEffectConfig_Alpha.");

        yield return null;
        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator A4_02_LightningChainBouncesAndReturnsVfxWithoutRecursion()
    {
        LightningChainSystem chainSys = LightningChainSystem.Instance != null
            ? LightningChainSystem.Instance
            : Object.FindFirstObjectByType<LightningChainSystem>();
        ObjectPoolManager pool = ObjectPoolManager.Instance != null
            ? ObjectPoolManager.Instance
            : Object.FindFirstObjectByType<ObjectPoolManager>();
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();
        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();

        Assert.IsNotNull(chainSys);
        Assert.IsNotNull(pool);
        Assert.IsNotNull(spawner);

        GameObject enemyPrefab = ResolveNormalEnemyPrefab(spawner);
        Assert.IsNotNull(enemyPrefab);

        GameObject go1 = pool.Spawn(enemyPrefab, new Vector3(60f, 0f, 0f), Quaternion.identity);
        GameObject go2 = pool.Spawn(enemyPrefab, new Vector3(61.5f, 0f, 0f), Quaternion.identity);
        GameObject go3 = pool.Spawn(enemyPrefab, new Vector3(63.0f, 0f, 0f), Quaternion.identity);

        EnemyController e1 = go1.GetComponent<EnemyController>();
        EnemyController e2 = go2.GetComponent<EnemyController>();
        EnemyController e3 = go3.GetComponent<EnemyController>();

        e1.SetStats(500f, 0f, 0, 10, "Chain1");
        e2.SetStats(500f, 0f, 0, 10, "Chain2");
        e3.SetStats(500f, 0f, 0, 10, "Chain3");

        yield return new WaitForFixedUpdate();
        Physics2D.SyncTransforms();

        int bounces = chainSys.TriggerChain(playerStatus != null ? playerStatus.gameObject : null, e1, 20f, 2, 5.5f);
        Assert.AreEqual(2, bounces, "Sét lan phải nhảy đủ 2 mục tiêu kế cận.");
        Assert.AreEqual(500f, e1.CurrentHealth, 0.001f, "Mục tiêu gốc không được bị sét nhảy ngược gây đệ quy.");
        Assert.Less(e2.CurrentHealth, 500f, "Mục tiêu thứ 2 phải nhận sát thương sét.");
        Assert.Less(e3.CurrentHealth, 500f, "Mục tiêu thứ 3 phải nhận sát thương sét.");

        yield return new WaitForSecondsRealtime(0.25f);
        pool.Return(go1);
        pool.Return(go2);
        pool.Return(go3);

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator A4_03_LiveBurnFreezeShatterCurse_AndPoolReset()
    {
        ObjectPoolManager pool = ObjectPoolManager.Instance != null
            ? ObjectPoolManager.Instance
            : Object.FindFirstObjectByType<ObjectPoolManager>();
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();

        Assert.IsNotNull(pool);
        Assert.IsNotNull(spawner);

        GameObject enemyPrefab = ResolveNormalEnemyPrefab(spawner);
        Assert.IsNotNull(enemyPrefab);

        GameObject enemyGo = pool.Spawn(enemyPrefab, new Vector3(70f, 0f, 0f), Quaternion.identity);
        EnemyController enemy = enemyGo.GetComponent<EnemyController>();
        StatusEffectController status = enemyGo.GetComponent<StatusEffectController>();

        Assert.IsNotNull(enemy);
        Assert.IsNotNull(status);

        enemy.SetStats(200f, 3.0f, 0, 10, "DebuffLiveTarget");

        // 1. Burn tick trong PlayMode
        status.ApplyBurn(null, tickDamagePerStack: 6f);
        Assert.IsTrue(status.IsBurning);
        yield return new WaitForSeconds(0.65f);
        Assert.Less(enemy.CurrentHealth, 200f, "Burn phải trừ máu sau tick interval.");

        // 2. Freeze + Shatter + Immunity
        float hpBeforeFreeze = enemy.CurrentHealth;
        Assert.IsTrue(status.ApplyFreeze(null));
        Assert.IsTrue(enemy.IsFrozen);
        Assert.AreEqual(0f, enemy.StatusSpeedMultiplier, 0.001f);

        enemy.TakeDamage(new DamageInfo(50f, DamageType.Physical, 0f, Vector2.zero, null, false, true));
        yield return null;
        Assert.IsFalse(enemy.IsFrozen, "Vượt ngưỡng sát thương phải kích nổ Shatter và gỡ Freeze.");
        Assert.Less(enemy.CurrentHealth, hpBeforeFreeze - 50f, "Shatter phải gây thêm sát thương % MaxHP.");
        Assert.Greater(status.FreezeImmunityRemaining, 0f, "Sau Shatter phải có miễn nhiễm đóng băng tạm thời.");

        // 3. Curse nổ trễ
        float hpBeforeCurse = enemy.CurrentHealth;
        Assert.IsTrue(status.ApplyCurse(null, detonationDamage: 30f, delayOverride: 0.4f));
        Assert.IsTrue(status.IsCursed);
        yield return new WaitForSeconds(0.55f);
        Assert.IsFalse(status.IsCursed);
        Assert.LessOrEqual(enemy.CurrentHealth, hpBeforeCurse - 30f, "Curse phải kích nổ sau delay.");

        // 4. Trả về Pool và spawn lại -> sạch hoàn toàn mọi debuff
        pool.Return(enemyGo);
        yield return null;

        GameObject respawnedGo = pool.Spawn(enemyPrefab, new Vector3(70f, 0f, 0f), Quaternion.identity);
        EnemyController respawnedEnemy = respawnedGo.GetComponent<EnemyController>();
        StatusEffectController respawnedStatus = respawnedGo.GetComponent<StatusEffectController>();

        Assert.IsFalse(respawnedStatus.IsBurning);
        Assert.IsFalse(respawnedStatus.IsFrozen);
        Assert.IsFalse(respawnedStatus.IsCursed);
        Assert.AreEqual(0f, respawnedStatus.FreezeImmunityRemaining, 0.001f);
        Assert.AreEqual(1f, respawnedEnemy.StatusSpeedMultiplier, 0.001f);

        pool.Return(respawnedGo);
        AssertZeroCapturedErrors();
    }

    private static GameObject ResolveNormalEnemyPrefab(EnemySpawner spawner)
    {
        if (spawner != null && spawner.WaveData != null && spawner.WaveData.stages != null && spawner.WaveData.stages.Count > 0)
        {
            WaveDataSO.WaveStage stage0 = spawner.WaveData.stages[0];
            if (stage0 != null && stage0.enemyPool != null && stage0.enemyPool.Count > 0 && stage0.enemyPool[0] != null)
            {
                return stage0.enemyPool[0].prefab;
            }
        }
        return null;
    }

    private IEnumerator EnsurePlayingStateRoutine()
    {
        GameManager gm = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        Assert.IsNotNull(gm, "Không tìm thấy GameManager trong GameScene.");

        if (gm.CurrentState == GameState.MainMenu)
        {
            gm.StartGame();
            yield return null;
        }
        else if (gm.CurrentState != GameState.Playing)
        {
            gm.RestartGame();
            yield return null;
            yield return null;
            DisableSceneSmokeTester();
            gm = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        }

        Assert.IsNotNull(gm);
        Assert.AreEqual(GameState.Playing, gm.CurrentState);
    }

    private static void DisableSceneSmokeTester()
    {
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
        if (comp == null || comp.gameObject == null)
        {
            return;
        }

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
