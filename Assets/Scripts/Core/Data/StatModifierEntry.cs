using System;

[Serializable]
public struct StatModifierEntry
{
    public StatType statType;
    public StatModType modType;
    public float value;

    public StatModifierEntry(StatType statType, StatModType modType, float value)
    {
        this.statType = statType;
        this.modType = modType;
        this.value = value;
    }

    public StatModifier ToStatModifier(object source)
    {
        return new StatModifier(value, modType, source);
    }
}
