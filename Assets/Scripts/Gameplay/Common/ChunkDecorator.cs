using System.Collections.Generic;
using UnityEngine;

public class ChunkDecorator : MonoBehaviour
{
    [Header("Cấu hình Cây Thông Nhỏ (Infinite Map)")]
    [SerializeField] private bool useSinglePineTreeMode = true;
    [SerializeField] private Sprite pineTreeSprite;
    [SerializeField] private float chunkSize = 24f;
    [SerializeField] private int gridColumns = 4;   // 4x3 = 12 cây / chunk 24x24 -> ~3.7 cây trên màn hình 16:9 (ortho 5)
    [SerializeField] private int gridRows = 3;
    [SerializeField, Range(0f, 0.45f)] private float cellJitterRatio = 0.28f;
    [SerializeField] private float treeScaleMin = 2.2f;
    [SerializeField] private float treeScaleMax = 2.6f;
    [SerializeField] private Color treeTint = new Color(0.75f, 0.82f, 0.88f, 1f);
    [SerializeField] private int treeSortingOrder = 1;
    [SerializeField] private float spawnClearRadius = 2.6f;
    [SerializeField] private bool addTrunkCollider = true;
    [SerializeField] private Vector2 trunkColliderSize = new Vector2(0.12f, 0.13f);
    [SerializeField] private Vector2 trunkColliderOffset = new Vector2(0f, -0.155f);

    [Header("Kho Tài Nguyên Vật Cản (Legacy Fallback)")]
    public GameObject[] treePrefabs;
    public Sprite[] rockSprites;
    public Sprite[] bushSprites;

    [Header("Số lượng tối đa mỗi Khối (Legacy Pool)")]
    [SerializeField] private int maxTrees = 4;
    [SerializeField] private int maxRocks = 3;
    [SerializeField] private int maxBushes = 4;

    private readonly List<GameObject> pooledPineTrees = new List<GameObject>(16);
    private readonly List<SpriteRenderer> pooledPineRenderers = new List<SpriteRenderer>(16);
    private readonly List<GameObject> pooledTrees = new List<GameObject>();
    private readonly List<GameObject> pooledRocks = new List<GameObject>();
    private readonly List<GameObject> pooledBushes = new List<GameObject>();
    private bool isPoolInitialized = false;

    private void Awake()
    {
        InitializePool();
    }

    public void InitializePool()
    {
        if (isPoolInitialized) return;
        isPoolInitialized = true;

        Transform decorParent = transform.Find("Decorations");
        if (decorParent == null)
        {
            GameObject parentGo = new GameObject("Decorations");
            parentGo.transform.SetParent(transform, false);
            decorParent = parentGo.transform;
        }

        if (useSinglePineTreeMode)
        {
            InitializePineTreePool(decorParent);
            return;
        }

        InitializeLegacyPools(decorParent);
    }

    private void InitializePineTreePool(Transform decorParent)
    {
        int totalCount = Mathf.Max(1, gridColumns) * Mathf.Max(1, gridRows);
        int obstacleLayer = LayerMask.NameToLayer("Obstacle");

        for (int i = 0; i < totalCount; i++)
        {
            GameObject treeGo = new GameObject($"PineTree_{i}");
            treeGo.transform.SetParent(decorParent, false);
            treeGo.tag = "Obstacle";
            if (obstacleLayer >= 0)
            {
                treeGo.layer = obstacleLayer;
            }

            SpriteRenderer sr = treeGo.AddComponent<SpriteRenderer>();
            sr.sprite = pineTreeSprite;
            sr.color = treeTint;
            sr.sortingOrder = treeSortingOrder;

            if (addTrunkCollider)
            {
                CircleCollider2D oldCircle = treeGo.GetComponent<CircleCollider2D>();
                if (oldCircle != null)
                {
                    if (Application.isPlaying) Destroy(oldCircle);
                    else DestroyImmediate(oldCircle);
                }

                BoxCollider2D boxCol = treeGo.GetComponent<BoxCollider2D>();
                if (boxCol == null) boxCol = treeGo.AddComponent<BoxCollider2D>();
                boxCol.isTrigger = false;
                boxCol.size = trunkColliderSize;
                boxCol.offset = trunkColliderOffset;
            }

            YSortOrder ySort = treeGo.AddComponent<YSortOrder>();
            ySort.IsStatic = true;
            ySort.YOffset = 0f;

            treeGo.SetActive(false);
            pooledPineTrees.Add(treeGo);
            pooledPineRenderers.Add(sr);
        }
    }

