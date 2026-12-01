using System;
using System.Collections.Generic;
using UnityEngine;

public class ObjectPoolManager : MonoBehaviour
{
    [Serializable]
    public class PoolConfig
    {
        public GameObject prefab;
        [Min(1)] public int initialSize = 20;
    }

    public static ObjectPoolManager Instance { get; private set; }

    [Header("Cấu hình Pool khởi tạo sẵn")]
    [SerializeField] private List<PoolConfig> initialPools = new List<PoolConfig>();

    private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>();
    private readonly Dictionary<GameObject, Transform> poolContainers = new Dictionary<GameObject, Transform>();
    private readonly HashSet<GameObject> activeInstances = new HashSet<GameObject>();

    public bool IsShuttingDown { get; private set; }
    public int ActiveCount => activeInstances.Count;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        IsShuttingDown = false;
        PrewarmAllPools();
    }

    private void OnApplicationQuit()
    {
        IsShuttingDown = true;
    }

    private void OnDestroy()
    {
        IsShuttingDown = true;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void PrewarmAllPools()
    {
        for (int i = 0; i < initialPools.Count; i++)
        {
            PoolConfig config = initialPools[i];
            if (config == null || config.prefab == null)
            {
                continue;
            }

            Prewarm(config.prefab, Mathf.Max(1, config.initialSize));
        }
    }

    public void Prewarm(GameObject prefab, int count)
    {
        if (prefab == null || count <= 0)
        {
            return;
        }

        Queue<GameObject> queue = GetOrCreateQueue(prefab);
        Transform container = poolContainers[prefab];

        for (int i = 0; i < count; i++)
        {
            GameObject instance = CreatePooledInstance(prefab, container, startInPool: true);
            queue.Enqueue(instance);
        }
    }

    /// <summary>
    /// Lấy đối tượng từ Pool (tự mở rộng nếu hết) và gọi IPoolable.OnSpawnFromPool().
    /// </summary>
    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null || IsShuttingDown)
        {
            return null;
        }

        Queue<GameObject> queue = GetOrCreateQueue(prefab);
        GameObject instance = null;

        while (queue.Count > 0 && instance == null)
        {
            instance = queue.Dequeue();
        }

        if (instance == null)
        {
            instance = CreatePooledInstance(prefab, poolContainers[prefab], startInPool: false);
        }

        PooledObject pooledObj = instance.GetComponent<PooledObject>();
        if (pooledObj != null)
        {
            pooledObj.MarkSpawned();
        }

        instance.transform.SetPositionAndRotation(position, rotation);
        activeInstances.Add(instance);

        if (!instance.activeSelf)
        {
            instance.SetActive(true);
        }

        IPoolable[] poolables = instance.GetComponents<IPoolable>();
        for (int i = 0; i < poolables.Length; i++)
        {
            poolables[i].OnSpawnFromPool();
        }

        return instance;
    }

    /// <summary>
    /// Chủ động trả đối tượng về Pool (hỗ trợ cả đối tượng tự gọi SetActive(false) trong OnReturnToPool).
    /// </summary>
    public void Return(GameObject instance)
    {
        if (instance == null || IsShuttingDown)
        {
            return;
        }

        PooledObject pooledObj = instance.GetComponent<PooledObject>();
        if (pooledObj == null || pooledObj.PrefabKey == null)
        {
            Destroy(instance);
            return;
        }

        if (pooledObj.IsInPool)
        {
            return;
        }

        if (instance.activeSelf)
        {
            IPoolable[] poolables = instance.GetComponents<IPoolable>();
            for (int i = 0; i < poolables.Length; i++)
            {
                poolables[i].OnReturnToPool();
            }

            if (instance.activeSelf)
            {
                instance.SetActive(false);
            }
        }

        if (!pooledObj.IsInPool)
        {
            InternalReturnToQueue(pooledObj.PrefabKey, instance, pooledObj);
        }
    }

    /// <summary>
    /// Thu hồi toàn bộ đối tượng đang hoạt động về Pool (dùng khi Restart trận đấu).
    /// </summary>
    public void ReturnAll()
    {
        if (activeInstances.Count == 0)
        {
            return;
        }

        List<GameObject> snapshot = new List<GameObject>(activeInstances);
        for (int i = 0; i < snapshot.Count; i++)
        {
            if (snapshot[i] != null)
            {
                Return(snapshot[i]);
            }
        }

        activeInstances.Clear();
    }

    /// <summary>
    /// Đếm số lượng đối tượng đang hoạt động thuộc một Prefab cụ thể.
    /// </summary>
    public int GetActiveCount(GameObject prefab)
    {
        if (prefab == null)
        {
            return 0;
        }

        int count = 0;
        foreach (GameObject go in activeInstances)
        {
            if (go == null || !go.activeSelf)
            {
                continue;
            }

            PooledObject po = go.GetComponent<PooledObject>();
            if (po != null && po.PrefabKey == prefab)
            {
                count++;
            }
        }

        return count;
    }

    internal void InternalReturnToQueue(GameObject prefabKey, GameObject instance, PooledObject pooledObj)
    {
        if (IsShuttingDown || prefabKey == null || instance == null || pooledObj == null)
        {
            return;
        }

        if (pooledObj.IsInPool)
        {
            return;
        }

        pooledObj.MarkInPool();
        activeInstances.Remove(instance);

        Queue<GameObject> queue = GetOrCreateQueue(prefabKey);
        queue.Enqueue(instance);
    }

    private Queue<GameObject> GetOrCreateQueue(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Queue<GameObject> queue))
        {
            queue = new Queue<GameObject>();
            pools[prefab] = queue;

            GameObject containerObj = new GameObject($"Pool_{prefab.name}");
            containerObj.transform.SetParent(transform, false);
            poolContainers[prefab] = containerObj.transform;
        }

        return queue;
    }

    private GameObject CreatePooledInstance(GameObject prefab, Transform container, bool startInPool)
    {
        GameObject instance = Instantiate(prefab, container);
        PooledObject pooledObj = instance.GetComponent<PooledObject>();
        if (pooledObj == null)
        {
            pooledObj = instance.AddComponent<PooledObject>();
        }

        pooledObj.Initialize(this, prefab, startInPool);

        if (startInPool && instance.activeSelf)
        {
            instance.SetActive(false);
        }

        return instance;
    }
}
