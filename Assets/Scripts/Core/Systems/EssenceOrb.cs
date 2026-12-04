using UnityEngine;

/// <summary>
/// Ngọc Essence (XP) tương thích ObjectPoolManager (IPoolable).
/// Đảm bảo mỗi ngọc chỉ cộng XP đúng 1 lần và có sẵn lực hút Magnet về phía Player.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class EssenceOrb : MonoBehaviour, IPoolable
{
    [Header("Thông số Essence")]
    [SerializeField] private int expAmount = 15;
    [SerializeField] private float magnetRadius = 2.8f;
    [SerializeField] private float magnetSpeed = 10f;
    [SerializeField] private float collectDistance = 0.35f;

    private Collider2D orbCollider;
    private Transform playerTransform;
    private PlayerStatus playerStatus;
    private bool isCollected;
    private bool isForceMagnetized;

    private void Awake()
    {
        orbCollider = GetComponent<Collider2D>();
        if (orbCollider != null)
        {
            orbCollider.isTrigger = true;
        }
    }

    public void Initialize(int xpValue, Transform player = null)
    {
        expAmount = Mathf.Max(1, xpValue);
        if (player != null)
        {
            playerTransform = player;
            playerStatus = player.GetComponent<PlayerStatus>();
        }
        else
        {
            CachePlayerReference();
        }
    }

    /// <summary>
    /// Kích hoạt hút toàn bộ bản đồ (phục vụ vật phẩm Nam Châm / Magnet khi hạ Elite).
    /// </summary>
    public void ActivateGlobalMagnet(Transform target)
    {
        if (isCollected || target == null)
        {
            return;
        }

        playerTransform = target;
        playerStatus = target.GetComponent<PlayerStatus>();
        isForceMagnetized = true;
    }

    public void OnSpawnFromPool()
    {
        isCollected = false;
        isForceMagnetized = false;

        if (orbCollider != null)
        {
            orbCollider.enabled = true;
        }

        CachePlayerReference();
    }

    public void OnReturnToPool()
    {
        isCollected = true;
        isForceMagnetized = false;

        if (orbCollider != null)
        {
            orbCollider.enabled = false;
        }

        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (isCollected)
        {
            return;
        }

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            return;
        }

        if (playerTransform == null)
        {
            CachePlayerReference();
            if (playerTransform == null)
            {
                return;
            }
        }

        if (playerStatus != null && playerStatus.isDead)
        {
            return;
        }

        float distance = Vector2.Distance(transform.position, playerTransform.position);
        float activeMagnetRadius = PlayerStatsContainer.Instance != null
            ? PlayerStatsContainer.Instance.GetValue(StatType.PickupRadius)
            : magnetRadius;

        if (isForceMagnetized || distance <= activeMagnetRadius)
        {
            float speed = isForceMagnetized ? magnetSpeed * 1.6f : magnetSpeed;
            transform.position = Vector3.MoveTowards(
                transform.position,
                playerTransform.position,
                speed * Time.deltaTime
            );

            if (distance <= collectDistance)
            {
                Collect(playerTransform.gameObject);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected || other == null)
        {
            return;
        }

        if (!other.CompareTag("Player"))
        {
            return;
        }

        Collect(other.gameObject);
    }

    private void Collect(GameObject playerObj)
    {
        if (isCollected)
        {
            return;
        }

        PlayerStatus status = playerStatus != null ? playerStatus : playerObj.GetComponent<PlayerStatus>();
        if (status != null && status.isDead)
        {
            return;
        }

        isCollected = true;
        if (orbCollider != null)
        {
            orbCollider.enabled = false;
        }

        if (XPSystem.Instance != null)
        {
            XPSystem.Instance.AddXP(expAmount);
        }
        else if (status != null)
        {
            status.GainExperience(expAmount);
        }

        if (ObjectPoolManager.Instance != null)
        {
            ObjectPoolManager.Instance.Return(gameObject);
        }
        else
        {
            OnReturnToPool();
        }
    }

    private void CachePlayerReference()
    {
        if (playerTransform != null)
        {
            return;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerStatus = playerObj.GetComponent<PlayerStatus>();
        }
    }
}
