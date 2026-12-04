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

    [Header("Cấu hình Prefab Quái Vật")]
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
    private float survivalTime = 0f;
    private float currentSpawnInterval = 3f;
    private readonly List<GameObject> activeEnemies = new List<GameObject>();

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
        // Chỉ hoạt động khi game đang ở trạng thái Playing
        if (!CanSpawnNow())
        {
            return;
        }

        if (player == null)
        {
            ResolveReferences();
            if (player == null) return;
        }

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

        // Dọn cả quái bị Destroy lẫn quái đã SetActive(false) trả về ObjectPoolManager
        CleanupInactiveEnemies();

        currentSpawnInterval = CalculateCurrentInterval(survivalTime);

        spawnTimer += Time.deltaTime;
        if (spawnTimer >= currentSpawnInterval)
        {
            spawnTimer = 0f;
            if (activeEnemies.Count < maxEnemiesAlive)
            {
                SpawnEnemy(false);
            }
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

    /// <summary>
    /// Thu hồi toàn bộ quái đang sống về Pool và đặt lại bộ đếm Spawn (dùng khi Restart).
    /// </summary>
    public void ResetSpawner()
    {
        DespawnAllEnemies();
        spawnTimer = 0f;
        survivalTime = 0f;
        currentSpawnInterval = CalculateCurrentInterval(0f);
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
            return GameManager.Instance.IsPlaying;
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
