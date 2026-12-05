using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WaveData_Alpha", menuName = "DarkMinutes/Wave Data")]
public class WaveDataSO : ScriptableObject
{
    [Serializable]
    public class WeightedEnemyEntry
    {
        public GameObject prefab;
        [Min(0.01f)] public float weight = 1f;
        [Min(0.1f)] public float hpMultiplier = 1f;
        [Min(0.1f)] public float speedMultiplier = 1f;
    }

    [Serializable]
    public class WaveStage
    {
        public string stageName = "Wave";
        [Min(0f)] public float startTimeSeconds = 0f;
        [Min(0.1f)] public float spawnInterval = 2.0f;
        [Min(1)] public int batchSize = 1;
        [Tooltip("Để 0 nếu giữ nguyên maxEnemiesAlive mặc định trên EnemySpawner.")]
        [Min(0)] public int maxAliveOverride = 0;
        public List<WeightedEnemyEntry> enemyPool = new List<WeightedEnemyEntry>();
    }

    [Serializable]
    public class EliteSpawnEvent
    {
        public string eventName = "Elite Golem";
        [Min(0f)] public float triggerTimeSeconds = 90f;
        public GameObject elitePrefab;
        [Min(1)] public int count = 1;
        [Min(0.1f)] public float hpMultiplier = 1f;
        [Min(0.1f)] public float speedMultiplier = 1f;
        public string warningMessage = "⚠ ELITE STONE GOLEM ĐANG TIẾN ĐẾN! ⚠";
    }

    [Serializable]
    public class BossEncounterConfig
    {
        public GameObject bossPrefab;
        public string bossDisplayName = "SOLAR GOLEM — ECLIPSE WARDEN";
        [Min(3f)] public float arenaRadius = 9.5f;
        [Min(2f)] public float minSpawnDistanceFromPlayer = 6.0f;
        [Min(2.5f)] public float maxSpawnDistanceFromPlayer = 7.5f;
        [Min(0.1f)] public float bossHpMultiplier = 1f;
        [Min(0.1f)] public float bossSpeedMultiplier = 1f;

        [Header("Lính hỗ trợ trong BossPhase")]
        public bool allowMinionSpawnsDuringBoss = true;
        [Min(0.5f)] public float bossPhaseMinionInterval = 4.5f;
        [Min(0)] public int bossPhaseMaxMinions = 10;
        [Min(0f)] public float clearOutsideBuffer = 4.0f;
    }

    [Header("Các Giai đoạn Wave theo Thời gian")]
    public List<WaveStage> stages = new List<WaveStage>();

    [Header("Sự kiện Sinh Elite giữa Trận")]
    public List<EliteSpawnEvent> eliteEvents = new List<EliteSpawnEvent>();

    [Header("Cấu hình Boss Cuối (BossPhase)")]
    public BossEncounterConfig bossEncounter = new BossEncounterConfig();

    /// <summary>
    /// Tìm WaveStage đang hoạt động ứng với elapsedTime (Zero-GC).
    /// </summary>
    public WaveStage GetActiveStage(float elapsedTime)
    {
        if (stages == null || stages.Count == 0)
        {
            return null;
        }

        WaveStage bestStage = null;
        float bestStart = float.MinValue;

        for (int i = 0; i < stages.Count; i++)
        {
            WaveStage stage = stages[i];
            if (stage == null) continue;

            if (stage.startTimeSeconds <= elapsedTime && stage.startTimeSeconds >= bestStart)
            {
                bestStart = stage.startTimeSeconds;
                bestStage = stage;
            }
        }

        if (bestStage == null)
        {
            bestStage = stages[0];
        }

        return bestStage;
    }
}
