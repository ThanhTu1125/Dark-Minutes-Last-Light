using System.Collections.Generic;
using System.Text;
using UnityEngine;

[CreateAssetMenu(fileName = "Rune_New", menuName = "Dark Minutes/Meta/Rune Data")]
public class RuneDataSO : ScriptableObject
{
    [Header("Định danh & Hiển thị")]
    public string runeId = "rune_new";
    public string displayName = "Ngọc Cổ Đại";
    [TextArea(2, 4)]
    public string description = "Tăng chỉ số nền khi bắt đầu trận đấu.";
    public Sprite icon;
    public Color accentColor = new Color(0.85f, 0.72f, 1f, 1f);

    [Header("Cấp độ & Chi phí Soul Shards")]
    [Min(1)] public int maxLevel = 3;
    [Min(1)] public int baseCost = 50;
    [Min(0)] public int costStep = 35;

    [Header("Chỉ số cộng thêm mỗi cấp (StatModifier)")]
    public List<StatModifierEntry> modifiersPerLevel = new List<StatModifierEntry>();

    public int GetCostForNextLevel(int currentLevel)
    {
        int clampedLevel = Mathf.Max(0, currentLevel);
        if (clampedLevel >= Mathf.Max(1, maxLevel))
        {
            return -1;
        }

        return Mathf.Max(1, baseCost) + clampedLevel * Mathf.Max(0, costStep);
    }

    public int GetTotalInvestedCost(int currentLevel)
    {
        int capped = Mathf.Clamp(currentLevel, 0, Mathf.Max(1, maxLevel));
        int total = 0;
        for (int i = 0; i < capped; i++)
        {
            total += Mathf.Max(1, baseCost) + i * Mathf.Max(0, costStep);
        }
        return total;
    }

    public void ApplyToStats(PlayerStatsContainer stats, int level, object source)
    {
        if (stats == null || level <= 0 || modifiersPerLevel == null || modifiersPerLevel.Count == 0)
        {
            return;
        }

        int effectiveLevel = Mathf.Clamp(level, 1, Mathf.Max(1, maxLevel));
        for (int i = 0; i < modifiersPerLevel.Count; i++)
        {
            StatModifierEntry entry = modifiersPerLevel[i];
            float scaledValue = entry.value * effectiveLevel;
            if (Mathf.Approximately(scaledValue, 0f))
            {
                continue;
            }

            stats.AddModifier(entry.statType, new StatModifier(scaledValue, entry.modType, source));
        }
    }

    public string BuildBonusSummary(int level)
    {
        if (modifiersPerLevel == null || modifiersPerLevel.Count == 0)
        {
            return description;
        }

        int displayLevel = level > 0 ? Mathf.Clamp(level, 1, Mathf.Max(1, maxLevel)) : 1;
        string prefix = level > 0 ? "Hiện tại: " : "Cấp 1: ";
        StringBuilder sb = new StringBuilder(64);
        sb.Append(prefix);

        for (int i = 0; i < modifiersPerLevel.Count; i++)
        {
            if (i > 0) sb.Append(" | ");
            StatModifierEntry entry = modifiersPerLevel[i];
            float val = entry.value * displayLevel;
            string statName = GetVietnameseStatName(entry.statType);

            if (entry.modType == StatModType.Flat)
            {
                sb.Append('+').Append(val.ToString("0.##")).Append(' ').Append(statName);
            }
            else
            {
                sb.Append('+').Append((val * 100f).ToString("0.#")).Append("% ").Append(statName);
            }
        }

        return sb.ToString();
    }

    private static string GetVietnameseStatName(StatType type)
    {
        return type switch
        {
            StatType.MaxHP => "Tim tối đa",
            StatType.MoveSpeed => "Tốc chạy",
            StatType.Damage => "Sát thương",
            StatType.FireRate => "Tốc bắn",
            StatType.ReloadSpeed => "Tốc nạp đạn",
            StatType.CritChance => "Tỷ lệ chí mạng",
            StatType.CritDamage => "Sát thương chí mạng",
            StatType.PickupRadius => "Tầm hút ngọc",
            StatType.ProjectileCount => "Số đạn",
            StatType.ProjectileSpeed => "Tốc bay đạn",
            StatType.Pierce => "Xuyên thấu",
            StatType.Bounce => "Nảy đạn",
            StatType.MaxAmmo => "Băng đạn",
            StatType.SummonPower => "Sức mạnh triệu hồi",
            _ => type.ToString()
        };
    }
}
