using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class StageA5IntegrationTests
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

        isolatedSavePath = Path.Combine(Path.GetTempPath(), $"dm_test_{nameof(StageA5IntegrationTests)}_{Guid.NewGuid():N}.json");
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
        CleanupSingletonIfDontDestroyOnLoad(SoundManager.Instance);
        CleanupSingletonIfDontDestroyOnLoad(LastLightAtmosphereController.Instance);
        CleanupSingletonIfDontDestroyOnLoad(MetaProgressionApplier.Instance);

        yield return null;
    }

    [UnityTest]
    public IEnumerator A5_01_LightingVolumeAndSoundManagerReady()
    {
        Camera cam = Camera.main;
        Assert.IsNotNull(cam, "Không tìm thấy Main Camera.");

        UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
        Assert.IsNotNull(camData, "Thiếu UniversalAdditionalCameraData trên Main Camera.");
        Assert.IsTrue(camData.renderPostProcessing, "Camera.renderPostProcessing phải bật true. Hãy chạy AlphaA5Setup.");
        Assert.IsTrue((camData.volumeLayerMask & 1) != 0, "Camera.volumeLayerMask phải chứa Default layer (0).");

        Light2D[] lights = Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None);
        int globalCount = 0;
        Light2D playerPointLight = null;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] == null) continue;
            if (lights[i].lightType == Light2D.LightType.Global) globalCount++;
            else if (lights[i].lightType == Light2D.LightType.Point) playerPointLight = lights[i];
        }

        Assert.AreEqual(1, globalCount, "GameScene phải có đúng 1 Global Light 2D.");
        Assert.IsNotNull(playerPointLight, "Player phải có Point Light 2D (PlayerLight2D).");
        Assert.IsTrue(playerPointLight.enabled);

        Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        Volume globalVolume = null;
        for (int i = 0; i < volumes.Length; i++)
        {
            if (volumes[i] != null && volumes[i].isGlobal)
            {
                globalVolume = volumes[i];
                break;
            }
        }

        Assert.IsNotNull(globalVolume, "Thiếu GlobalVolume trong GameScene.");
        Assert.IsNotNull(globalVolume.sharedProfile, "GlobalVolume chưa gắn VolumeProfile.");
        Assert.IsTrue(globalVolume.sharedProfile.TryGet(out Bloom bloom), "VolumeProfile thiếu Bloom.");
        Assert.IsTrue(bloom.intensity.overrideState && bloom.intensity.value > 0f);
        Assert.IsTrue(globalVolume.sharedProfile.TryGet(out Vignette vignette), "VolumeProfile thiếu Vignette.");
        Assert.IsTrue(vignette.intensity.overrideState && vignette.intensity.value > 0f);

        SoundManager sm = SoundManager.Instance != null ? SoundManager.Instance : Object.FindFirstObjectByType<SoundManager>();
        Assert.IsNotNull(sm, "Thiếu SoundManager trong GameScene.");

        Array soundIds = Enum.GetValues(typeof(SoundEffectId));
        for (int i = 0; i < soundIds.Length; i++)
        {
            SoundEffectId id = (SoundEffectId)soundIds.GetValue(i);
            Assert.IsTrue(sm.HasClipFor(id), $"SoundManager thiếu clip (hoặc procedural fallback) cho {id}.");
        }

        sm.PlaySfx(SoundEffectId.Shoot);
        sm.PlaySfx(SoundEffectId.ReloadComplete);

        yield return null;
        AssertZeroCapturedErrors();
    }

    [UnityTest]
    public IEnumerator A5_02_WeaponReloadAutoAimAndBounce()
    {
        WeaponController weapon = Object.FindFirstObjectByType<WeaponController>();
        PlayerController playerCtrl = Object.FindFirstObjectByType<PlayerController>();
        ObjectPoolManager pool = ObjectPoolManager.Instance != null ? ObjectPoolManager.Instance : Object.FindFirstObjectByType<ObjectPoolManager>();
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();

        Assert.IsNotNull(weapon);
        Assert.IsNotNull(playerCtrl);
        Assert.IsNotNull(pool);
        Assert.IsNotNull(spawner);

        GameObject enemyPrefab = ResolveNormalEnemyPrefab(spawner);
        Assert.IsNotNull(enemyPrefab);

        Vector3 playerPos = playerCtrl.transform.position;
        GameObject go1 = pool.Spawn(enemyPrefab, playerPos + new Vector3(0f, 1.3f, 0f), Quaternion.identity);
        GameObject go2 = pool.Spawn(enemyPrefab, playerPos + new Vector3(0f, 2.2f, 0f), Quaternion.identity);

        EnemyController e1 = go1.GetComponent<EnemyController>();
        EnemyController e2 = go2.GetComponent<EnemyController>();
        e1.SetStats(500f, 0f, 0, 10, "BounceTarget1");
        e2.SetStats(500f, 0f, 0, 10, "BounceTarget2");

        WeaponDataSO testWeapon = ScriptableObject.CreateInstance<WeaponDataSO>();
        testWeapon.weaponType = WeaponType.ArcRifle;
        testWeapon.weaponName = "TestBounceRifle";
        testWeapon.damage = 25f;
        testWeapon.fireRate = 0.08f;
        testWeapon.bulletSpeed = 24f;
        testWeapon.range = 12f;
        testWeapon.pierceCount = 1;
        testWeapon.projectileCount = 1;
        testWeapon.magSize = 3;
        testWeapon.reloadDuration = 0.30f;
        testWeapon.firingMoveSpeedMultiplier = 0.65f;
        testWeapon.bounceCount = 1;

        try
        {
            weapon.SwitchWeapon(testWeapon);
            weapon.SetAutoAim(true);

            yield return new WaitForFixedUpdate();
            Physics2D.SyncTransforms();
            yield return null;

            Assert.IsTrue(weapon.IsAutoAimEnabled);
            Assert.Greater(Vector2.Dot(weapon.AimDirection, Vector2.up), 0.92f, "AutoAim phải khóa vào mục tiêu gần nhất ở phía trên.");

            // Phát 1 -> bắn ra đạn có bounceCount = 1
            weapon.TickWeapon(0.10f, fireInputHeld: true, manualReloadPressed: false);
            Assert.AreEqual(2, weapon.CurrentAmmo);
            Assert.AreEqual(0.65f, playerCtrl.ExternalSpeedMultiplier, 0.001f);

            float waitBounce = 0f;
            while ((e1.CurrentHealth >= 500f || e2.CurrentHealth >= 500f) && waitBounce < 1.2f)
            {
                yield return null;
                waitBounce += Time.unscaledDeltaTime;
            }

            Assert.Less(e1.CurrentHealth, 500f, "Đạn phải trúng quái 1.");
            Assert.Less(e2.CurrentHealth, 500f, "Đạn có bounceCount = 1 phải nảy sang quái 2.");

            // Bắn cạn 2 viên còn lại -> vào Reloading
            weapon.TickWeapon(0.12f, fireInputHeld: true, manualReloadPressed: false);
            weapon.TickWeapon(0.12f, fireInputHeld: true, manualReloadPressed: false);

            Assert.AreEqual(0, weapon.CurrentAmmo);
            Assert.AreEqual(WeaponState.Reloading, weapon.CurrentState);
            Assert.AreEqual(1f, playerCtrl.ExternalSpeedMultiplier, 0.001f, "Khi vào Reloading tốc độ di chuyển phải phục hồi 1x.");

            float waitReload = 0f;
            while (weapon.IsReloading && waitReload < 1.5f)
            {
                yield return null;
                waitReload += Time.unscaledDeltaTime;
            }

            Assert.AreEqual(WeaponState.Ready, weapon.CurrentState);
            Assert.AreEqual(3, weapon.CurrentAmmo);
        }
        finally
        {
            pool.Return(go1);
            pool.Return(go2);
            Object.Destroy(testWeapon);
        }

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