    private void InitializeLegacyPools(Transform decorParent)
    {
        if (treePrefabs != null && treePrefabs.Length > 0)
        {
            for (int i = 0; i < maxTrees; i++)
            {
                GameObject prefab = treePrefabs[i % treePrefabs.Length];
                if (prefab != null)
                {
                    GameObject treeGo = Instantiate(prefab, decorParent);
                    treeGo.name = $"Decor_Tree_{i}";
                    treeGo.tag = "Obstacle";

                    YSortOrder ySort = treeGo.GetComponent<YSortOrder>();
                    if (ySort == null) ySort = treeGo.AddComponent<YSortOrder>();
                    ySort.IsStatic = true;
                    ySort.YOffset = 0f;

                    treeGo.SetActive(false);
                    pooledTrees.Add(treeGo);
                }
            }
        }

        for (int i = 0; i < maxRocks; i++)
        {
            GameObject rockGo = new GameObject($"Decor_Rock_{i}");
            rockGo.transform.SetParent(decorParent, false);
            rockGo.tag = "Obstacle";

            SpriteRenderer sr = rockGo.AddComponent<SpriteRenderer>();
            if (rockSprites != null && rockSprites.Length > 0)
            {
                sr.sprite = rockSprites[i % rockSprites.Length];
            }
            sr.color = new Color(0.85f, 0.9f, 0.88f, 1f);

            CircleCollider2D col = rockGo.AddComponent<CircleCollider2D>();
            col.isTrigger = false;
            col.radius = 0.22f;
            col.offset = Vector2.zero;

            YSortOrder ySort = rockGo.AddComponent<YSortOrder>();
            ySort.IsStatic = true;
            ySort.YOffset = 0f;

            rockGo.SetActive(false);
            pooledRocks.Add(rockGo);
        }

        for (int i = 0; i < maxBushes; i++)
        {
            GameObject bushGo = new GameObject($"Decor_Bush_{i}");
            bushGo.transform.SetParent(decorParent, false);

            SpriteRenderer sr = bushGo.AddComponent<SpriteRenderer>();
            if (bushSprites != null && bushSprites.Length > 0)
            {
                sr.sprite = bushSprites[i % bushSprites.Length];
            }
            sr.color = new Color(0.7f, 0.85f, 0.75f, 1f);

            YSortOrder ySort = bushGo.AddComponent<YSortOrder>();
            ySort.IsStatic = true;
            ySort.YOffset = 0f;

            bushGo.SetActive(false);
            pooledBushes.Add(bushGo);
        }
    }

    public void Decorate(Vector2 chunkCoord)
    {
        Decorate(new Vector2Int(Mathf.RoundToInt(chunkCoord.x), Mathf.RoundToInt(chunkCoord.y)));
    }

    /// <summary>
    /// Trang trí khối bản đồ theo tọa độ chunk (Zero-Allocation khi useSinglePineTreeMode = true).
    /// </summary>
    public void Decorate(Vector2Int chunkCoord)
    {
        InitializePool();

        if (useSinglePineTreeMode)
        {
            DecoratePineGrid(chunkCoord);
            return;
        }

        DecorateLegacy(chunkCoord);
    }

