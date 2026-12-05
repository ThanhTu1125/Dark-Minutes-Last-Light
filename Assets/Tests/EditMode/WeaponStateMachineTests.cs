using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class WeaponStateMachineTests
{
    private GameObject testRoot;
    private PlayerStatsContainer statsContainer;
    private PlayerController playerController;
    private WeaponController weaponController;
    private readonly List<Object> createdAssets = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;

        testRoot = new GameObject("Test_WeaponStateMachineRoot");
        testRoot.AddComponent<Rigidbody2D>();
        testRoot.AddComponent<PlayerStatus>();
        statsContainer = testRoot.AddComponent<PlayerStatsContainer>();
        statsContainer.EnsureStatsCreated();
        playerController = testRoot.AddComponent<PlayerController>();
        weaponController = testRoot.AddComponent<WeaponController>();

        WeaponDataSO weaponData = CreateTestWeaponData(
            magSize: 3,
            fireRate: 0.2f,
            reloadDuration: 1.0f,
            firingSpeedMult: 0.65f,
            bounce: 0
        );
        weaponController.SwitchWeapon(weaponData);
    }

    [TearDown]
    public void TearDown()
    {
        if (testRoot != null)
        {
            Object.DestroyImmediate(testRoot);
            testRoot = null;
        }

        for (int i = createdAssets.Count - 1; i >= 0; i--)
        {
            if (createdAssets[i] != null)
            {
                Object.DestroyImmediate(createdAssets[i]);
            }
        }
        createdAssets.Clear();
        Time.timeScale = 1f;
    }

    [Test]
    public void StateMachine_ReadyToFiringToReloadingToReady_AndRaisesOnReload()
    {
        int reloadEventCount = 0;
        void OnReloadHandler(WeaponEventContext ctx) => reloadEventCount++;
        CombatEventBus.OnReload += OnReloadHandler;

        try
        {
            Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);
            Assert.AreEqual(3, weaponController.CurrentAmmo);
            Assert.AreEqual(3, weaponController.MaxAmmo);

            // Phát 1
            weaponController.TickWeapon(0.05f, fireInputHeld: true, manualReloadPressed: false);
            Assert.AreEqual(WeaponState.Firing, weaponController.CurrentState);
            Assert.AreEqual(2, weaponController.CurrentAmmo);

            // Phát 2
            weaponController.TickWeapon(0.25f, fireInputHeld: true, manualReloadPressed: false);
            Assert.AreEqual(1, weaponController.CurrentAmmo);

            // Phát 3 -> hết băng đạn, tự động chuyển Reloading
            weaponController.TickWeapon(0.25f, fireInputHeld: true, manualReloadPressed: false);
            Assert.AreEqual(0, weaponController.CurrentAmmo);
            Assert.AreEqual(WeaponState.Reloading, weaponController.CurrentState);
            Assert.IsTrue(weaponController.IsReloading);

            // Nạp nửa chừng (0.5s / 1.0s)
            weaponController.TickWeapon(0.50f, fireInputHeld: false, manualReloadPressed: false);
            Assert.AreEqual(WeaponState.Reloading, weaponController.CurrentState);
            Assert.AreEqual(0.50f, weaponController.ReloadProgress, 0.02f);

            // Hoàn tất nạp đạn
            weaponController.TickWeapon(0.55f, fireInputHeld: false, manualReloadPressed: false);
            Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);
            Assert.AreEqual(3, weaponController.CurrentAmmo);
            Assert.AreEqual(1, reloadEventCount);
        }
        finally
        {
            CombatEventBus.OnReload -= OnReloadHandler;
        }
    }

    [Test]
    public void ManualReload_TriggersWhenAmmoNotFull_AndIgnoresWhenFull()
    {
        // Đạn đầy -> bấm nạp thủ công không kích hoạt Reloading
        weaponController.TickWeapon(0.05f, fireInputHeld: false, manualReloadPressed: true);
        Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);

        // Bắn 1 viên -> còn 2/3 -> bấm nạp thủ công phải vào Reloading
        weaponController.TickWeapon(0.05f, fireInputHeld: true, manualReloadPressed: false);
        Assert.AreEqual(2, weaponController.CurrentAmmo);

        weaponController.TickWeapon(0.05f, fireInputHeld: false, manualReloadPressed: true);
        Assert.AreEqual(WeaponState.Reloading, weaponController.CurrentState);

        weaponController.TickWeapon(1.05f, fireInputHeld: false, manualReloadPressed: false);
        Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);
        Assert.AreEqual(3, weaponController.CurrentAmmo);
    }

    [Test]
    public void ReloadSpeedStat_ShortensReloadDuration()
    {
        statsContainer.AddModifier(StatType.ReloadSpeed, new StatModifier(1.0f, StatModType.PercentAdd, this));
        Assert.AreEqual(2.0f, statsContainer.GetValue(StatType.ReloadSpeed), 0.001f);

        // Bắn 1 viên rồi nạp thủ công -> thời gian nạp gốc 1.0s giảm còn 0.5s
        weaponController.TickWeapon(0.05f, fireInputHeld: true, manualReloadPressed: false);
        weaponController.TickWeapon(0.05f, fireInputHeld: false, manualReloadPressed: true);
        Assert.AreEqual(WeaponState.Reloading, weaponController.CurrentState);

        weaponController.TickWeapon(0.45f, fireInputHeld: false, manualReloadPressed: false);
        Assert.AreEqual(WeaponState.Reloading, weaponController.CurrentState);

        weaponController.TickWeapon(0.10f, fireInputHeld: false, manualReloadPressed: false);
        Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);
        Assert.AreEqual(3, weaponController.CurrentAmmo);
    }

    [Test]
    public void FiringMoveSpeedMultiplier_AppliesWhileFiring_AndRestoresOnReloadOrReset()
    {
        Assert.AreEqual(1f, playerController.ExternalSpeedMultiplier, 0.001f);

        // Đang bắn -> tốc độ giảm còn 0.65x
        weaponController.TickWeapon(0.05f, fireInputHeld: true, manualReloadPressed: false);
        Assert.AreEqual(WeaponState.Firing, weaponController.CurrentState);
        Assert.AreEqual(0.65f, playerController.ExternalSpeedMultiplier, 0.001f);

        // Nhả nút bắn -> phục hồi 1.0x
        weaponController.TickWeapon(0.05f, fireInputHeld: false, manualReloadPressed: false);
        Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);
        Assert.AreEqual(1f, playerController.ExternalSpeedMultiplier, 0.001f);

        // Bắn lại rồi bấm nạp thủ công -> lập tức phục hồi 1.0x
        weaponController.TickWeapon(0.25f, fireInputHeld: true, manualReloadPressed: false);
        Assert.AreEqual(0.65f, playerController.ExternalSpeedMultiplier, 0.001f);

        weaponController.TickWeapon(0.05f, fireInputHeld: false, manualReloadPressed: true);
        Assert.AreEqual(WeaponState.Reloading, weaponController.CurrentState);
        Assert.AreEqual(1f, playerController.ExternalSpeedMultiplier, 0.001f);

        // ResetWeapon() đưa về Ready + đầy đạn + ExternalSpeedMultiplier = 1f
        weaponController.ResetWeapon();
        Assert.AreEqual(WeaponState.Ready, weaponController.CurrentState);
        Assert.AreEqual(3, weaponController.CurrentAmmo);
        Assert.AreEqual(1f, playerController.ExternalSpeedMultiplier, 0.001f);
    }

    private WeaponDataSO CreateTestWeaponData(
        int magSize,
        float fireRate,
        float reloadDuration,
        float firingSpeedMult,
        int bounce)
    {
        WeaponDataSO data = ScriptableObject.CreateInstance<WeaponDataSO>();
        data.weaponType = WeaponType.Pistol;
        data.weaponName = "TestPistol";
        data.damage = 10f;
        data.fireRate = fireRate;
        data.bulletSpeed = 16f;
        data.range = 14f;
        data.pierceCount = 1;
        data.projectileCount = 1;
        data.magSize = magSize;
        data.reloadDuration = reloadDuration;
        data.firingMoveSpeedMultiplier = firingSpeedMult;
        data.bounceCount = bounce;
        createdAssets.Add(data);
        return data;
    }
}
