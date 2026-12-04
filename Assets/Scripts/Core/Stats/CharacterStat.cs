using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý 1 chỉ số động theo công thức chuẩn:
/// FinalValue = (BaseValue + Sum(Flat)) * (1 + Sum(PercentAdd)) * Product(1 + PercentMult)
/// Chỉ tính lại khi có thay đổi (dirty flag) để đạt hiệu năng cao trong vòng lặp chiến đấu.
/// </summary>
[Serializable]
public class CharacterStat
{
    [SerializeField] private float baseValue;
    [SerializeField] private float minValue = 0f;
    [SerializeField] private float maxValue = float.PositiveInfinity;

    private readonly List<StatModifier> modifiers = new List<StatModifier>();
    private bool isDirty = true;
    private float cachedValue;
    private float lastBaseValue = float.NaN;

    public event Action<float> OnValueChanged;

    public float BaseValue
    {
        get => baseValue;
        set
        {
            if (Mathf.Approximately(baseValue, value)) return;
            baseValue = value;
            MarkDirtyAndNotify();
        }
    }

    public float MinValue => minValue;
    public float MaxValue => maxValue;

    public float Value
    {
        get
        {
            if (isDirty || !Mathf.Approximately(baseValue, lastBaseValue))
            {
                lastBaseValue = baseValue;
                cachedValue = CalculateFinalValue();
                isDirty = false;
            }
            return cachedValue;
        }
    }

    public IReadOnlyList<StatModifier> Modifiers => modifiers;

    public CharacterStat(float baseValue = 0f, float minValue = 0f, float maxValue = float.PositiveInfinity)
    {
        this.baseValue = baseValue;
        this.minValue = minValue;
        this.maxValue = maxValue;
        isDirty = true;
    }

    public void SetBounds(float min, float max)
    {
        minValue = min;
        maxValue = max;
        MarkDirtyAndNotify();
    }

    public void AddModifier(StatModifier mod)
    {
        if (mod == null) return;
        modifiers.Add(mod);
        MarkDirtyAndNotify();
    }

    public bool RemoveModifier(StatModifier mod)
    {
        if (mod == null) return false;
        if (modifiers.Remove(mod))
        {
            MarkDirtyAndNotify();
            return true;
        }
        return false;
    }

    public int RemoveAllModifiersFromSource(object source)
    {
        if (source == null) return 0;

        int removedCount = 0;
        for (int i = modifiers.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(modifiers[i].Source, source) || Equals(modifiers[i].Source, source))
            {
                modifiers.RemoveAt(i);
                removedCount++;
            }
        }

        if (removedCount > 0)
        {
            MarkDirtyAndNotify();
        }

        return removedCount;
    }

    public void ClearModifiers()
    {
        if (modifiers.Count == 0) return;
        modifiers.Clear();
        MarkDirtyAndNotify();
    }

    private void MarkDirtyAndNotify()
    {
        isDirty = true;
        float updated = Value;
        OnValueChanged?.Invoke(updated);
    }

    private float CalculateFinalValue()
    {
        float flatSum = 0f;
        float percentAddSum = 0f;
        float percentMultProduct = 1f;

        for (int i = 0; i < modifiers.Count; i++)
        {
            StatModifier mod = modifiers[i];
            switch (mod.Type)
            {
                case StatModType.Flat:
                    flatSum += mod.Value;
                    break;
                case StatModType.PercentAdd:
                    percentAddSum += mod.Value;
                    break;
                case StatModType.PercentMult:
                    percentMultProduct *= Mathf.Max(0f, 1f + mod.Value);
                    break;
            }
        }

        float finalValue = (baseValue + flatSum) * Mathf.Max(0f, 1f + percentAddSum) * percentMultProduct;
        finalValue = Mathf.Clamp(finalValue, minValue, maxValue);
        return (float)Math.Round(finalValue, 4);
    }
}