    private void DecoratePineGrid(Vector2Int chunkCoord)
    {
        int cols = Mathf.Max(1, gridColumns);
        int rows = Mathf.Max(1, gridRows);
        float cellW = chunkSize / cols;
        float cellH = chunkSize / rows;
        float half = chunkSize * 0.5f;
        float clearDistSqr = spawnClearRadius * spawnClearRadius;
        float chunkOriginX = chunkCoord.x * chunkSize;
        float chunkOriginY = chunkCoord.y * chunkSize;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                int index = row * cols + col;
                if (index >= pooledPineTrees.Count) break;

                GameObject treeObj = pooledPineTrees[index];
                if (treeObj == null) continue;

                float baseX = -half + (col + 0.5f) * cellW;
                float baseY = -half + (row + 0.5f) * cellH;

                float jitterX = (HashToFloat01(chunkCoord.x, chunkCoord.y, index, 1) * 2f - 1f) * (cellW * cellJitterRatio);
                float jitterY = (HashToFloat01(chunkCoord.x, chunkCoord.y, index, 2) * 2f - 1f) * (cellH * cellJitterRatio);

                Vector3 localPos = new Vector3(baseX + jitterX, baseY + jitterY, 0f);
                float worldX = chunkOriginX + localPos.x;
                float worldY = chunkOriginY + localPos.y;

                if ((worldX * worldX + worldY * worldY) < clearDistSqr)
                {
                    if (treeObj.activeSelf) treeObj.SetActive(false);
                    continue;
                }

                treeObj.transform.localPosition = localPos;
                float scale = Mathf.Lerp(treeScaleMin, treeScaleMax, HashToFloat01(chunkCoord.x, chunkCoord.y, index, 3));
                treeObj.transform.localScale = new Vector3(scale, scale, 1f);

                SpriteRenderer sr = pooledPineRenderers[index];
                if (sr != null)
                {
                    if (sr.sprite == null && pineTreeSprite != null) sr.sprite = pineTreeSprite;
                    sr.flipX = HashToFloat01(chunkCoord.x, chunkCoord.y, index, 4) > 0.5f;
                }

                if (!treeObj.activeSelf) treeObj.SetActive(true);

                YSortOrder ySort = treeObj.GetComponent<YSortOrder>();
                if (ySort != null) ySort.UpdateSortingOrder();
            }
        }
    }

    private static float HashToFloat01(int cx, int cy, int cellIndex, int salt)
    {
        unchecked
        {
            uint h = 2166136261u;
            h = (h ^ (uint)cx) * 16777619u;
            h = (h ^ (uint)cy) * 16777619u;
            h = (h ^ (uint)cellIndex) * 16777619u;
            h = (h ^ (uint)salt) * 16777619u;
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777216f;
        }
    }

    private void DecorateLegacy(Vector2Int chunkCoord)
    {
        foreach (var t in pooledTrees) if (t != null) t.SetActive(false);
        foreach (var r in pooledRocks) if (r != null) r.SetActive(false);
        foreach (var b in pooledBushes) if (b != null) b.SetActive(false);

        if (chunkCoord == Vector2Int.zero)
        {
            DecorateSpawnChunk();
            return;
        }

        int seed = ((chunkCoord.x * 73856093) ^ (chunkCoord.y * 19349663)) & 0x7FFFFFFF;
        System.Random rng = new System.Random(seed);

        List<Vector2> subCells = new List<Vector2>
        {
            new Vector2(-10f, 10f), new Vector2(0f, 10f), new Vector2(10f, 10f),
            new Vector2(-10f, 0f),  new Vector2(0f, 0f),  new Vector2(10f, 0f),
            new Vector2(-10f, -10f),new Vector2(0f, -10f),new Vector2(10f, -10f)
        };

        for (int i = 0; i < subCells.Count; i++)
        {
            int swapIdx = rng.Next(i, subCells.Count);
            (subCells[i], subCells[swapIdx]) = (subCells[swapIdx], subCells[i]);
        }

        int cellIdx = 0;

        int treeCount = rng.Next(2, Mathf.Min(4, pooledTrees.Count + 1));
        for (int i = 0; i < treeCount && i < pooledTrees.Count && cellIdx < subCells.Count; i++)
        {
            GameObject tree = pooledTrees[i];
            if (tree == null) continue;

            Vector2 basePos = subCells[cellIdx++];
            float jitterX = (float)(rng.NextDouble() * 3.0 - 1.5);
            float jitterY = (float)(rng.NextDouble() * 3.0 - 1.5);
            tree.transform.localPosition = new Vector3(basePos.x + jitterX, basePos.y + jitterY, 0f);
            float scale = 0.65f + (float)(rng.NextDouble() * 0.12f);
            bool flipX = rng.Next(0, 2) == 1;
            tree.transform.localScale = new Vector3(flipX ? -scale : scale, scale, 1f);
            tree.SetActive(true);
            tree.GetComponent<YSortOrder>()?.UpdateSortingOrder();
        }

        int rockCount = rng.Next(1, Mathf.Min(3, pooledRocks.Count + 1));
        for (int i = 0; i < rockCount && i < pooledRocks.Count && cellIdx < subCells.Count; i++)
        {
            GameObject rock = pooledRocks[i];
            if (rock == null) continue;

            Vector2 basePos = subCells[cellIdx++];
            float jitterX = (float)(rng.NextDouble() * 3.0 - 1.5);
            float jitterY = (float)(rng.NextDouble() * 3.0 - 1.5);
            rock.transform.localPosition = new Vector3(basePos.x + jitterX, basePos.y + jitterY, 0f);
            float scale = 2.4f + (float)(rng.NextDouble() * 0.8f);
            bool flipX = rng.Next(0, 2) == 1;
            rock.transform.localScale = new Vector3(flipX ? -scale : scale, scale, 1f);
            SpriteRenderer sr = rock.GetComponent<SpriteRenderer>();
            if (sr != null && rockSprites != null && rockSprites.Length > 0)
            {
                sr.sprite = rockSprites[rng.Next(0, rockSprites.Length)];
            }
            rock.SetActive(true);
            rock.GetComponent<YSortOrder>()?.UpdateSortingOrder();
        }

        int bushCount = rng.Next(2, Mathf.Min(4, pooledBushes.Count + 1));
        for (int i = 0; i < bushCount && i < pooledBushes.Count && cellIdx < subCells.Count; i++)
        {
            GameObject bush = pooledBushes[i];
            if (bush == null) continue;

            Vector2 basePos = subCells[cellIdx++];
            float jitterX = (float)(rng.NextDouble() * 4.0 - 2.0);
            float jitterY = (float)(rng.NextDouble() * 4.0 - 2.0);
            bush.transform.localPosition = new Vector3(basePos.x + jitterX, basePos.y + jitterY, 0f);
            float scale = 2.2f + (float)(rng.NextDouble() * 0.6f);
            bool flipX = rng.Next(0, 2) == 1;
            bush.transform.localScale = new Vector3(flipX ? -scale : scale, scale, 1f);
            SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
            if (sr != null && bushSprites != null && bushSprites.Length > 0)
            {
                sr.sprite = bushSprites[rng.Next(0, bushSprites.Length)];
            }
            bush.SetActive(true);
            bush.GetComponent<YSortOrder>()?.UpdateSortingOrder();
        }
    }

    private void DecorateSpawnChunk()
    {
        if (pooledTrees.Count >= 2)
        {
            GameObject tree1 = pooledTrees[0];
            if (tree1 != null)
            {
                tree1.transform.localPosition = new Vector3(-11f, 11f, 0f);
                tree1.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                tree1.SetActive(true);
                tree1.GetComponent<YSortOrder>()?.UpdateSortingOrder();
            }

            GameObject tree2 = pooledTrees[1];
            if (tree2 != null)
            {
                tree2.transform.localPosition = new Vector3(11f, -11f, 0f);
                tree2.transform.localScale = new Vector3(-0.7f, 0.7f, 1f);
                tree2.SetActive(true);
                tree2.GetComponent<YSortOrder>()?.UpdateSortingOrder();
            }
        }

        if (pooledRocks.Count >= 2)
        {
            GameObject rock1 = pooledRocks[0];
            if (rock1 != null)
            {
                rock1.transform.localPosition = new Vector3(-12f, -10f, 0f);
                rock1.transform.localScale = new Vector3(2.6f, 2.6f, 1f);
                rock1.SetActive(true);
                rock1.GetComponent<YSortOrder>()?.UpdateSortingOrder();
            }

            GameObject rock2 = pooledRocks[1];
            if (rock2 != null)
            {
                rock2.transform.localPosition = new Vector3(12f, 10f, 0f);
                rock2.transform.localScale = new Vector3(-2.6f, 2.6f, 1f);
                rock2.SetActive(true);
                rock2.GetComponent<YSortOrder>()?.UpdateSortingOrder();
            }
        }
    }
}
