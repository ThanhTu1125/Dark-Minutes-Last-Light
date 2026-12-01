using UnityEngine;

/// <summary>
/// Tự động gắn bởi ObjectPoolManager để thu hồi đối tượng về hàng đợi khi nó bị SetActive(false)
/// (ví dụ khi EnemyController.Die() hoặc Projectile gọi OnReturnToPool()).
/// </summary>
[DisallowMultipleComponent]
public class PooledObject : MonoBehaviour
{
    private ObjectPoolManager manager;
    private GameObject prefabKey;
    private bool isInPool;

    public GameObject PrefabKey => prefabKey;
    public bool IsInPool => isInPool;

    public void Initialize(ObjectPoolManager poolManager, GameObject sourcePrefab, bool startInPool)
    {
        manager = poolManager;
        prefabKey = sourcePrefab;
        isInPool = startInPool;
    }

    public void MarkSpawned()
    {
        isInPool = false;
    }

    public void MarkInPool()
    {
        isInPool = true;
    }

    private void OnDisable()
    {
        if (isInPool || manager == null || manager.IsShuttingDown)
        {
            return;
        }

        manager.InternalReturnToQueue(prefabKey, gameObject, this);
    }
}
