using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class EnemySpawner : MonoBehaviour
{
    public enum DifficultyScalingMode
    {
        MvpTiered,      // 0-60s: 3s | 60-120s: 2s | 120-180s: 1.5s | >180s: 1s
        ContinuousLerp  // Lerp liên tục theo mốc 20 phút + Final Wave 19:30
    }

    [Header("Tham chiếu Hệ thống (Tự tìm nếu để trống)")]
    [SerializeField] private Transform player;
    [SerializeField] private ObjectPoolManager poolManager;

    [Header("Wave Data (Alpha A3)")]
    [SerializeField] private WaveDataSO waveData;
    [SerializeField] private bool useCameraOffscreenRing = true;
    [SerializeField, Min(0.2f)] private float offscreenPaddingMin = 1.2f;
    [SerializeField, Min(0.5f)] private float offscreenRingThickness = 2.8f;

    [Header("Cấu hình Prefab Quái Vật (Fallback MVP)")]
    [SerializeField] private GameObject shadowBeastPrefab;
    [SerializeField] private GameObject forestGhoulPrefab;
    [SerializeField] private GameObject darkWraithPrefab;

    [Header("Cài đặt Spawn Quái & Độ khó")]
    [SerializeField] private DifficultyScalingMode difficultyMode = DifficultyScalingMode.MvpTiered;
    [SerializeField, Min(0.1f)] private float tier1Interval = 3f;    // 0 - 60s
    [SerializeField, Min(0.1f)] private float tier2Interval = 2f;    // 60 - 120s
    [SerializeField, Min(0.1f)] private float tier3Interval = 1.5f;  // 120 - 180s
    [SerializeField, Min(0.1f)] private float tier4Interval = 1f;    // > 180s

    [Header("Thông số Continuous Lerp (20 phút)")]
    [SerializeField, Min(0.1f)] private float initialSpawnInterval = 1.4f;
    [SerializeField, Min(0.1f)] private float minSpawnInterval = 0.35f;

    [Header("Giới hạn & Khoảng cách Spawn")]
    [SerializeField, Min(1)] private int maxEnemiesAlive = 70;
    [SerializeField, Min(1f)] private float spawnDistanceMin = 10f;
    [SerializeField, Min(1f)] private float spawnDistanceMax = 14f;
    [SerializeField, Min(0.5f)] private float minSafeDistanceFromPlayer = 4.5f;

    [Header("Giới hạn Khu Đất (Arena Bounds)")]
    [SerializeField] private bool useArenaBounds = true;
    [SerializeField] private Vector2 arenaMin = new Vector2(-13.8f, -10.8f);
    [SerializeField] private Vector2 arenaMax = new Vector2(13.8f, 10.8f);

    [Header("Debug")]
    [SerializeField] private bool enableDebugHotkeys = true;
    [SerializeField] private bool enableLogs = false;

    private float spawnTimer = 0f;
    private float bossMinionTimer = 0f;
    private float survivalTime = 0f;
    private float currentSpawnInterval = 3f;
    private Camera cachedMainCamera;
    private readonly List<GameObject> activeEnemies = new List<GameObject>();
    private readonly HashSet<int> triggeredEliteIndices = new HashSet<int>();

    public WaveDataSO WaveData => waveData;

    public int ActiveEnemyCount
    {
        get
        {
            CleanupInactiveEnemies();
            return activeEnemies.Count;
        }
    }

    public float CurrentSpawnInterval => currentSpawnInterval;
    public float SurvivalTime => survivalTime;

    public void SetUseArenaBounds(bool enabled)
    {
        useArenaBounds = enabled;
    }

    public void SetPrefabs(GameObject shadowBeast, GameObject forestGhoul, GameObject darkWraith)
    {
        shadowBeastPrefab = shadowBeast;
        forestGhoulPrefab = forestGhoul;
        darkWraithPrefab = darkWraith;
    }

    public void SetWaveData(WaveDataSO data)
    {
        waveData = data;
    }

    private void Awake()
    {
        ResolveReferences();
        currentSpawnInterval = CalculateCurrentInterval(0f);
    }

    private void Start()
    {
        ResolveReferences();
    }

    private void Update()
    {
        // Chỉ hoạt động khi game đang ở trạng thái Playing hoặc BossPhase
        if (!CanSpawnNow())
        {
            return;
        }

        if (player == null)
        {
            ResolveReferences();
            if (player == null) return;
        }

        bool isBossPhase = GameManager.Instance != null && GameManager.Instance.IsBossPhase;

        // Dọn cả quái bị Destroy lẫn quái đã SetActive(false) trả về ObjectPoolManager
        CleanupInactiveEnemies();

        if (isBossPhase)
        {
            UpdateBossPhaseMinionSpawning();
        }
        else
        {
            // Ưu tiên lấy thời gian từ GameTimer (nguồn thời gian duy nhất)
            if (GameTimer.Instance != null)
            {
                survivalTime = GameTimer.Instance.ElapsedTime;
            }
            else if (GameSessionData.SurvivalTime > survivalTime)
            {
                survivalTime = GameSessionData.SurvivalTime;
            }
            else
            {
                survivalTime += Time.deltaTime;
                GameSessionData.SurvivalTime = survivalTime;
            }

            CheckEliteSpawnEvents();
            UpdateNormalWaveSpawning();
        }

        // Phím nóng B: Sinh ngay 5 quái xung quanh để test chiến đấu tức thì
        if (enableDebugHotkeys && Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
        {
            Debug.Log("<color=red>[SPAWNER DEBUG]</color> Sinh nhanh 5 quái vật xung quanh từ Pool (Phím B)");
            for (int i = 0; i < 5; i++)
            {
                if (activeEnemies.Count >= maxEnemiesAlive) break;
                SpawnEnemy(true);
            }
        }
    }

    private void UpdateNormalWaveSpawning()
    {
        WaveDataSO.WaveStage activeStage = waveData != null ? waveData.GetActiveStage(survivalTime) : null;
        int effectiveMaxAlive = (activeStage != null && activeStage.maxAliveOverride > 0)
            ? activeStage.maxAliveOverride
            : maxEnemiesAlive;

        currentSpawnInterval = activeStage != null
            ? Mathf.Max(0.1f, activeStage.spawnInterval)
            : CalculateCurrentInterval(survivalTime);
        currentSpawnInterval = Mathf.Max(0.1f, currentSpawnInterval * MetaProgressionApplier.ActiveDarkness.SpawnIntervalMultiplier);

        spawnTimer += Time.deltaTime;
        if (spawnTimer >= currentSpawnInterval)
        {
            spawnTimer = 0f;
            int batch = activeStage != null ? Mathf.Max(1, activeStage.batchSize) : 1;
            for (int i = 0; i < batch; i++)
            {
                if (activeEnemies.Count >= effectiveMaxAlive)
                {
                    break;
                }

                if (activeStage != null)
                {
                    SpawnFromWaveStage(activeStage, isCloseForTesting: false);
                }
                else
                {
                    SpawnEnemy(false);
                }
            }
        }
    }

    private void UpdateBossPhaseMinionSpawning()
    {
        if (waveData == null || waveData.bossEncounter == null || !waveData.bossEncounter.allowMinionSpawnsDuringBoss)
        {
            return;
        }

        WaveDataSO.BossEncounterConfig bossCfg = waveData.bossEncounter;
        if (bossCfg.bossPhaseMaxMinions <= 0)
        {
            return;
        }

        bossMinionTimer += Time.deltaTime;
        if (bossMinionTimer < Mathf.Max(0.5f, bossCfg.bossPhaseMinionInterval))
        {
            return;
        }

        bossMinionTimer = 0f;
        if (activeEnemies.Count >= bossCfg.bossPhaseMaxMinions)
        {
            return;
        }

        WaveDataSO.WaveStage activeStage = waveData.GetActiveStage(survivalTime);
        GameObject prefabToSpawn = null;
        float hpMult = 1f;
        float speedMult = 1f;

        if (activeStage != null)
        {
            WaveDataSO.WeightedEnemyEntry picked = PickWeightedEntry(activeStage.enemyPool);
            if (picked != null)
            {
                prefabToSpawn = picked.prefab;
                hpMult = picked.hpMultiplier;
                speedMult = picked.speedMultiplier;
            }
        }

        if (prefabToSpawn == null)
        {
            prefabToSpawn = SelectEnemyPrefab();
        }

        if (prefabToSpawn == null)
        {
            return;
        }

        Vector3 spawnPos;
        if (BossArenaController.Instance != null && BossArenaController.Instance.IsActive)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float ringR = Mathf.Max(2f, BossArenaController.Instance.Radius - 0.9f);
            Vector2 center = BossArenaController.Instance.Center;
            spawnPos = new Vector3(center.x + Mathf.Cos(angle) * ringR, center.y + Mathf.Sin(angle) * ringR, 0f);
        }
        else
        {
            spawnPos = CalculateSafeSpawnPosition(false);
        }

        SpawnPrefabAt(prefabToSpawn, spawnPos, hpMult, speedMult);
    }

    private void CheckEliteSpawnEvents()
    {
        if (waveData == null || waveData.eliteEvents == null || waveData.eliteEvents.Count == 0)
        {
            return;
        }

        for (int i = 0; i < waveData.eliteEvents.Count; i++)
        {
            if (triggeredEliteIndices.Contains(i))
            {
                continue;
            }

            WaveDataSO.EliteSpawnEvent ev = waveData.eliteEvents[i];
            if (ev == null || ev.elitePrefab == null)
            {
                continue;
            }

            if (survivalTime >= ev.triggerTimeSeconds)
            {
                triggeredEliteIndices.Add(i);
                int count = Mathf.Max(1, ev.count);
                for (int c = 0; c < count; c++)
                {
                    Vector3 spawnPos = CalculateSafeSpawnPosition(false);
                    SpawnPrefabAt(ev.elitePrefab, spawnPos, ev.hpMultiplier, ev.speedMultiplier);
                }

                if (!string.IsNullOrWhiteSpace(ev.warningMessage))
                {
                    HUDController hud = FindFirstObjectByType<HUDController>();
                    if (hud != null)
                    {
                        hud.ShowAnnouncement(ev.warningMessage, new Color(0.35f, 0.85f, 1f, 1f), 3.5f);
                    }
                }
            }
        }
    }

    public bool SpawnEliteNow(bool closeForTest = false)
    {
        ResolveReferences();
        if (player == null)
        {
            return false;
        }

        GameObject elitePrefab = null;
        float hpMult = 1f;
        float speedMult = 1f;
        string warningMsg = "⚠ ELITE STONE GOLEM ĐANG TIẾN ĐẾN! ⚠";

        if (waveData != null && waveData.eliteEvents != null && waveData.eliteEvents.Count > 0)
        {
            for (int i = 0; i < waveData.eliteEvents.Count; i++)
            {
                WaveDataSO.EliteSpawnEvent ev = waveData.eliteEvents[i];
                if (ev != null && ev.elitePrefab != null)
                {
                    elitePrefab = ev.elitePrefab;
                    hpMult = ev.hpMultiplier;
                    speedMult = ev.speedMultiplier;
                    if (!string.IsNullOrWhiteSpace(ev.warningMessage))
                    {
                        warningMsg = ev.warningMessage;
                    }
                    break;
                }
            }
        }

        if (elitePrefab == null)
        {
            return false;
        }

        Vector3 spawnPos = CalculateSafeSpawnPosition(closeForTest);
        GameObject spawned = SpawnPrefabAt(elitePrefab, spawnPos, hpMult, speedMult);
        if (spawned != null)
        {
            HUDController hud = FindFirstObjectByType<HUDController>();
            if (hud != null)
            {
                hud.ShowAnnouncement(warningMsg, new Color(0.35f, 0.85f, 1f, 1f), 3.0f);
            }
            return true;
        }

        return false;
    }

    public void DespawnEnemiesOutsideRadius(Vector2 center, float maxRadius)
    {
        ResolveReferences();
        float maxRadiusSqr = maxRadius * maxRadius;

        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            GameObject enemy = activeEnemies[i];
            if (enemy == null || !enemy.activeInHierarchy)
            {
                activeEnemies.RemoveAt(i);
                continue;
            }

            Vector2 offset = (Vector2)enemy.transform.position - center;
            if (offset.sqrMagnitude > maxRadiusSqr)
            {
                if (poolManager != null)
                {
                    poolManager.Return(enemy);
                }
                else
                {
                    Destroy(enemy);
                }
                activeEnemies.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Thu hồi toàn bộ quái đang sống về Pool và đặt lại bộ đếm Spawn (dùng khi Restart).
    /// </summary>
    public void ResetSpawner()
    {
        DespawnAllEnemies();
        triggeredEliteIndices.Clear();
        spawnTimer = 0f;
        bossMinionTimer = 0f;
        survivalTime = 0f;
        currentSpawnInterval = waveData != null && waveData.stages != null && waveData.stages.Count > 0
            ? waveData.stages[0].spawnInterval
            : CalculateCurrentInterval(0f);
    }

    /// <summary>
    /// Trả toàn bộ quái do Spawner quản lý về ObjectPoolManager.
    /// </summary>
    public void DespawnAllEnemies()
    {
        ResolveReferences();

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            GameObject enemy = activeEnemies[i];
            if (enemy == null) continue;

            if (poolManager != null)
            {
                poolManager.Return(enemy);
            }
            else
            {
                Destroy(enemy);
            }
        }

        activeEnemies.Clear();
    }

    private bool CanSpawnNow()
    {
        if (GameManager.Instance != null)
        {
            return GameManager.Instance.IsCombatActive;
        }

        return Time.timeScale > 0.001f;
    }

    private float CalculateCurrentInterval(float elapsed)
    {
        if (difficultyMode == DifficultyScalingMode.MvpTiered)
        {
            if (elapsed < 60f) return tier1Interval;
            if (elapsed < 120f) return tier2Interval;
            if (elapsed < 180f) return tier3Interval;
            return tier4Interval;
        }

        // Chế độ ContinuousLerp (tự co giãn theo SurvivalDuration của GameTimer nếu có)
        float totalDuration = GameTimer.Instance != null ? GameTimer.Instance.SurvivalDuration : 1200f;
        float finalWaveTime = GameTimer.Instance != null ? GameTimer.Instance.FinalWaveThreshold : 1170f;

        float progress = Mathf.Clamp01(elapsed / Mathf.Max(1f, totalDuration));
        float interval = Mathf.Lerp(initialSpawnInterval, minSpawnInterval, progress);

        if (elapsed >= finalWaveTime)
        {
            interval = minSpawnInterval * 0.7f;
        }

        return Mathf.Max(0.1f, interval);
    }

    private void SpawnFromWaveStage(WaveDataSO.WaveStage stage, bool isCloseForTesting)
    {
        if (player == null || stage == null) return;

        WaveDataSO.WeightedEnemyEntry picked = PickWeightedEntry(stage.enemyPool);
        GameObject prefabToSpawn = picked != null ? picked.prefab : SelectEnemyPrefab();
        if (prefabToSpawn == null)
        {
            return;
        }

        float hpMult = picked != null ? picked.hpMultiplier : 1f;
        float speedMult = picked != null ? picked.speedMultiplier : 1f;
        Vector3 spawnPos = CalculateSafeSpawnPosition(isCloseForTesting);
        SpawnPrefabAt(prefabToSpawn, spawnPos, hpMult, speedMult);
    }

    private WaveDataSO.WeightedEnemyEntry PickWeightedEntry(List<WaveDataSO.WeightedEnemyEntry> pool)
    {
        if (pool == null || pool.Count == 0)
        {
            return null;
        }

        float totalWeight = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            WaveDataSO.WeightedEnemyEntry entry = pool[i];
            if (entry != null && entry.prefab != null && entry.weight > 0f)
            {
                totalWeight += entry.weight;
            }
        }

        if (totalWeight <= 0f)
        {
            return null;
        }

        float roll = Random.value * totalWeight;
        float accum = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            WaveDataSO.WeightedEnemyEntry entry = pool[i];
            if (entry == null || entry.prefab == null || entry.weight <= 0f)
            {
                continue;
            }

            accum += entry.weight;
            if (roll <= accum)
            {
                return entry;
            }
        }

        return pool[pool.Count - 1];
    }

    private GameObject SpawnPrefabAt(GameObject prefabToSpawn, Vector3 spawnPos, float hpMultiplier, float speedMultiplier)
    {
        if (prefabToSpawn == null) return null;

        ResolveReferences();
        GameObject enemyGo = poolManager != null
            ? poolManager.Spawn(prefabToSpawn, spawnPos, Quaternion.identity)
            : Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);

        if (enemyGo == null) return null;

        EnemyController ec = enemyGo.GetComponent<EnemyController>();
        float darknessHpMult = MetaProgressionApplier.ActiveDarkness.EnemyHpMultiplier;
        float darknessSpeedMult = MetaProgressionApplier.ActiveDarkness.EnemySpeedMultiplier;
        float finalHpMult = hpMultiplier * darknessHpMult;
        float finalSpeedMult = speedMultiplier * darknessSpeedMult;
        if (ec != null && (Mathf.Abs(finalHpMult - 1f) > 0.001f || Mathf.Abs(finalSpeedMult - 1f) > 0.001f))
        {
            ec.ApplyWaveMultipliers(finalHpMult, finalSpeedMult);
        }

        if (!activeEnemies.Contains(enemyGo))
        {
            activeEnemies.Add(enemyGo);
        }

        if (enableLogs)
        {
            Debug.Log($"[EnemySpawner] Spawned {prefabToSpawn.name} tại {spawnPos} | Interval: {currentSpawnInterval:0.##}s | Alive: {activeEnemies.Count}/{maxEnemiesAlive}");
        }

        return enemyGo;
    }

    private void SpawnEnemy(bool isCloseForTesting)
    {
        if (player == null) return;

        GameObject prefabToSpawn = SelectEnemyPrefab();
        if (prefabToSpawn == null)
        {
            Debug.LogWarning("[EnemySpawner] Không có Enemy Prefab nào được gán để spawn!");
            return;
        }

        Vector3 spawnPos = CalculateSafeSpawnPosition(isCloseForTesting);

        ResolveReferences();
        GameObject enemyGo = poolManager != null
            ? poolManager.Spawn(prefabToSpawn, spawnPos, Quaternion.identity)
            : Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);

        if (enemyGo == null) return;

        if (!activeEnemies.Contains(enemyGo))
        {
            activeEnemies.Add(enemyGo);
        }

        if (enableLogs)
        {
            Debug.Log($"[EnemySpawner] Spawned {prefabToSpawn.name} tại {spawnPos} | Interval: {currentSpawnInterval:0.##}s | Alive: {activeEnemies.Count}/{maxEnemiesAlive}");
        }
    }

    private GameObject SelectEnemyPrefab()
    {
        GameObject prefabToSpawn = shadowBeastPrefab;

        float ghoulChance = Mathf.Clamp01((survivalTime - 60f) / 300f) * 0.4f;  // Xuất hiện từ phút 1
        float wraithChance = Mathf.Clamp01((survivalTime - 180f) / 600f) * 0.25f; // Xuất hiện từ phút 3

        float roll = Random.value;
        if (roll < wraithChance && darkWraithPrefab != null)
        {
            prefabToSpawn = darkWraithPrefab;
        }
        else if (roll < (wraithChance + ghoulChance) && forestGhoulPrefab != null)
        {
            prefabToSpawn = forestGhoulPrefab;
        }

        if (prefabToSpawn == null)
        {
            prefabToSpawn = shadowBeastPrefab ?? forestGhoulPrefab ?? darkWraithPrefab;
        }

        return prefabToSpawn;
    }

    private Vector3 CalculateSafeSpawnPosition(bool isCloseForTesting)
    {
        float requiredSafeDist = isCloseForTesting ? 3.2f : minSafeDistanceFromPlayer;
        Vector3 bestPos = player.position + Vector3.right * requiredSafeDist;
        float bestDistSqr = -1f;
        const int maxAttempts = 12;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 candidate = GenerateCandidatePosition(isCloseForTesting);

            if (useArenaBounds)
            {
                candidate.x = Mathf.Clamp(candidate.x, arenaMin.x + 0.3f, arenaMax.x - 0.3f);
                candidate.y = Mathf.Clamp(candidate.y, arenaMin.y + 0.3f, arenaMax.y - 0.3f);
            }

            float distSqr = ((Vector2)candidate - (Vector2)player.position).sqrMagnitude;
            if (distSqr > bestDistSqr)
            {
                bestDistSqr = distSqr;
                bestPos = candidate;
            }

            if (distSqr >= requiredSafeDist * requiredSafeDist)
            {
                return candidate;
            }
        }

        return bestPos;
    }

    private Vector3 GenerateCandidatePosition(bool isCloseForTesting)
    {
        if (isCloseForTesting)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float dist = Random.Range(3.5f, 5.5f);
            return player.position + new Vector3(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist, 0f);
        }

        if (useArenaBounds)
        {
            int edge = Random.Range(0, 4);
            return edge switch
            {
                0 => new Vector3(Random.Range(arenaMin.x + 1f, arenaMax.x - 1f), arenaMax.y, 0f),
                1 => new Vector3(Random.Range(arenaMin.x + 1f, arenaMax.x - 1f), arenaMin.y, 0f),
                2 => new Vector3(arenaMin.x, Random.Range(arenaMin.y + 1f, arenaMax.y - 1f), 0f),
                _ => new Vector3(arenaMax.x, Random.Range(arenaMin.y + 1f, arenaMax.y - 1f), 0f)
            };
        }

        if (useCameraOffscreenRing)
        {
            if (cachedMainCamera == null)
            {
                cachedMainCamera = Camera.main;
            }

            if (cachedMainCamera != null && cachedMainCamera.orthographic)
            {
                float halfH = cachedMainCamera.orthographicSize;
                float halfW = halfH * Mathf.Max(0.5f, cachedMainCamera.aspect);
                float diag = Mathf.Sqrt(halfW * halfW + halfH * halfH);
                float camMinR = Mathf.Max(minSafeDistanceFromPlayer, diag + offscreenPaddingMin);
                float camMaxR = camMinR + Mathf.Max(0.5f, offscreenRingThickness);
                float camAngle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float camDist = Random.Range(camMinR, camMaxR);
                return player.position + new Vector3(Mathf.Cos(camAngle) * camDist, Mathf.Sin(camAngle) * camDist, 0f);
            }
        }

        float minR = Mathf.Max(minSafeDistanceFromPlayer, spawnDistanceMin);
        float maxR = Mathf.Max(minR, spawnDistanceMax);
        float randomAngle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float distance = Random.Range(minR, maxR);
        return player.position + new Vector3(Mathf.Cos(randomAngle) * distance, Mathf.Sin(randomAngle) * distance, 0f);
    }

    private void CleanupInactiveEnemies()
    {
        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            GameObject enemy = activeEnemies[i];
            if (enemy == null || !enemy.activeInHierarchy)
            {
                activeEnemies.RemoveAt(i);
            }
        }
    }

    private void ResolveReferences()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (poolManager == null)
        {
            poolManager = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance
                : FindFirstObjectByType<ObjectPoolManager>();
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Spawn 1 Enemy Now")]
    private void EditorTestSpawnOne()
    {
        ResolveReferences();
        CleanupInactiveEnemies();
        SpawnEnemy(true);
    }

    [ContextMenu("Test / Simulate 65s (Tier 2 - 2.0s)")]
    private void EditorTestTier2()
    {
        if (GameTimer.Instance != null) GameTimer.Instance.SetElapsedTime(65f);
        survivalTime = 65f;
        currentSpawnInterval = CalculateCurrentInterval(survivalTime);
        Debug.Log($"[EnemySpawner] Simulated {survivalTime}s -> CurrentSpawnInterval = {currentSpawnInterval}s");
    }

    [ContextMenu("Test / Simulate 125s (Tier 3 - 1.5s)")]
    private void EditorTestTier3()
    {
        if (GameTimer.Instance != null) GameTimer.Instance.SetElapsedTime(125f);
        survivalTime = 125f;
        currentSpawnInterval = CalculateCurrentInterval(survivalTime);
        Debug.Log($"[EnemySpawner] Simulated {survivalTime}s -> CurrentSpawnInterval = {currentSpawnInterval}s");
    }

    [ContextMenu("Test / Simulate 185s (Tier 4 - 1.0s)")]
    private void EditorTestTier4()
    {
        if (GameTimer.Instance != null) GameTimer.Instance.SetElapsedTime(185f);
        survivalTime = 185f;
        currentSpawnInterval = CalculateCurrentInterval(survivalTime);
        Debug.Log($"[EnemySpawner] Simulated {survivalTime}s -> CurrentSpawnInterval = {currentSpawnInterval}s");
    }

    [ContextMenu("Test / Reset Spawner & Despawn All")]
    private void EditorTestResetSpawner()
    {
        ResetSpawner();
        Debug.Log("[EnemySpawner] Đã thu hồi toàn bộ quái về Pool và reset Spawner.");
    }
#endif
}
