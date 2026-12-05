using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class StatusEffectTests
{
    private readonly List<Object> createdObjects = new List<Object>();
    private StatusEffectConfigSO testConfig;

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;

        testConfig = ScriptableObject.CreateInstance<StatusEffectConfigSO>();
        testConfig.burnDuration = 2.5f;
        testConfig.burnTickInterval = 0.5f;
        testConfig.burnBaseTickDamage = 4f;
        testConfig.burnMaxStacks = 3;

        testConfig.freezeDuration = 2.0f;
        testConfig.bossFreezeDurationMultiplier = 0.45f;
        testConfig.freezeImmunityDuration = 0.5f;
        testConfig.eliteBossFreezeImmunityDuration = 2.5f;
        testConfig.shatterDamageThresholdRatio = 0.20f;
        testConfig.shatterMinThresholdDamage = 15f;
        testConfig.shatterMaxHpPercent = 0.20f;
        testConfig.bossShatterMaxHpPercent = 0.06f;
        testConfig.shatterAoERadius = 0f; // Cô lập 1 mục tiêu trong EditMode unit test

        testConfig.curseDelay = 0.85f;
        testConfig.curseBaseDamage = 35f;
        testConfig.curseWeaponDamageRatio = 1.5f;
        createdObjects.Add(testConfig);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                Object.DestroyImmediate(createdObjects[i]);
            }
        }
        createdObjects.Clear();
        Time.timeScale = 1f;
    }

    [Test]
    public void Burn_TicksDamageAndCapsStacks()
    {
        EnemyController enemy = CreateTestEnemy(maxHp: 200f, isElite: false, isBoss: false, out StatusEffectController status);

        status.ApplyBurn(null, tickDamagePerStack: 5f);
        status.ApplyBurn(null, tickDamagePerStack: 5f);
        status.ApplyBurn(null, tickDamagePerStack: 5f);
        status.ApplyBurn(null, tickDamagePerStack: 5f); // MaxStacks = 3

        Assert.IsTrue(status.IsBurning);
        Assert.AreEqual(3, status.BurnStacks);

        // Chưa tới 0.5s -> chưa tick
        status.Tick(0.40f);
        Assert.AreEqual(200f, enemy.CurrentHealth, 0.001f);

        // Qua 0.5s -> tick 15 dmg (3 stacks * 5)
        status.Tick(0.15f);
        Assert.AreEqual(185f, enemy.CurrentHealth, 0.001f);

        // Hết duration 2.5s -> hết Burn (tổng 5 ticks = 75 dmg)
        status.Tick(2.10f);
        Assert.IsFalse(status.IsBurning);
        Assert.AreEqual(0, status.BurnStacks);
        Assert.AreEqual(125f, enemy.CurrentHealth, 0.001f);
    }

    [Test]
    public void Freeze_LocksMovementAnimation_TriggersShatter_AndGrantsImmunity()
    {
        EnemyController enemy = CreateTestEnemy(maxHp: 200f, isElite: false, isBoss: false, out StatusEffectController status);
        GolemSpriteAnimator golemAnim = enemy.GetComponent<GolemSpriteAnimator>();

        bool frozen = status.ApplyFreeze(null);
        Assert.IsTrue(frozen);
        Assert.IsTrue(status.IsFrozen);
        Assert.IsTrue(enemy.IsFrozen);
        Assert.AreEqual(0f, enemy.StatusSpeedMultiplier, 0.001f);
        Assert.IsTrue(golemAnim.IsAnimationPaused);

        // Ngưỡng Shatter = max(15, 200 * 0.20) = 40
        enemy.TakeDamage(new DamageInfo(20f, DamageType.Physical, 0f, Vector2.zero, null, false, true));
        Assert.IsTrue(status.IsFrozen);

        // Đạt 45 >= 40 -> kích nổ Shatter gây 20% MaxHP = 40 Frost damage
        enemy.TakeDamage(new DamageInfo(25f, DamageType.Physical, 0f, Vector2.zero, null, false, true));
        Assert.IsFalse(status.IsFrozen);
        Assert.IsFalse(enemy.IsFrozen);
        Assert.AreEqual(1f, enemy.StatusSpeedMultiplier, 0.001f);
        Assert.IsFalse(golemAnim.IsAnimationPaused);
        Assert.AreEqual(115f, enemy.CurrentHealth, 0.001f); // 200 - 20 - 25 - 40 = 115

        // Đang miễn nhiễm đóng băng (0.5s) -> không thể đóng băng ngay lập tức
        Assert.Greater(status.FreezeImmunityRemaining, 0f);
        Assert.IsFalse(status.ApplyFreeze(null));

        // Hết miễn nhiễm -> đóng băng lại được
        status.Tick(0.60f);
        Assert.AreEqual(0f, status.FreezeImmunityRemaining, 0.001f);
        Assert.IsTrue(status.ApplyFreeze(null));
    }

    [Test]
    public void Freeze_BossHasShorterDurationAndLongerImmunity()
    {
        EnemyController boss = CreateTestEnemy(maxHp: 1600f, isElite: true, isBoss: true, out StatusEffectController status);

        Assert.IsTrue(status.ApplyFreeze(null));
        Assert.IsTrue(status.IsFrozen);

        // Duration Boss = 2.0 * 0.45 = 0.9s -> sau 0.95s phải tự hết Freeze và vào Immunity 2.5s
        status.Tick(0.95f);
        Assert.IsFalse(status.IsFrozen);
        Assert.Greater(status.FreezeImmunityRemaining, 2.0f);
        Assert.IsFalse(status.ApplyFreeze(null));
    }

    [Test]
    public void Curse_DetonatesOnceAfterDelay()
    {
        EnemyController enemy = CreateTestEnemy(maxHp: 200f, isElite: false, isBoss: false, out StatusEffectController status);

        Assert.IsTrue(status.ApplyCurse(null, detonationDamage: 60f));
        Assert.IsTrue(status.IsCursed);

        // Lần gắn thứ 2 khi đang Curse không reset ngược timer
        status.Tick(0.50f);
        Assert.IsFalse(status.ApplyCurse(null, detonationDamage: 75f));

        // Chưa tới 0.85s -> chưa nổ
        status.Tick(0.25f);
        Assert.IsTrue(status.IsCursed);
        Assert.AreEqual(200f, enemy.CurrentHealth, 0.001f);

        // Qua 0.85s -> nổ đúng 1 lần (lấy dmg cao nhất = 75)
        status.Tick(0.20f);
        Assert.IsFalse(status.IsCursed);
        Assert.AreEqual(125f, enemy.CurrentHealth, 0.001f);

        // Tick tiếp không nổ lặp lại
        status.Tick(1.0f);
        Assert.AreEqual(125f, enemy.CurrentHealth, 0.001f);
    }

    [Test]
    public void DeadEnemy_And_ResetAllStatuses_StopFurtherTicksAndRestoreState()
    {
        EnemyController enemy = CreateTestEnemy(maxHp: 100f, isElite: false, isBoss: false, out StatusEffectController status);
        GolemSpriteAnimator golemAnim = enemy.GetComponent<GolemSpriteAnimator>();

        status.ApplyBurn(null, tickDamagePerStack: 5f);
        status.ApplyFreeze(null);
        status.ApplyCurse(null, detonationDamage: 40f);

        status.ResetAllStatuses();
        Assert.IsFalse(status.IsBurning);
        Assert.IsFalse(status.IsFrozen);
        Assert.IsFalse(status.IsCursed);
        Assert.AreEqual(1f, enemy.StatusSpeedMultiplier, 0.001f);
        Assert.IsFalse(golemAnim.IsAnimationPaused);

        // Giết enemy rồi gắn/tick -> không cho tick hoặc gây thêm sát thương trong deathDelay
        status.ApplyBurn(null, tickDamagePerStack: 5f);
        enemy.TakeDamage(new DamageInfo(150f, DamageType.Pure, 0f, Vector2.zero, null, false, true));
        Assert.IsTrue(enemy.IsDead);

        status.Tick(1.0f);
        Assert.IsFalse(status.IsBurning);
        Assert.IsFalse(status.ApplyFreeze(null));
        Assert.IsFalse(status.ApplyCurse(null, 30f));
    }

    private EnemyController CreateTestEnemy(float maxHp, bool isElite, bool isBoss, out StatusEffectController status)
    {
        GameObject go = new GameObject("Test_StatusEnemy");
        go.SetActive(false); // Tránh kích hoạt StartCoroutine(FlashRed) trong EditMode
        createdObjects.Add(go);

        go.AddComponent<SpriteRenderer>();
        go.AddComponent<CircleCollider2D>();
        go.AddComponent<Rigidbody2D>();
        go.AddComponent<GolemSpriteAnimator>();
        EnemyController enemy = go.AddComponent<EnemyController>();
        status = go.AddComponent<StatusEffectController>();

        EnemyDataSO data = ScriptableObject.CreateInstance<EnemyDataSO>();
        data.enemyName = isBoss ? "TestBoss" : "TestEnemy";
        data.maxHealth = maxHp;
        data.moveSpeed = 3.2f;
        data.isElite = isElite;
        data.isBoss = isBoss;
        data.deathDelay = 0f;
        data.scale = Vector3.one;
        createdObjects.Add(data);

        enemy.ApplyData(data);
        status.SetConfig(testConfig);

        return enemy;
    }
}
