using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class StageA3IntegrationTests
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

        isolatedSavePath = Path.Combine(Path.GetTempPath(), $"dm_test_{nameof(StageA3IntegrationTests)}_{Guid.NewGuid():N}.json");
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
        CleanupSingletonIfDontDestroyOnLoad(MetaProgressionApplier.Instance);

        yield return null;
    }

    [UnityTest]
    public IEnumerator T01_StartAndBaseline()
    {
        GameManager gm = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();
        BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : Object.FindFirstObjectByType<BossArenaController>();

        Assert.IsNotNull(gm, "Thiếu GameManager trong GameScene.");
        Assert.IsNotNull(playerStatus, "Thiếu PlayerStatus trong GameScene.");
        Assert.IsNotNull(arena, "Thiếu BossArenaController trong GameScene.");

        Assert.AreEqual(GameState.Playing, gm.CurrentState);
        Assert.That(playerStatus.EffectiveSpeed, Is.InRange(3.5f, 4.1f));
        Assert.IsFalse(arena.IsActive, "BossArenaController không được khóa trước khi vào BossPhase.");

        yield return null;
        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T02_WaveAndOffscreenSpawn()
    {
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();
        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();

        Assert.IsNotNull(spawner, "Thiếu EnemySpawner.");
        Assert.IsNotNull(playerStatus, "Thiếu PlayerStatus.");
        Assert.IsNotNull(spawner.WaveData, "EnemySpawner chưa được gắn WaveDataSO.");

        EnemyController normalEnemy = FindAliveNormalEnemy();
        float waitRealtime = 0f;
        while (normalEnemy == null && waitRealtime < 4.5f)
        {
            yield return null;
            waitRealtime += Time.unscaledDeltaTime;
            normalEnemy = FindAliveNormalEnemy();
        }

        Assert.IsNotNull(normalEnemy, "Quá timeout 4.5s nhưng không có quái thường nào sinh ra.");
        float dist = Vector2.Distance(normalEnemy.transform.position, playerStatus.transform.position);
        Assert.GreaterOrEqual(dist, 4.5f, $"Quái '{normalEnemy.EnemyName}' sinh quá gần Player ({dist:0.##}m).");
        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T03_EliteBlueGolemSpawn()
    {
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();
        Assert.IsNotNull(spawner, "Thiếu EnemySpawner.");

        bool spawned = spawner.SpawnEliteNow(closeForTest: false);
        Assert.IsTrue(spawned, "SpawnEliteNow() trả về false.");
        yield return null;

        EnemyController elite = FindAliveEliteGolem();
        Assert.IsNotNull(elite, "Không tìm thấy Elite Blue Golem đang sống.");
        Assert.IsTrue(elite.IsElite && !elite.IsBoss);

        GolemSpriteAnimator anim = elite.GetComponent<GolemSpriteAnimator>();
        GolemBossBehavior behavior = elite.GetComponent<GolemBossBehavior>();
        Assert.IsNotNull(anim);
        Assert.IsTrue(anim.enabled, "GolemSpriteAnimator phải đang bật.");
        Assert.IsNotNull(behavior);
        Assert.IsTrue(behavior.enabled, "GolemBossBehavior phải đang bật.");

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T04_EnterBossPhaseAndTimerFreeze()
    {
        GameManager gm = GameManager.Instance;
        GameTimer timer = GameTimer.Instance != null ? GameTimer.Instance : Object.FindFirstObjectByType<GameTimer>();
        BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : Object.FindFirstObjectByType<BossArenaController>();
        BossPhaseManager bossMgr = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : Object.FindFirstObjectByType<BossPhaseManager>();
        BossHealthBarUI bossUi = Object.FindFirstObjectByType<BossHealthBarUI>();

        Assert.IsNotNull(gm);
        Assert.IsNotNull(timer);
        Assert.IsNotNull(arena);
        Assert.IsNotNull(bossMgr);
        Assert.IsNotNull(bossUi);

        bool entered = gm.EnterBossPhase();
        Assert.IsTrue(entered, "EnterBossPhase() thất bại.");
        Time.timeScale = TestTimeScale;
        yield return null;
        yield return null;

        Assert.AreEqual(GameState.BossPhase, gm.CurrentState);

        float elapsedBefore = timer.ElapsedTime;
        yield return new WaitForSecondsRealtime(0.4f);
        float elapsedAfter = timer.ElapsedTime;
        Assert.AreEqual(elapsedBefore, elapsedAfter, 0.0001f, "GameTimer không được chạy tiếp trong BossPhase.");

        LineRenderer arenaLine = arena.GetComponent<LineRenderer>();
        Assert.IsTrue(arena.IsActive, "BossArenaController chưa bật.");
        Assert.IsNotNull(arenaLine);
        Assert.IsTrue(arenaLine.enabled, "LineRenderer vòng khóa chưa bật.");

        EnemyController boss = bossMgr.ActiveBoss;
        Assert.IsNotNull(boss, "Boss_OrangeGolem chưa xuất hiện.");
        Assert.IsFalse(boss.IsDead);
        Assert.IsTrue(boss.IsBoss);
        Assert.IsTrue(boss.gameObject.activeInHierarchy);

        float bossDist = Vector2.Distance(boss.transform.position, arena.Center);
        Assert.LessOrEqual(bossDist, arena.Radius + 0.5f, "Boss spawn ngoài vòng khóa đấu trường.");
        Assert.IsTrue(bossUi.IsVisible, "BossHealthBarUI chưa hiển thị.");

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T05_CircularArenaClamp()
    {
        yield return EnterBossPhaseForTestRoutine();

        BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : Object.FindFirstObjectByType<BossArenaController>();
        PlayerController playerCtrl = Object.FindFirstObjectByType<PlayerController>();
        Rigidbody2D playerRb = playerCtrl != null ? playerCtrl.GetComponent<Rigidbody2D>() : null;

        Assert.IsNotNull(arena);
        Assert.IsTrue(arena.IsActive);
        Assert.IsNotNull(playerRb);

        Vector2 savedPos = playerRb.position;
        playerRb.position = arena.Center + Vector2.right * (arena.Radius + 4f);

        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        float clampedDist = Vector2.Distance(playerRb.position, arena.Center);
        playerRb.position = savedPos;

        Assert.LessOrEqual(clampedDist, arena.Radius + 0.35f, "Player không bị kẹp vào bên trong vòng khóa đấu trường.");
        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T06_PauseAndLevelUpPreserveBossPhase()
    {
        yield return EnterBossPhaseForTestRoutine();

        GameManager gm = GameManager.Instance;
        XPSystem xp = XPSystem.Instance != null ? XPSystem.Instance : Object.FindFirstObjectByType<XPSystem>();
        UpgradeSystem upg = UpgradeSystem.Instance != null ? UpgradeSystem.Instance : Object.FindFirstObjectByType<UpgradeSystem>();
        BossPhaseManager bossMgr = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : Object.FindFirstObjectByType<BossPhaseManager>();
        BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : Object.FindFirstObjectByType<BossArenaController>();

        Assert.IsNotNull(gm);
        Assert.IsNotNull(xp);
        Assert.IsNotNull(upg);
        Assert.IsNotNull(bossMgr);
        Assert.IsNotNull(arena);

        gm.PauseGame();
        Assert.AreEqual(GameState.Paused, gm.CurrentState);
        gm.ResumeGame();
        Assert.AreEqual(GameState.BossPhase, gm.CurrentState);
        Time.timeScale = TestTimeScale;

        int xpNeeded = Mathf.Max(1, xp.RequiredXP - xp.CurrentXP);
        xp.AddXP(xpNeeded);
        yield return null;

        Assert.AreEqual(GameState.LevelUp, gm.CurrentState);
        bool selected = upg.SelectUpgrade(0);
        Time.timeScale = TestTimeScale;
        yield return null;

        Assert.IsTrue(selected, "SelectUpgrade(0) thất bại.");
        Assert.AreEqual(GameState.BossPhase, gm.CurrentState, "Sau LevelUp phải quay về BossPhase.");
        Assert.IsNotNull(bossMgr.ActiveBoss);
        Assert.IsFalse(bossMgr.ActiveBoss.IsDead);
        Assert.IsTrue(arena.IsActive);

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T07_BossPhase2_LethalSafety_Victory()
    {
        yield return EnterBossPhaseForTestRoutine();

        GameManager gm = GameManager.Instance;
        BossPhaseManager bossMgr = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : Object.FindFirstObjectByType<BossPhaseManager>();
        BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : Object.FindFirstObjectByType<BossArenaController>();
        BossHealthBarUI bossUi = Object.FindFirstObjectByType<BossHealthBarUI>();
        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();
        GameObject playerGo = playerStatus != null ? playerStatus.gameObject : null;

        EnemyController boss = bossMgr != null ? bossMgr.ActiveBoss : null;
        GolemBossBehavior bossBehavior = boss != null ? boss.GetComponent<GolemBossBehavior>() : null;

        Assert.IsNotNull(gm);
        Assert.IsNotNull(boss);
        Assert.IsNotNull(bossBehavior);
        Assert.IsNotNull(arena);
        Assert.IsNotNull(bossUi);

        float dmgPhase2 = boss.MaxHealth * 0.55f;
        boss.TakeDamage(new DamageInfo(dmgPhase2, DamageType.Pure, 0f, Vector2.zero, playerGo, false));
        yield return null;

        Assert.LessOrEqual(boss.CurrentHealth, boss.MaxHealth * 0.5f);
        Assert.IsTrue(bossBehavior.IsEnraged, "Boss dưới 50% HP phải kích hoạt Phase 2 Enrage.");

        boss.TakeDamage(new DamageInfo(boss.CurrentHealth + 100f, DamageType.Pure, 0f, Vector2.zero, playerGo, true));
        yield return null;

        Collider2D bossCol = boss.GetComponent<Collider2D>();
        Assert.IsTrue(bossCol == null || !bossCol.enabled, "Collider2D của Boss phải tắt ngay khi HP <= 0.");
        Assert.IsFalse(bossBehavior.IsTelegraphRingEnabled, "Vòng cảnh báo Ground Slam phải tắt ngay khi HP <= 0.");

        float waitRealtime = 0f;
        while (gm.CurrentState != GameState.Victory && waitRealtime < 5f)
        {
            yield return null;
            waitRealtime += Time.unscaledDeltaTime;
        }

        Assert.AreEqual(GameState.Victory, gm.CurrentState, "Hạ Boss xong phải chuyển sang GameState.Victory.");
        Assert.IsFalse(arena.IsActive, "BossArenaController phải tắt sau Victory.");
        Assert.IsFalse(bossUi.IsVisible, "BossHealthBarUI phải ẩn sau Victory.");

        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator T08_RestartCleanAndZeroErrors()
    {
        yield return EnterBossPhaseForTestRoutine();

        GameManager gm = GameManager.Instance;
        PlayerStatsContainer statsBefore = PlayerStatsContainer.Instance != null
            ? PlayerStatsContainer.Instance
            : Object.FindFirstObjectByType<PlayerStatsContainer>();

        Assert.IsNotNull(gm);
        Assert.IsNotNull(statsBefore);

        statsBefore.AddModifier(StatType.Damage, new StatModifier(15f, StatModType.Flat, this));
        Assert.Greater(CountAllStatModifiers(statsBefore), 0);

        gm.RestartGame();
        yield return null;
        yield return null;

        DisableSceneSmokeTester();

        GameManager gmAfter = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        BossArenaController arenaAfter = BossArenaController.Instance != null ? BossArenaController.Instance : Object.FindFirstObjectByType<BossArenaController>();
        BossHealthBarUI bossUiAfter = Object.FindFirstObjectByType<BossHealthBarUI>();
        PlayerStatsContainer statsAfter = PlayerStatsContainer.Instance != null ? PlayerStatsContainer.Instance : Object.FindFirstObjectByType<PlayerStatsContainer>();

        Assert.IsNotNull(gmAfter);
        Assert.AreEqual(GameState.Playing, gmAfter.CurrentState, "State sau Restart phải về Playing.");

        EnemyController[] allEnemies = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        for (int i = 0; i < allEnemies.Length; i++)
        {
            EnemyController e = allEnemies[i];
            if (e != null && e.IsBoss && e.gameObject.activeInHierarchy)
            {
                Assert.Fail("Vẫn còn Boss_OrangeGolem đang active sau RestartGame().");
            }
        }

        Assert.IsTrue(arenaAfter == null || !arenaAfter.IsActive, "BossArenaController phải tắt sau Restart.");
        Assert.IsTrue(bossUiAfter == null || !bossUiAfter.IsVisible, "BossHealthBarUI phải ẩn sau Restart.");
        Assert.IsNotNull(statsAfter);
        Assert.AreEqual(0, CountAllStatModifiers(statsAfter), "PlayerStatsContainer còn tồn dư modifier sau Restart.");

        AssertZeroCapturedErrors();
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
        Assert.AreEqual(GameState.Playing, gm.CurrentState, "Không đưa được GameManager về Playing ở SetUp.");
    }

    private IEnumerator EnterBossPhaseForTestRoutine()
    {
        GameManager gm = GameManager.Instance;
        Assert.IsNotNull(gm);

        bool entered = gm.EnterBossPhase();
        Assert.IsTrue(entered, "Không chuyển được sang BossPhase.");
        Time.timeScale = TestTimeScale;
        yield return null;
        yield return null;
        Assert.AreEqual(GameState.BossPhase, gm.CurrentState);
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

    private static EnemyController FindAliveNormalEnemy()
    {
        EnemyController[] enemies = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyController e = enemies[i];
            if (e != null && e.gameObject.activeInHierarchy && !e.IsDead && !e.IsElite && !e.IsBoss)
            {
                return e;
            }
        }
        return null;
    }

    private static EnemyController FindAliveEliteGolem()
    {
        EnemyController[] enemies = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyController e = enemies[i];
            if (e != null && e.gameObject.activeInHierarchy && !e.IsDead && e.IsElite && !e.IsBoss)
            {
                return e;
            }
        }
        return null;
    }

    private static int CountAllStatModifiers(PlayerStatsContainer stats)
    {
        if (stats == null) return -1;

        int total = 0;
        Array statTypes = Enum.GetValues(typeof(StatType));
        for (int i = 0; i < statTypes.Length; i++)
        {
            CharacterStat stat = stats.GetStat((StatType)statTypes.GetValue(i));
            if (stat != null && stat.Modifiers != null)
            {
                total += stat.Modifiers.Count;
            }
        }
        return total;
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
