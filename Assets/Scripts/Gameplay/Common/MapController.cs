using System.Collections.Generic;
using UnityEngine;

public class MapController : MonoBehaviour
{
    [Header("Chế độ Bản Đồ")]
    [Tooltip("Bật để chạy Map Vô Tận (Infinite 3x3 Chunk Repositioning). Tắt để dùng Arena cố định.")]
    public bool isInfiniteMap = true;

    [Header("Giới hạn Khu đất (Arena Bounds - Legacy)")]
    public Vector2 arenaMin = new Vector2(-14.5f, -11.5f);
    public Vector2 arenaMax = new Vector2(14.5f, 11.5f);

    [Header("Cài đặt Bản đồ Vô tận")]
    public GameObject chunkPrefab; // Ground.prefab (24x24 đối xứng)
    public Transform player;
    public float chunkSize = 24f;

    private Vector2Int lastPlayerChunk;
    private readonly Dictionary<Vector2Int, GameObject> activeChunks = new Dictionary<Vector2Int, GameObject>(16);
    private readonly List<Vector2Int> coordsToRecycle = new List<Vector2Int>(9);
    private readonly Queue<GameObject> recycledChunkPool = new Queue<GameObject>(9);

    private void Start()
    {
        if (chunkPrefab == null)
        {
#if UNITY_EDITOR
            chunkPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Ground.prefab");
#endif
            if (chunkPrefab == null)
            {
                Debug.LogWarning("[MapController] chunkPrefab chưa được gán! Vui lòng gán Ground.prefab vào MapController trong Inspector.");
            }
        }

        if (player == null)
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo != null)
            {
                player = playerGo.transform;
            }
        }

        if (!isInfiniteMap)
        {
            SetupBoundedArena();
            return;
        }

        // Mở khóa biên Arena trên Player, EnemySpawner và Camera khi chạy Infinite Map
        PlayerController playerCtrl = player != null ? player.GetComponent<PlayerController>() : FindFirstObjectByType<PlayerController>();
        if (playerCtrl != null)
        {
            playerCtrl.SetArenaClampEnabled(false);
        }

        EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
        if (spawner != null)
        {
            spawner.SetUseArenaBounds(false);
        }

        CameraFollow camFollow = FindFirstObjectByType<CameraFollow>();
        if (camFollow != null)
        {
            camFollow.SetArenaClampEnabled(false);
        }

        if (player != null && chunkPrefab != null)
        {
            lastPlayerChunk = GetChunkCoord(player.position);
            SpawnInitialChunks(lastPlayerChunk);
        }
    }

    private void Update()
    {
        if (!isInfiniteMap || player == null || chunkPrefab == null) return;

        Vector2Int currentChunk = GetChunkCoord(player.position);
        if (currentChunk != lastPlayerChunk)
        {
            lastPlayerChunk = currentChunk;
            UpdateChunks(currentChunk);
        }
    }

    public Vector2Int GetChunkCoord(Vector3 pos)
    {
        float size = Mathf.Max(1f, chunkSize);
        int cx = Mathf.FloorToInt((pos.x + size * 0.5f) / size);
        int cy = Mathf.FloorToInt((pos.y + size * 0.5f) / size);
        return new Vector2Int(cx, cy);
    }

    private void SpawnInitialChunks(Vector2Int centerChunk)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector2Int coord = new Vector2Int(centerChunk.x + dx, centerChunk.y + dy);
                if (activeChunks.ContainsKey(coord)) continue;

                Vector3 spawnPos = new Vector3(coord.x * chunkSize, coord.y * chunkSize, 0f);
                GameObject newChunk = Instantiate(chunkPrefab, spawnPos, Quaternion.identity, transform);
                if (newChunk != null)
                {
                    ChunkDecorator decor = newChunk.GetComponent<ChunkDecorator>();
                    if (decor != null) decor.Decorate(coord);
                    activeChunks[coord] = newChunk;
                }
            }
        }
    }

    private void UpdateChunks(Vector2Int centerChunk)
    {
        coordsToRecycle.Clear();

        foreach (KeyValuePair<Vector2Int, GameObject> kvp in activeChunks)
        {
            Vector2Int coord = kvp.Key;
            if (Mathf.Abs(coord.x - centerChunk.x) > 1 || Mathf.Abs(coord.y - centerChunk.y) > 1)
            {
                coordsToRecycle.Add(coord);
            }
        }

        for (int i = 0; i < coordsToRecycle.Count; i++)
        {
            Vector2Int oldCoord = coordsToRecycle[i];
            if (activeChunks.TryGetValue(oldCoord, out GameObject chunkGo))
            {
                activeChunks.Remove(oldCoord);
                if (chunkGo != null)
                {
                    recycledChunkPool.Enqueue(chunkGo);
                }
            }
        }

        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector2Int coord = new Vector2Int(centerChunk.x + dx, centerChunk.y + dy);
                if (activeChunks.ContainsKey(coord)) continue;

                Vector3 spawnPos = new Vector3(coord.x * chunkSize, coord.y * chunkSize, 0f);
                GameObject chunkGo = recycledChunkPool.Count > 0
                    ? recycledChunkPool.Dequeue()
                    : Instantiate(chunkPrefab, spawnPos, Quaternion.identity, transform);

                if (chunkGo != null)
                {
                    chunkGo.transform.position = spawnPos;
                    ChunkDecorator decor = chunkGo.GetComponent<ChunkDecorator>();
                    if (decor != null) decor.Decorate(coord);
                    activeChunks[coord] = chunkGo;
                }
            }
        }
    }

    public void SetupBoundedArena()
    {
        Transform existingGround = transform.Find("Ground_Arena");
        if (existingGround == null)
        {
            GameObject sceneGround = GameObject.Find("Grid");
            if (sceneGround != null && sceneGround.transform.parent != transform)
            {
                sceneGround.transform.position = new Vector3(-7f, -7f, 0f);
            }
            else if (chunkPrefab != null)
            {
                GameObject groundObj = Instantiate(chunkPrefab, new Vector3(-7f, -7f, 0f), Quaternion.identity, transform);
                groundObj.name = "Ground_Arena";
            }
        }
        else
        {
            existingGround.position = new Vector3(-7f, -7f, 0f);
        }

        SetupBoundaryWalls();
    }

    public void SetupBoundaryWalls()
    {
        Transform boundsParent = transform.Find("MapBoundaries");
        if (boundsParent == null)
        {
            GameObject bp = new GameObject("MapBoundaries");
            bp.transform.SetParent(transform, false);
            boundsParent = bp.transform;
        }

        EnsureWall(boundsParent, "Wall_North", new Vector2(0f, 12.5f), new Vector2(34f, 2f));
        EnsureWall(boundsParent, "Wall_South", new Vector2(0f, -12.5f), new Vector2(34f, 2f));
        EnsureWall(boundsParent, "Wall_West", new Vector2(-15.5f, 0f), new Vector2(2f, 28f));
        EnsureWall(boundsParent, "Wall_East", new Vector2(15.5f, 0f), new Vector2(2f, 28f));
    }

    private void EnsureWall(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        Transform wall = parent.Find(name);
        GameObject wallGo = wall != null ? wall.gameObject : new GameObject(name);
        wallGo.transform.SetParent(parent, false);
        wallGo.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        wallGo.tag = "Obstacle";

        BoxCollider2D box = wallGo.GetComponent<BoxCollider2D>();
        if (box == null) box = wallGo.AddComponent<BoxCollider2D>();
        box.size = size;
        box.isTrigger = false;
    }
}
