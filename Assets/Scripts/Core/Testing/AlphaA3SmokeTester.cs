using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Auto Smoke-Test chạy trong Play Mode cho toàn bộ Chặng A3 (WaveData, Off-screen Spawn,
/// Elite Blue Golem, BossPhase, Timer Freeze, Circular Arena Clamp, Pause/LevelUp Preserve,
/// Phase 2 Enrage, Lethal Safety, Victory & Restart Clean).
/// Kích hoạt bằng phím F10 hoặc ContextMenu, không chỉnh sửa logic gameplay.
/// </summary>
public class AlphaA3SmokeTester : MonoBehaviour
{
    private struct TestResult
    {
        public string Name;
        public bool Passed;
        public string Reason;
    }

    private sealed class PendingRestartState
    {
        public readonly List<TestResult> Results = new List<TestResult>(8);
        public bool PauseAfterFinish;
    }

    [Header("Cấu hình Auto Smoke-Test (Chặng A3)")]
    [Tooltip("Nếu bật, tự động chạy Smoke-Test sau 0.5s kể từ lúc vào Play Mode.")]
    [SerializeField] private bool autoRunOnPlay = false;

    [Tooltip("Tăng tốc chạy test (~4-5 giây). Luôn khôi phục Time.timeScale = 1f khi kết thúc hoặc OnDestroy.")]
    [SerializeField, Min(0.1f)] private float testTimeScale = 3f;

    [Tooltip("Nếu bật, tạm dừng game (GameState.Paused) sau khi hoàn tất toàn bộ bài test.")]
    [SerializeField] private bool pauseGameAfterFinish = false;

    private static PendingRestartState pendingRestart;
    private static int capturedErrors;
    private static string firstCapturedError;
    private static bool isLogHookRegistered;

    private bool isRunning;

    private void Start()
    {
        if (pendingRestart != null)
        {
            StartCoroutine(CompleteRestartVerificationRoutine());
            return;
        }

        if (autoRunOnPlay)
        {
            StartCoroutine(AutoRunDelayedRoutine());
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame)
        {
            RunSmokeTest();
        }
    }

    private void OnDestroy()
    {
        // Nếu đang chờ Scene reload cho T08 thì giữ nguyên log hook và pendingRestart cho instance mới
        if (pendingRestart != null)
        {
            return;
        }

        if (isRunning)
        {
            Time.timeScale = 1f;
            isRunning = false;
        }

        UnregisterLogHook();
    }

    [ContextMenu("Run Stage A3 Smoke Test")]
    public void RunSmokeTest()
    {
        if (isRunning || pendingRestart != null)
        {
            Debug.LogWarning("[AlphaA3SmokeTester] Smoke-Test đang chạy, bỏ qua yêu cầu trùng lặp.");
            return;
        }

        StartCoroutine(RunAllTestsRoutine());
    }

    private IEnumerator AutoRunDelayedRoutine()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        if (!isRunning && pendingRestart == null)
        {
            RunSmokeTest();
        }
    }

    private IEnumerator RunAllTestsRoutine()
    {
        isRunning = true;
        List<TestResult> results = new List<TestResult>(8);

        capturedErrors = 0;
        firstCapturedError = null;
        RegisterLogHook();

        Time.timeScale = Mathf.Max(0.1f, testTimeScale);

        // =====================================================================
        // T01_StartAndBaseline
        // =====================================================================
        {
            GameManager gm = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            PlayerStatus playerStatus = FindFirstObjectByType<PlayerStatus>();
            BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();

            if (gm != null && gm.CurrentState == GameState.MainMenu)
            {
                gm.StartGame();
                yield return null;
                Time.timeScale = Mathf.Max(0.1f, testTimeScale);
            }

            if (gm == null || playerStatus == null || arena == null)
            {
                results.Add(Fail("T01_StartAndBaseline", "Thiếu GameManager, PlayerStatus hoặc BossArenaController."));
            }
            else if (gm.CurrentState != GameState.Playing)
            {
                results.Add(Fail("T01_StartAndBaseline", $"CurrentState={gm.CurrentState}, kỳ vọng Playing."));
            }
            else if (playerStatus.EffectiveSpeed < 3.5f || playerStatus.EffectiveSpeed > 4.1f)
            {
                results.Add(Fail("T01_StartAndBaseline", $"EffectiveSpeed={playerStatus.EffectiveSpeed:0.##} ngoài khoảng [3.5, 4.1]."));
            }
            else if (arena.IsActive)
            {
                results.Add(Fail("T01_StartAndBaseline", "BossArenaController đã khóa trước khi vào BossPhase."));
            }
            else
            {
                results.Add(Pass("T01_StartAndBaseline", $"State=Playing, Speed={playerStatus.EffectiveSpeed:0.##}, Arena=Unlocked"));
            }
        }

        // =====================================================================
        // T02_WaveAndOffscreenSpawn
        // =====================================================================
        {
            EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
            PlayerStatus playerStatus = FindFirstObjectByType<PlayerStatus>();

            if (spawner == null || playerStatus == null)
            {
                results.Add(Fail("T02_WaveAndOffscreenSpawn", "Thiếu EnemySpawner hoặc PlayerStatus."));
            }
            else if (spawner.WaveData == null)
            {
                results.Add(Fail("T02_WaveAndOffscreenSpawn", "EnemySpawner chưa được gắn WaveDataSO."));
            }
            else
            {
                EnemyController normalEnemy = FindAliveNormalEnemy();
                float waitRealtime = 0f;
                while (normalEnemy == null && waitRealtime < 4.5f)
                {
                    yield return null;
                    waitRealtime += Time.unscaledDeltaTime;
                    normalEnemy = FindAliveNormalEnemy();
                }

                if (normalEnemy == null)
                {
                    results.Add(Fail("T02_WaveAndOffscreenSpawn", "Quá thời gian chờ (4.5s) mà không có quái thường nào sinh ra."));
                }
                else
                {
                    float dist = Vector2.Distance(normalEnemy.transform.position, playerStatus.transform.position);
                    if (dist < 4.5f)
                    {
                        results.Add(Fail("T02_WaveAndOffscreenSpawn", $"Quái '{normalEnemy.EnemyName}' sinh quá gần Player (dist={dist:0.##} < 4.5)."));
                    }
                    else
                    {
                        results.Add(Pass("T02_WaveAndOffscreenSpawn", $"WaveData={spawner.WaveData.name}, {normalEnemy.EnemyName} dist={dist:0.##}m"));
                    }
                }
            }
        }

        // =====================================================================
        // T03_EliteBlueGolemSpawn
        // =====================================================================
        {
            EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
            if (spawner == null)
            {
                results.Add(Fail("T03_EliteBlueGolemSpawn", "Không tìm thấy EnemySpawner."));
            }
            else
            {
                bool spawned = spawner.SpawnEliteNow(closeForTest: false);
                yield return null;

                EnemyController elite = FindAliveEliteGolem();
                if (!spawned || elite == null)
                {
                    results.Add(Fail("T03_EliteBlueGolemSpawn", "SpawnEliteNow() thất bại hoặc không tìm thấy Elite Golem đang sống."));
                }
                else
                {
                    GolemSpriteAnimator anim = elite.GetComponent<GolemSpriteAnimator>();
                    GolemBossBehavior behavior = elite.GetComponent<GolemBossBehavior>();
                    if (anim == null || !anim.enabled || behavior == null || !behavior.enabled)
                    {
                        results.Add(Fail("T03_EliteBlueGolemSpawn", "Elite Golem thiếu hoặc tắt GolemSpriteAnimator / GolemBossBehavior."));
                    }
                    else
                    {
                        results.Add(Pass("T03_EliteBlueGolemSpawn", $"Spawned '{elite.EnemyName}' (IsElite={elite.IsElite}, IsBoss={elite.IsBoss})"));
                    }
                }
            }
        }

        // =====================================================================
        // T04_EnterBossPhaseAndTimerFreeze
        // =====================================================================
        {
            GameManager gm = GameManager.Instance;
            GameTimer timer = GameTimer.Instance != null ? GameTimer.Instance : FindFirstObjectByType<GameTimer>();
            BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();
            BossPhaseManager bossMgr = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : FindFirstObjectByType<BossPhaseManager>();
            BossHealthBarUI bossUi = FindFirstObjectByType<BossHealthBarUI>();

            if (gm == null || timer == null || arena == null || bossMgr == null || bossUi == null)
            {
                results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", "Thiếu một trong các hệ thống BossPhase (GM/Timer/Arena/BossPhaseMgr/BossUI)."));
            }
            else
            {
                bool entered = gm.EnterBossPhase();
                Time.timeScale = Mathf.Max(0.1f, testTimeScale);
                yield return null;
                yield return null;

                float elapsedBefore = timer.ElapsedTime;
                yield return new WaitForSecondsRealtime(0.4f);
                float elapsedAfter = timer.ElapsedTime;

                LineRenderer arenaLine = arena.GetComponent<LineRenderer>();
                EnemyController boss = bossMgr.ActiveBoss;

                if (!entered || gm.CurrentState != GameState.BossPhase)
                {
                    results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", $"Không vào được GameState.BossPhase (CurrentState={gm.CurrentState})."));
                }
                else if (Mathf.Abs(elapsedAfter - elapsedBefore) > 0.0001f)
                {
                    results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", $"GameTimer vẫn chạy trong BossPhase ({elapsedBefore:0.000} -> {elapsedAfter:0.000})."));
                }
                else if (!arena.IsActive || arenaLine == null || !arenaLine.enabled)
                {
                    results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", "BossArenaController hoặc LineRenderer chưa bật."));
                }
                else if (boss == null || boss.IsDead || !boss.IsBoss || !boss.gameObject.activeInHierarchy)
                {
                    results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", "Boss_OrangeGolem chưa xuất hiện hoặc đã chết."));
                }
                else
                {
                    float bossDist = Vector2.Distance(boss.transform.position, arena.Center);
                    if (bossDist > arena.Radius + 0.5f)
                    {
                        results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", $"Boss ở ngoài vòng khóa ({bossDist:0.##} > {arena.Radius + 0.5f:0.##})."));
                    }
                    else if (!bossUi.IsVisible)
                    {
                        results.Add(Fail("T04_EnterBossPhaseAndTimerFreeze", "BossHealthBarUI chưa hiển thị."));
                    }
                    else
                    {
                        results.Add(Pass("T04_EnterBossPhaseAndTimerFreeze", $"TimerFrozen={elapsedAfter:0.00}s, BossDist={bossDist:0.##}/{arena.Radius:0.##}m"));
                    }
                }
            }
        }

        // =====================================================================
        // T05_CircularArenaClamp
        // =====================================================================
        {
            BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();
            PlayerController playerCtrl = FindFirstObjectByType<PlayerController>();
            Rigidbody2D playerRb = playerCtrl != null ? playerCtrl.GetComponent<Rigidbody2D>() : null;

            if (arena == null || !arena.IsActive || playerRb == null)
            {
                results.Add(Fail("T05_CircularArenaClamp", "Arena chưa active hoặc thiếu PlayerController/Rigidbody2D."));
            }
            else
            {
                Vector2 savedPos = playerRb.position;
                playerRb.position = arena.Center + Vector2.right * (arena.Radius + 4f);

                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                float clampedDist = Vector2.Distance(playerRb.position, arena.Center);
                playerRb.position = savedPos;

                if (clampedDist > arena.Radius + 0.35f)
                {
                    results.Add(Fail("T05_CircularArenaClamp", $"Player không bị kẹp vào vòng tròn (dist={clampedDist:0.##} > {arena.Radius + 0.35f:0.##})."));
                }
                else
                {
                    results.Add(Pass("T05_CircularArenaClamp", $"Clamped dist={clampedDist:0.##}m <= {arena.Radius + 0.35f:0.##}m"));
                }
            }
        }

        // =====================================================================
        // T06_PauseAndLevelUpPreserveBossPhase
        // =====================================================================
        {
            GameManager gm = GameManager.Instance;
            XPSystem xp = XPSystem.Instance != null ? XPSystem.Instance : FindFirstObjectByType<XPSystem>();
            UpgradeSystem upg = UpgradeSystem.Instance != null ? UpgradeSystem.Instance : FindFirstObjectByType<UpgradeSystem>();
            BossPhaseManager bossMgr = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : FindFirstObjectByType<BossPhaseManager>();
            BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();

            if (gm == null || xp == null || upg == null || bossMgr == null || arena == null)
            {
                results.Add(Fail("T06_PauseAndLevelUpPreserveBossPhase", "Thiếu GameManager, XPSystem, UpgradeSystem, BossPhaseManager hoặc Arena."));
            }
            else
            {
                gm.PauseGame();
                GameState stateAfterPause = gm.CurrentState;
                gm.ResumeGame();
                GameState stateAfterResume = gm.CurrentState;
                Time.timeScale = Mathf.Max(0.1f, testTimeScale);

                if (stateAfterPause != GameState.Paused || stateAfterResume != GameState.BossPhase)
                {
                    results.Add(Fail("T06_PauseAndLevelUpPreserveBossPhase", $"Pause/Resume sai state: Paused={stateAfterPause}, Resumed={stateAfterResume}."));
                }
                else
                {
                    int xpNeeded = Mathf.Max(1, xp.RequiredXP - xp.CurrentXP);
                    xp.AddXP(xpNeeded);
                    yield return null;

                    GameState stateInLevelUp = gm.CurrentState;
                    bool selected = upg.SelectUpgrade(0);
                    Time.timeScale = Mathf.Max(0.1f, testTimeScale);
                    yield return null;

                    if (stateInLevelUp != GameState.LevelUp)
                    {
                        results.Add(Fail("T06_PauseAndLevelUpPreserveBossPhase", $"Không vào GameState.LevelUp sau khi bơm {xpNeeded} XP (State={stateInLevelUp})."));
                    }
                    else if (!selected || gm.CurrentState != GameState.BossPhase)
                    {
                        results.Add(Fail("T06_PauseAndLevelUpPreserveBossPhase", $"SelectUpgrade(0)={selected}, State={gm.CurrentState} (kỳ vọng BossPhase)."));
                    }
                    else if (bossMgr.ActiveBoss == null || bossMgr.ActiveBoss.IsDead || !arena.IsActive)
                    {
                        results.Add(Fail("T06_PauseAndLevelUpPreserveBossPhase", "Boss hoặc vòng khóa bị mất sau LevelUp."));
                    }
                    else
                    {
                        results.Add(Pass("T06_PauseAndLevelUpPreserveBossPhase", "Pause/Resume & LevelUp bảo toàn BossPhase + Boss + Arena"));
                    }
                }
            }
        }

        // =====================================================================
        // T07_BossPhase2_LethalSafety_Victory
        // =====================================================================
        {
            GameManager gm = GameManager.Instance;
            BossPhaseManager bossMgr = BossPhaseManager.Instance != null ? BossPhaseManager.Instance : FindFirstObjectByType<BossPhaseManager>();
            BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();
            BossHealthBarUI bossUi = FindFirstObjectByType<BossHealthBarUI>();
            PlayerStatus playerStatus = FindFirstObjectByType<PlayerStatus>();
            GameObject playerGo = playerStatus != null ? playerStatus.gameObject : null;

            EnemyController boss = bossMgr != null ? bossMgr.ActiveBoss : null;
            GolemBossBehavior bossBehavior = boss != null ? boss.GetComponent<GolemBossBehavior>() : null;

            if (gm == null || boss == null || bossBehavior == null || arena == null || bossUi == null)
            {
                results.Add(Fail("T07_BossPhase2_LethalSafety_Victory", "Thiếu Boss hoặc hệ thống BossPhase để kiểm tra Phase 2 & Victory."));
            }
            else
            {
                float dmgPhase2 = boss.MaxHealth * 0.55f;
                boss.TakeDamage(new DamageInfo(dmgPhase2, DamageType.Pure, 0f, Vector2.zero, playerGo, false));
                yield return null;

                if (boss.CurrentHealth > boss.MaxHealth * 0.5f || !bossBehavior.IsEnraged)
                {
                    results.Add(Fail("T07_BossPhase2_LethalSafety_Victory", $"Chưa kích hoạt Phase 2 Enrage (HP={boss.CurrentHealth:0.#}/{boss.MaxHealth:0.#}, IsEnraged={bossBehavior.IsEnraged})."));
                }
                else
                {
                    boss.TakeDamage(new DamageInfo(boss.CurrentHealth + 100f, DamageType.Pure, 0f, Vector2.zero, playerGo, true));
                    yield return null;

                    Collider2D bossCol = boss.GetComponent<Collider2D>();
                    bool colDisabled = bossCol == null || !bossCol.enabled;
                    bool ringHidden = !bossBehavior.IsTelegraphRingEnabled;

                    if (!colDisabled || !ringHidden)
                    {
                        results.Add(Fail("T07_BossPhase2_LethalSafety_Victory", $"Lethal safety lỗi ở frame kế tiếp: ColDisabled={colDisabled}, RingHidden={ringHidden}."));
                    }
                    else
                    {
                        float waitRealtime = 0f;
                        while (gm.CurrentState != GameState.Victory && waitRealtime < 5f)
                        {
                            yield return null;
                            waitRealtime += Time.unscaledDeltaTime;
                        }

                        if (gm.CurrentState != GameState.Victory)
                        {
                            results.Add(Fail("T07_BossPhase2_LethalSafety_Victory", $"Quá timeout 5s vẫn chưa vào Victory (State={gm.CurrentState})."));
                        }
                        else if (arena.IsActive || bossUi.IsVisible)
                        {
                            results.Add(Fail("T07_BossPhase2_LethalSafety_Victory", $"Victory xong nhưng Arena({arena.IsActive}) hoặc BossUI({bossUi.IsVisible}) chưa tắt."));
                        }
                        else
                        {
                            results.Add(Pass("T07_BossPhase2_LethalSafety_Victory", $"Enrage=OK, LethalSafe=OK, Victory in {waitRealtime:0.00}s"));
                        }
                    }
                }
            }
        }

        // =====================================================================
        // T08_RestartCleanAndZeroErrors
        // =====================================================================
        {
            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                results.Add(Fail("T08_RestartCleanAndZeroErrors", "Không tìm thấy GameManager để gọi RestartGame()."));
                FinalizeAndPrintSummary(results);
                yield break;
            }

            PendingRestartState state = new PendingRestartState();
            state.Results.AddRange(results);
            state.PauseAfterFinish = pauseGameAfterFinish;
            pendingRestart = state;

            gm.RestartGame();

            // Nếu RestartGame() dùng soft-reset (không reload scene), instance này vẫn sống để kiểm tra tiếp
            yield return null;
            yield return null;

            if (pendingRestart != null)
            {
                CompleteRestartVerificationNow();
            }
        }
    }

    private IEnumerator CompleteRestartVerificationRoutine()
    {
        yield return null;
        yield return null;
        CompleteRestartVerificationNow();
    }

    private void CompleteRestartVerificationNow()
    {
        PendingRestartState state = pendingRestart;
        pendingRestart = null;

        if (state == null)
        {
            return;
        }

        GameManager gm = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
        BossArenaController arena = BossArenaController.Instance != null ? BossArenaController.Instance : FindFirstObjectByType<BossArenaController>();
        BossHealthBarUI bossUi = FindFirstObjectByType<BossHealthBarUI>();
        PlayerStatsContainer stats = PlayerStatsContainer.Instance != null ? PlayerStatsContainer.Instance : FindFirstObjectByType<PlayerStatsContainer>();

        bool hasActiveBoss = false;
        EnemyController[] allEnemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        for (int i = 0; i < allEnemies.Length; i++)
        {
            EnemyController e = allEnemies[i];
            if (e != null && e.IsBoss && e.gameObject.activeInHierarchy)
            {
                hasActiveBoss = true;
                break;
            }
        }

        int totalMods = CountAllStatModifiers(stats);

        if (gm == null || gm.CurrentState != GameState.Playing)
        {
            state.Results.Add(Fail("T08_RestartCleanAndZeroErrors", $"State sau Restart={gm?.CurrentState}, kỳ vọng Playing."));
        }
        else if (hasActiveBoss)
        {
            state.Results.Add(Fail("T08_RestartCleanAndZeroErrors", "Vẫn còn Boss_OrangeGolem đang active sau Restart."));
        }
        else if (arena != null && arena.IsActive)
        {
            state.Results.Add(Fail("T08_RestartCleanAndZeroErrors", "BossArenaController vẫn đang bật sau Restart."));
        }
        else if (bossUi != null && bossUi.IsVisible)
        {
            state.Results.Add(Fail("T08_RestartCleanAndZeroErrors", "BossHealthBarUI vẫn đang hiển thị sau Restart."));
        }
        else if (stats == null || totalMods != 0)
        {
            state.Results.Add(Fail("T08_RestartCleanAndZeroErrors", $"PlayerStatsContainer còn tồn dư modifier (Mods={totalMods})."));
        }
        else if (capturedErrors > 0)
        {
            state.Results.Add(Fail("T08_RestartCleanAndZeroErrors", $"Phát sinh {capturedErrors} Error/Exception (Đầu tiên: {firstCapturedError})."));
        }
        else
        {
            state.Results.Add(Pass("T08_RestartCleanAndZeroErrors", "Playing, NoBoss, ArenaOff, UIHidden, Mods=0, Errors=0"));
        }

        FinalizeAndPrintSummary(state.Results, state.PauseAfterFinish);
    }

    private void FinalizeAndPrintSummary(List<TestResult> results, bool? pauseOverride = null)
    {
        UnregisterLogHook();
        isRunning = false;

        bool shouldPause = pauseOverride ?? pauseGameAfterFinish;
        Time.timeScale = 1f;
        if (shouldPause && GameManager.Instance != null && GameManager.Instance.IsCombatActive)
        {
            GameManager.Instance.PauseGame();
        }

        int passedCount = 0;
        for (int i = 0; i < results.Count; i++)
        {
            if (results[i].Passed)
            {
                passedCount++;
            }
        }

        StringBuilder sb = new StringBuilder(512);
        sb.AppendLine($"=== STAGE A3 SMOKE TEST SUMMARY: {passedCount}/{results.Count} PASSED | Errors: {capturedErrors} ===");
        for (int i = 0; i < results.Count; i++)
        {
            TestResult r = results[i];
            string tag = r.Passed ? "[PASS]" : "[FAIL]";
            sb.Append(tag).Append(' ').Append(r.Name);
            if (!string.IsNullOrEmpty(r.Reason))
            {
                sb.Append(" - ").Append(r.Reason);
            }
            sb.AppendLine();
        }

        if (passedCount == results.Count && capturedErrors == 0)
        {
            Debug.Log(sb.ToString());
        }
        else
        {
            Debug.LogError(sb.ToString());
        }
    }

    private static EnemyController FindAliveNormalEnemy()
    {
        EnemyController[] enemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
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
        EnemyController[] enemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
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

    private static void RegisterLogHook()
    {
        if (!isLogHookRegistered)
        {
            Application.logMessageReceived += HandleLogMessage;
            isLogHookRegistered = true;
        }
    }

    private static void UnregisterLogHook()
    {
        if (isLogHookRegistered)
        {
            Application.logMessageReceived -= HandleLogMessage;
            isLogHookRegistered = false;
        }
    }

    private static void HandleLogMessage(string condition, string stackTrace, LogType type)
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

    private static TestResult Pass(string name, string reason) => new TestResult
    {
        Name = name,
        Passed = true,
        Reason = reason
    };

    private static TestResult Fail(string name, string reason) => new TestResult
    {
        Name = name,
        Passed = false,
        Reason = reason
    };
}
