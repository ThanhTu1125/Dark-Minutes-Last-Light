using UnityEngine;

/// <summary>
/// Lắng nghe EnemyController.OnEnemyDied để rớt EssenceOrb (dùng ObjectPoolManager)
/// hoặc cộng thẳng XP vào XPSystem.
/// </summary>
public class XPRewardHandler : MonoBehaviour
{
    [Header("Tham chiếu hệ thống")]
    [SerializeField] private XPSystem xpSystem;
    [SerializeField] private ObjectPoolManager poolManager;

    [Header("Cấu hình rớt Essence")]
    [Tooltip("Bật để sinh ngọc Essence tại vị trí quái chết. Tắt để cộng thẳng XP ngay lập tức.")]
    [SerializeField] private bool dropEssenceOrb = true;
    [SerializeField] private GameObject essenceOrbPrefab;
    [SerializeField] private int fallbackExpIfZero = 10;
    [SerializeField] private int eliteExpMultiplier = 2;

    [Header("Debug")]
    [SerializeField] private bool enableLogs = true;

    private Transform cachedPlayer;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        EnemyController.OnEnemyDied += HandleEnemyDied;
    }

    private void OnDisable()
    {
        EnemyController.OnEnemyDied -= HandleEnemyDied;
    }

    private void HandleEnemyDied(Vector3 deathPosition, int expReward, bool isElite)
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameEnded)
        {
            return;
        }

        int finalExp = expReward > 0 ? expReward : fallbackExpIfZero;
        if (isElite && eliteExpMultiplier > 1)
        {
            finalExp *= eliteExpMultiplier;
        }

        float xpMult = MetaProgressionApplier.ActiveDarkness.XpGainMultiplier;
        if (Mathf.Abs(xpMult - 1f) > 0.001f)
        {
            finalExp = Mathf.Max(1, Mathf.RoundToInt(finalExp * xpMult));
        }

        ResolveReferences();

        if (dropEssenceOrb && essenceOrbPrefab != null)
        {
            SpawnEssenceOrb(deathPosition, finalExp);
        }
        else if (xpSystem != null)
        {
            xpSystem.AddXP(finalExp);
            if (enableLogs)
            {
                Debug.Log($"[XPRewardHandler] Enemy chết -> Cộng thẳng {finalExp} XP.");
            }
        }
        else
        {
            Debug.LogWarning("[XPRewardHandler] Thiếu XPSystem để xử lý thưởng XP!");
        }
    }

    private void SpawnEssenceOrb(Vector3 position, int expValue)
    {
        GameObject orbObj = poolManager != null
            ? poolManager.Spawn(essenceOrbPrefab, position, Quaternion.identity)
            : Instantiate(essenceOrbPrefab, position, Quaternion.identity);

        if (orbObj == null)
        {
            return;
        }

        EssenceOrb orb = orbObj.GetComponent<EssenceOrb>();
        if (orb != null)
        {
            orb.Initialize(expValue, cachedPlayer);
        }

        if (enableLogs)
        {
            Debug.Log($"[XPRewardHandler] Rớt EssenceOrb ({expValue} XP) tại {position}");
        }
    }

    /// <summary>
    /// Hút toàn bộ EssenceOrb đang có trên bản đồ về phía Player (sẵn sàng cho tính năng Magnet).
    /// </summary>
    public void CollectAllActiveEssence()
    {
        ResolveReferences();
        if (cachedPlayer == null)
        {
            return;
        }

        EssenceOrb[] activeOrbs = FindObjectsByType<EssenceOrb>(FindObjectsSortMode.None);
        for (int i = 0; i < activeOrbs.Length; i++)
        {
            if (activeOrbs[i] != null && activeOrbs[i].gameObject.activeInHierarchy)
            {
                activeOrbs[i].ActivateGlobalMagnet(cachedPlayer);
            }
        }
    }

    private void ResolveReferences()
    {
        if (xpSystem == null)
        {
            xpSystem = XPSystem.Instance != null ? XPSystem.Instance : FindFirstObjectByType<XPSystem>();
        }

        if (poolManager == null)
        {
            poolManager = ObjectPoolManager.Instance != null ? ObjectPoolManager.Instance : FindFirstObjectByType<ObjectPoolManager>();
        }

        if (cachedPlayer == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                cachedPlayer = playerObj.transform;
            }
        }
    }
}
