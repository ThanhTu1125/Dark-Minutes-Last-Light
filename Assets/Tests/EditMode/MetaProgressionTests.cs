using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class MetaProgressionTests
{
    private string tempSavePath;
    private readonly List<Object> createdObjects = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        tempSavePath = Path.Combine(Path.GetTempPath(), $"dm_editmode_{Guid.NewGuid():N}.json");
        SaveManager.UseCustomPathForTesting(tempSavePath);
        GameSessionData.ResetToDefaults();
    }

    [TearDown]
    public void TearDown()
    {
        SaveManager.ResetToDefaultPath();
        GameSessionData.ResetToDefaults();

        TryDelete(tempSavePath);
        TryDelete(tempSavePath + ".tmp");

        for (int i = 0; i < createdObjects.Count; i++)
        {
            if (createdObjects[i] != null)
            {
                Object.DestroyImmediate(createdObjects[i]);
            }
        }
        createdObjects.Clear();
    }

    [Test]
    public void SaveManager_SaveAndReload_PersistsCurrencyUnlocksRunesAndDarkness()
    {
        RuneDataSO mightRune = CreateRune("rune_might", 5, 50, 35, StatType.Damage, StatModType.PercentAdd, 0.08f);

        SaveManager.AddSoulShards(400);
        Assert.IsTrue(SaveManager.TryUnlockCharacter(CharacterType.Female, 120));
        Assert.IsTrue(SaveManager.TryUnlockWeapon(WeaponType.Axe, 100));
        Assert.IsTrue(SaveManager.TryUpgradeRune(mightRune));

        SaveManager.Current.highestUnlockedDarkness = 3;
        SaveManager.SetSelectedCharacter(CharacterType.Female);
        SaveManager.SetSelectedWeapon(WeaponType.Axe);
        SaveManager.SetSelectedDarkness(2);

        // Ép đọc lại từ file JSON trên đĩa
        SaveManager.UseCustomPathForTesting(tempSavePath);
        PlayerSaveData reloaded = SaveManager.Load();

        Assert.AreEqual(230, reloaded.soulShards); // 100 + 400 - 120 - 100 - 50
        Assert.IsTrue(SaveManager.IsCharacterUnlocked(CharacterType.Female));
        Assert.IsTrue(SaveManager.IsWeaponUnlocked(WeaponType.Axe));
        Assert.AreEqual(1, SaveManager.GetRuneLevel("rune_might"));
        Assert.AreEqual(2, reloaded.selectedDarkness);
        Assert.AreEqual(3, reloaded.highestUnlockedDarkness);
        Assert.AreEqual((int)CharacterType.Female, reloaded.selectedCharacter);
        Assert.AreEqual((int)WeaponType.Axe, reloaded.selectedWeapon);
    }

    [Test]
    public void SaveManager_CorruptedJson_FallsBackToCleanDefaultWithoutThrowing()
    {
        File.WriteAllText(tempSavePath, "{ this_is_not_valid_json ::: [123");
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("SaveManager"));

        PlayerSaveData loaded = null;
        Assert.DoesNotThrow(() => loaded = SaveManager.Load());

        Assert.IsNotNull(loaded);
        Assert.AreEqual(100, loaded.soulShards);
        Assert.AreEqual(0, loaded.highestUnlockedDarkness);
        Assert.IsTrue(SaveManager.IsCharacterUnlocked(CharacterType.Male));
        Assert.IsTrue(SaveManager.IsWeaponUnlocked(WeaponType.Blade));
    }

    [Test]
    public void SaveManager_RuneUpgradeAndRefund_UpdatesShardsAndClampsAtMaxLevel()
    {
        RuneDataSO vitalityRune = CreateRune("rune_vitality", 2, 60, 40, StatType.MaxHP, StatModType.Flat, 1f);

        SaveManager.AddSoulShards(100); // Tổng 200 Shards
        Assert.IsTrue(SaveManager.TryUpgradeRune(vitalityRune));  // -60 => 140 (Lv 1)
        Assert.IsTrue(SaveManager.TryUpgradeRune(vitalityRune));  // -100 => 40 (Lv 2 Max)
        Assert.IsFalse(SaveManager.TryUpgradeRune(vitalityRune)); // Không vượt MaxLevel

        Assert.AreEqual(2, SaveManager.GetRuneLevel("rune_vitality"));
        Assert.AreEqual(40, SaveManager.Current.soulShards);

        int refunded = SaveManager.RefundAllRunes(new List<RuneDataSO> { vitalityRune });
        Assert.AreEqual(160, refunded);
        Assert.AreEqual(200, SaveManager.Current.soulShards);
        Assert.AreEqual(0, SaveManager.GetRuneLevel("rune_vitality"));
    }

    [Test]
    public void DarknessConfig_Level0IsNeutral_AndLevel15ScalesCorrectly()
    {
        DarknessConfigSO cfg = ScriptableObject.CreateInstance<DarknessConfigSO>();
        createdObjects.Add(cfg);

        DarknessModifiers d0 = cfg.GetModifiers(0);
        Assert.AreEqual(0, d0.Level);
        Assert.AreEqual(1f, d0.EnemyHpMultiplier, 0.0001f);
        Assert.AreEqual(1f, d0.EnemySpeedMultiplier, 0.0001f);
        Assert.AreEqual(1f, d0.SpawnIntervalMultiplier, 0.0001f);
        Assert.AreEqual(1f, d0.XpGainMultiplier, 0.0001f);
        Assert.AreEqual(1f, d0.ShardRewardMultiplier, 0.0001f);

        DarknessModifiers d15 = cfg.GetModifiers(99); // Kẹp trần về 15
        Assert.AreEqual(15, d15.Level);
        Assert.AreEqual(2.80f, d15.EnemyHpMultiplier, 0.001f);
        Assert.AreEqual(1.45f, d15.EnemySpeedMultiplier, 0.001f);
        Assert.AreEqual(0.55f, d15.SpawnIntervalMultiplier, 0.001f);
        Assert.AreEqual(1.75f, d15.XpGainMultiplier, 0.001f);
        Assert.AreEqual(3.25f, d15.ShardRewardMultiplier, 0.001f);
    }

    [Test]
    public void SaveManager_RecordRunResult_VictoryUnlocksNextDarkness_AndDefeatDoesNot()
    {
        int initialShards = SaveManager.Current.soulShards;

        RunRewardSummary defeatSummary = SaveManager.RecordRunResult(
            isVictory: false,
            survivalSeconds: 60f,
            kills: 10,
            levelReached: 3,
            darknessLevel: 0,
            shardRewardMultiplier: 1f,
            maxDarkness: 15
        );

        Assert.Greater(defeatSummary.ShardsEarned, 0);
        Assert.IsFalse(defeatSummary.UnlockedNewDarkness);
        Assert.AreEqual(0, SaveManager.Current.highestUnlockedDarkness);

        RunRewardSummary victorySummary = SaveManager.RecordRunResult(
            isVictory: true,
            survivalSeconds: 300f,
            kills: 50,
            levelReached: 8,
            darknessLevel: 0,
            shardRewardMultiplier: 1f,
            maxDarkness: 15
        );

        Assert.IsTrue(victorySummary.UnlockedNewDarkness);
        Assert.AreEqual(1, victorySummary.NewHighestDarkness);
        Assert.AreEqual(1, SaveManager.Current.highestUnlockedDarkness);
        Assert.AreEqual(
            initialShards + defeatSummary.ShardsEarned + victorySummary.ShardsEarned,
            SaveManager.Current.soulShards
        );
    }

    [Test]
    public void MetaProgression_RunesApplyToPlayerStatsWithoutStackingOnReapply()
    {
        GameObject playerGo = new GameObject("TestPlayer_Meta");
        createdObjects.Add(playerGo);
        PlayerStatsContainer stats = playerGo.AddComponent<PlayerStatsContainer>();
        stats.EnsureStatsCreated();

        RuneDataSO vitality = CreateRune("rune_vitality", 3, 50, 30, StatType.MaxHP, StatModType.Flat, 1f);
        object source = new object();

        // Lần 1
        stats.RemoveAllModifiersFromSource(source);
        vitality.ApplyToStats(stats, 2, source);
        Assert.AreEqual(5f, stats.GetValue(StatType.MaxHP), 0.001f);

        // Lần 2 (mô phỏng ResetAllSystems): gỡ trước khi áp lại -> không cộng dồn thành 7
        stats.RemoveAllModifiersFromSource(source);
        vitality.ApplyToStats(stats, 2, source);
        Assert.AreEqual(5f, stats.GetValue(StatType.MaxHP), 0.001f);
    }

    private RuneDataSO CreateRune(
        string id,
        int maxLevel,
        int baseCost,
        int costStep,
        StatType statType,
        StatModType modType,
        float value)
    {
        RuneDataSO rune = ScriptableObject.CreateInstance<RuneDataSO>();
        createdObjects.Add(rune);
        rune.runeId = id;
        rune.displayName = id;
        rune.maxLevel = maxLevel;
        rune.baseCost = baseCost;
        rune.costStep = costStep;
        rune.modifiersPerLevel = new List<StatModifierEntry>
        {
            new StatModifierEntry(statType, modType, value)
        };
        return rune;
    }

    private static void TryDelete(string path)
    {
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
