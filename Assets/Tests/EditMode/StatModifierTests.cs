using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class StatModifierTests
{
    private readonly List<GameObject> createdObjects = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;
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
    public void Formula_FlatPercentAddPercentMult_CalculatesInCorrectOrder()
    {
        CharacterStat stat = new CharacterStat(baseValue: 10f, minValue: 0f, maxValue: 9999f);
        object source = new object();

        stat.AddModifier(new StatModifier(5f, StatModType.Flat, source));
        stat.AddModifier(new StatModifier(5f, StatModType.Flat, source));
        stat.AddModifier(new StatModifier(0.20f, StatModType.PercentAdd, source));
        stat.AddModifier(new StatModifier(0.30f, StatModType.PercentAdd, source));
        stat.AddModifier(new StatModifier(0.50f, StatModType.PercentMult, source));
        stat.AddModifier(new StatModifier(-0.20f, StatModType.PercentMult, source));

        // (10 + 5 + 5) * (1 + 0.20 + 0.30) * (1 + 0.50) * (1 - 0.20) = 20 * 1.5 * 1.5 * 0.8 = 36
        Assert.AreEqual(36f, stat.Value, 0.001f);
    }

    [Test]
    public void Clamp_RespectsMinAndMaxBounds()
    {
        CharacterStat minClamped = new CharacterStat(baseValue: 10f, minValue: 2f, maxValue: 50f);
        minClamped.AddModifier(new StatModifier(-20f, StatModType.Flat));
        Assert.AreEqual(2f, minClamped.Value, 0.001f);

        CharacterStat percentNegativeClamped = new CharacterStat(baseValue: 10f, minValue: 1.5f, maxValue: 50f);
        percentNegativeClamped.AddModifier(new StatModifier(-2.0f, StatModType.PercentAdd));
        Assert.AreEqual(1.5f, percentNegativeClamped.Value, 0.001f);

        CharacterStat maxClamped = new CharacterStat(baseValue: 0.2f, minValue: 0f, maxValue: 1f);
        maxClamped.AddModifier(new StatModifier(5f, StatModType.Flat));
        Assert.AreEqual(1f, maxClamped.Value, 0.001f);
    }

    [Test]
    public void RemoveAllModifiersFromSource_RemovesOnlyTargetSource()
    {
        CharacterStat stat = new CharacterStat(baseValue: 10f, minValue: 0f, maxValue: 999f);
        object sourceA = new object();
        object sourceB = new object();

        stat.AddModifier(new StatModifier(4f, StatModType.Flat, sourceA));
        stat.AddModifier(new StatModifier(0.5f, StatModType.PercentAdd, sourceA));
        stat.AddModifier(new StatModifier(2f, StatModType.Flat, sourceB));

        Assert.AreEqual(24f, stat.Value, 0.001f);

        int removed = stat.RemoveAllModifiersFromSource(sourceA);
        Assert.AreEqual(2, removed);
        Assert.AreEqual(1, stat.Modifiers.Count);
        Assert.AreEqual(12f, stat.Value, 0.001f);
    }

    [Test]
    public void PlayerStatsContainer_RemoveAllModifiersFromSource_And_Clear()
    {
        GameObject go = new GameObject("Test_PlayerStatsContainer");
        createdObjects.Add(go);

        PlayerStatsContainer container = go.AddComponent<PlayerStatsContainer>();
        container.EnsureStatsCreated();

        object sourceA = new object();
        object sourceB = new object();

        float baseDamage = container.GetValue(StatType.Damage);
        float baseCrit = container.GetValue(StatType.CritChance);
        float baseFireRate = container.GetValue(StatType.FireRate);

        StatType? lastChangedStat = null;
        container.OnStatChanged += (type, _) => lastChangedStat = type;

        container.AddModifier(StatType.Damage, new StatModifier(5f, StatModType.Flat, sourceA));
        container.AddModifier(StatType.CritChance, new StatModifier(0.25f, StatModType.Flat, sourceA));
        container.AddModifier(StatType.FireRate, new StatModifier(0.50f, StatModType.PercentAdd, sourceB));

        Assert.AreEqual(StatType.FireRate, lastChangedStat);
        Assert.AreEqual(baseDamage + 5f, container.GetValue(StatType.Damage), 0.001f);
        Assert.AreEqual(Mathf.Min(1f, baseCrit + 0.25f), container.GetValue(StatType.CritChance), 0.001f);
        Assert.AreEqual(baseFireRate * 1.5f, container.GetValue(StatType.FireRate), 0.001f);

        int removedFromA = container.RemoveAllModifiersFromSource(sourceA);
        Assert.AreEqual(2, removedFromA);
        Assert.AreEqual(baseDamage, container.GetValue(StatType.Damage), 0.001f);
        Assert.AreEqual(baseCrit, container.GetValue(StatType.CritChance), 0.001f);
        Assert.AreEqual(baseFireRate * 1.5f, container.GetValue(StatType.FireRate), 0.001f);

        container.ClearAllModifiers();
        Assert.AreEqual(baseFireRate, container.GetValue(StatType.FireRate), 0.001f);
    }
}
