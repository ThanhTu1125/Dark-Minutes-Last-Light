using UnityEngine;

public readonly struct DarknessModifiers
{
    public readonly int Level;
    public readonly float EnemyHpMultiplier;
    public readonly float EnemySpeedMultiplier;
    public readonly float SpawnIntervalMultiplier;
    public readonly float XpGainMultiplier;
    public readonly float ShardRewardMultiplier;

    public static DarknessModifiers Neutral => new DarknessModifiers(0, 1f, 1f, 1f, 1f, 1f);

    public DarknessModifiers(
        int level,
        float enemyHpMultiplier,
        float enemySpeedMultiplier,
        float spawnIntervalMultiplier,
        float xpGainMultiplier,
        float shardRewardMultiplier)
    {
        Level = level;
        EnemyHpMultiplier = enemyHpMultiplier;
        EnemySpeedMultiplier = enemySpeedMultiplier;
        SpawnIntervalMultiplier = spawnIntervalMultiplier;
        XpGainMultiplier = xpGainMultiplier;
        ShardRewardMultiplier = shardRewardMultiplier;
    }

    public string BuildSummaryText()
    {
        return $"HP Quái x{EnemyHpMultiplier:0.00} | Tốc độ x{EnemySpeedMultiplier:0.00} | XP x{XpGainMultiplier:0.00} | Shards x{ShardRewardMultiplier:0.00}";
    }
}

[CreateAssetMenu(fileName = "DarknessConfig", menuName = "Dark Minutes/Meta/Darkness Config")]
public class DarknessConfigSO : ScriptableObject
{
    [Header("Giới hạn Cấp Darkness")]
    [Min(1)] public int maxDarknessLevel = 15;

    [Header("Hệ số Gia tăng mỗi cấp (Từ cấp 1 trở đi)")]
    [Min(0f)] public float enemyHpPerLevel = 0.12f;
    [Min(0f)] public float enemySpeedPerLevel = 0.03f;
    [Min(0f)] public float spawnIntervalReductionPerLevel = 0.03f;
    [Range(0.25f, 1f)] public float minSpawnIntervalMultiplier = 0.55f;
    [Min(0f)] public float xpGainPerLevel = 0.05f;
    [Min(0f)] public float shardRewardPerLevel = 0.15f;

    public DarknessModifiers GetModifiers(int darknessLevel)
    {
        int clampedLevel = Mathf.Clamp(darknessLevel, 0, Mathf.Max(0, maxDarknessLevel));
        if (clampedLevel == 0)
        {
            return DarknessModifiers.Neutral;
        }

        float hpMult = 1f + clampedLevel * Mathf.Max(0f, enemyHpPerLevel);
        float speedMult = 1f + clampedLevel * Mathf.Max(0f, enemySpeedPerLevel);
        float spawnMult = Mathf.Max(
            Mathf.Clamp(minSpawnIntervalMultiplier, 0.2f, 1f),
            1f - clampedLevel * Mathf.Max(0f, spawnIntervalReductionPerLevel)
        );
        float xpMult = 1f + clampedLevel * Mathf.Max(0f, xpGainPerLevel);
        float shardMult = 1f + clampedLevel * Mathf.Max(0f, shardRewardPerLevel);

        return new DarknessModifiers(clampedLevel, hpMult, speedMult, spawnMult, xpMult, shardMult);
    }
}
