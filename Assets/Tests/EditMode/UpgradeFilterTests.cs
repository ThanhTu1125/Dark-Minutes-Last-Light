using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class UpgradeFilterTests
{
    private GameObject testRoot;
    private PlayerStatsContainer statsContainer;
    private UpgradeSystem upgradeSystem;
    private readonly List<Object> createdAssets = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;

        testRoot = new GameObject("Test_UpgradeFilterRoot");
        statsContainer = testRoot.AddComponent<PlayerStatsContainer>();
        statsContainer.EnsureStatsCreated();

        upgradeSystem = testRoot.AddComponent<UpgradeSystem>();

        // EditMode AddComponent không tự chạy Awake(), gán trực tiếp statsContainer để cô lập hoàn toàn khỏi Scene đang mở
        FieldInfo statsField = typeof(UpgradeSystem).GetField("statsContainer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (statsField != null)
        {
            statsField.SetValue(upgradeSystem, statsContainer);
        }

        SerializedObject so = new SerializedObject(upgradeSystem);
        so.FindProperty("enableLogs").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [TearDown]
    public void TearDown()
    {
        if (upgradeSystem != null)
        {
            upgradeSystem.ResetSystem();
        }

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
    public void MaxRank_ExcludesUpgradeAfterReachingMaxRank()
    {
        UpgradeData cardA = CreateUpgrade("card_a", "Card A", maxRank: 2, isSynergy: false, UpgradeTag.Fire);
        UpgradeData cardB = CreateUpgrade("card_b", "Card B", maxRank: 3, isSynergy: false, UpgradeTag.Frost);

        ConfigureUpgradeSystem(
            new List<UpgradeData> { cardA, cardB },
            new List<SynergyRuleSO>(),
            choicesPerLevelUp: 3,
            prioritizeSynergy: true
        );

        Assert.IsTrue(upgradeSystem.ApplyUpgrade(cardA));
        Assert.IsTrue(upgradeSystem.ApplyUpgrade(cardA));
        Assert.AreEqual(2, upgradeSystem.GetUpgradeRank("card_a"));

        upgradeSystem.TriggerManualUpgradeSelection();

        Assert.IsTrue(upgradeSystem.IsChoosingUpgrade);
        Assert.AreEqual(1, upgradeSystem.CurrentChoices.Count);
        Assert.AreSame(cardB, upgradeSystem.CurrentChoices[0]);

        Assert.IsTrue(upgradeSystem.SelectUpgrade(0));
        Assert.IsFalse(upgradeSystem.IsChoosingUpgrade);
        Assert.AreEqual(1f, Time.timeScale, 0.001f);
    }

    [Test]
    public void Prerequisites_UnlocksCardOnlyAfterRequiredUpgradeOwned()
    {
        UpgradeData baseCard = CreateUpgrade("fire_base", "Fire Base", maxRank: 1, isSynergy: false, UpgradeTag.Fire);
        UpgradeData advancedCard = CreateUpgrade(
            "fire_adv",
            "Fire Advanced",
            maxRank: 2,
            isSynergy: false,
            UpgradeTag.Fire,
            requiredIds: new[] { "fire_base" }
        );

        ConfigureUpgradeSystem(
            new List<UpgradeData> { baseCard, advancedCard },
            new List<SynergyRuleSO>(),
            choicesPerLevelUp: 3,
            prioritizeSynergy: true
        );

        upgradeSystem.TriggerManualUpgradeSelection();
        Assert.AreEqual(1, upgradeSystem.CurrentChoices.Count);
        Assert.AreSame(baseCard, upgradeSystem.CurrentChoices[0]);

        Assert.IsTrue(upgradeSystem.SelectUpgrade(0));
        Assert.IsTrue(upgradeSystem.HasUpgrade("fire_base"));

        upgradeSystem.TriggerManualUpgradeSelection();
        Assert.AreEqual(1, upgradeSystem.CurrentChoices.Count);
        Assert.AreSame(advancedCard, upgradeSystem.CurrentChoices[0]);
    }

    [Test]
    public void SynergyRule_UnlocksAndPrioritizesSynergyWhenTagRanksMet()
    {
        UpgradeData fireCard = CreateUpgrade("fire_core", "Fire Core", maxRank: 3, isSynergy: false, UpgradeTag.Fire);
        UpgradeData lightningCard = CreateUpgrade("light_core", "Lightning Core", maxRank: 3, isSynergy: false, UpgradeTag.Lightning);
        UpgradeData synergyCard = CreateUpgrade("syn_plasma", "Plasma Overload", maxRank: 1, isSynergy: true, UpgradeTag.Synergy);

        SynergyRuleSO rule = CreateSynergyRule(
            "rule_plasma",
            "Plasma Overload",
            synergyCard,
            new UpgradeTagRequirement(UpgradeTag.Fire, 2),
            new UpgradeTagRequirement(UpgradeTag.Lightning, 2)
        );

        ConfigureUpgradeSystem(
            new List<UpgradeData> { fireCard, lightningCard, synergyCard },
            new List<SynergyRuleSO> { rule },
            choicesPerLevelUp: 2,
            prioritizeSynergy: true
        );

        int synergyUnlockedEvents = 0;
        upgradeSystem.OnSynergyUnlocked += _ => synergyUnlockedEvents++;

        // Chưa đủ 2 Fire + 2 Lightning -> không thể thấy Synergy trong Roll Pool
        upgradeSystem.TriggerManualUpgradeSelection();
        Assert.IsFalse(ContainsUpgrade(upgradeSystem.CurrentChoices, synergyCard));
        Assert.AreEqual(0, synergyUnlockedEvents);
        Assert.IsTrue(upgradeSystem.SelectUpgrade(0));

        // Đạt 2 Fire + 2 Lightning
        upgradeSystem.ResetSystem();
        synergyUnlockedEvents = 0;
        Assert.IsTrue(upgradeSystem.ApplyUpgrade(fireCard));
        Assert.IsTrue(upgradeSystem.ApplyUpgrade(fireCard));
        Assert.IsTrue(upgradeSystem.ApplyUpgrade(lightningCard));
        Assert.AreEqual(0, synergyUnlockedEvents);

        Assert.IsTrue(upgradeSystem.ApplyUpgrade(lightningCard));
        Assert.AreEqual(1, synergyUnlockedEvents);

        // Lượt roll kế tiếp ưu tiên đưa thẻ Synergy lên đầu
        upgradeSystem.TriggerManualUpgradeSelection();
        Assert.IsTrue(ContainsUpgrade(upgradeSystem.CurrentChoices, synergyCard));
        Assert.AreSame(synergyCard, upgradeSystem.CurrentChoices[0]);

        // Chọn xong thẻ Synergy (maxRank = 1) -> lượt roll sau không còn lặp lại thẻ Synergy
        Assert.IsTrue(upgradeSystem.SelectUpgrade(0));
        Assert.AreEqual(1, upgradeSystem.GetUpgradeRank("syn_plasma"));

        upgradeSystem.TriggerManualUpgradeSelection();
        Assert.IsFalse(ContainsUpgrade(upgradeSystem.CurrentChoices, synergyCard));
    }

    [Test]
    public void EmptyPool_ClosesUpgradeFlowWithoutSoftlock()
    {
        UpgradeData onlyCard = CreateUpgrade("only_card", "Only Card", maxRank: 1, isSynergy: false, UpgradeTag.Survival);

        ConfigureUpgradeSystem(
            new List<UpgradeData> { onlyCard },
            new List<SynergyRuleSO>(),
            choicesPerLevelUp: 3,
            prioritizeSynergy: true
        );

        Assert.IsTrue(upgradeSystem.ApplyUpgrade(onlyCard));
        Assert.AreEqual(1, upgradeSystem.GetUpgradeRank("only_card"));

        bool flowClosed = false;
        upgradeSystem.OnUpgradeFlowClosed += () => flowClosed = true;

        upgradeSystem.TriggerManualUpgradeSelection();

        Assert.IsFalse(upgradeSystem.IsChoosingUpgrade);
        Assert.AreEqual(0, upgradeSystem.CurrentChoices.Count);
        Assert.IsTrue(flowClosed);
        Assert.AreEqual(1f, Time.timeScale, 0.001f);
    }

    private void ConfigureUpgradeSystem(
        List<UpgradeData> upgrades,
        List<SynergyRuleSO> rules,
        int choicesPerLevelUp,
        bool prioritizeSynergy)
    {
        SerializedObject so = new SerializedObject(upgradeSystem);

        SerializedProperty upgradesProp = so.FindProperty("availableUpgrades");
        upgradesProp.arraySize = upgrades.Count;
        for (int i = 0; i < upgrades.Count; i++)
        {
            upgradesProp.GetArrayElementAtIndex(i).objectReferenceValue = upgrades[i];
        }

        SerializedProperty rulesProp = so.FindProperty("synergyRules");
        rulesProp.arraySize = rules.Count;
        for (int i = 0; i < rules.Count; i++)
        {
            rulesProp.GetArrayElementAtIndex(i).objectReferenceValue = rules[i];
        }

        so.FindProperty("choicesPerLevelUp").intValue = choicesPerLevelUp;
        so.FindProperty("prioritizeEligibleSynergy").boolValue = prioritizeSynergy;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private UpgradeData CreateUpgrade(
        string id,
        string displayName,
        int maxRank,
        bool isSynergy,
        UpgradeTag tag,
        string[] requiredIds = null)
    {
        UpgradeData data = ScriptableObject.CreateInstance<UpgradeData>();
        data.name = id;
        data.upgradeId = id;
        data.upgradeName = displayName;
        data.maxRank = maxRank;
        data.isSynergy = isSynergy;
        data.tags = new List<UpgradeTag> { tag };
        data.requiredUpgradeIds = requiredIds != null ? new List<string>(requiredIds) : new List<string>();
        data.statModifiers = new List<StatModifierEntry>
        {
            new StatModifierEntry(StatType.Damage, StatModType.Flat, 1f)
        };

        createdAssets.Add(data);
        return data;
    }

    private SynergyRuleSO CreateSynergyRule(
        string id,
        string displayName,
        UpgradeData unlockedUpgrade,
        params UpgradeTagRequirement[] tagRequirements)
    {
        SynergyRuleSO rule = ScriptableObject.CreateInstance<SynergyRuleSO>();
        rule.name = id;
        rule.synergyId = id;
        rule.displayName = displayName;
        rule.unlockedSynergyUpgrade = unlockedUpgrade;
        rule.requiredTagRanks = new List<UpgradeTagRequirement>(tagRequirements);
        rule.requiredUpgradeIds = new List<string>();

        createdAssets.Add(rule);
        return rule;
    }

    private static bool ContainsUpgrade(IReadOnlyList<UpgradeData> list, UpgradeData target)
    {
        if (list == null) return false;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == target) return true;
        }
        return false;
    }
}
