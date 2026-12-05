using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour, IPoolable
{
    private static readonly Collider2D[] bounceBuffer = new Collider2D[16];

    [Header("Chỉ số cơ bản")]
    [SerializeField] private float speed = 16f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private float knockback = 4f;
    [SerializeField] private int pierceCount = 1;
    [SerializeField] private int bounceCount = 0;
    [SerializeField, Min(1f)] private float bounceSearchRadius = 6.0f;
    [SerializeField] private DamageType damageType = DamageType.Physical;
    [SerializeField] private float lifetime = 2.5f;

    [Header("Hiệu ứng xoay khi bay")]
    public bool spinInFlight = false;
    [SerializeField] private float spinSpeed = 900f;

    private Vector2 moveDirection;
    private GameObject sourceOwner;
    private bool isCrit;
    private bool isInitialized = false;
    private float lifeTimer = 0f;
    private float maxRangeCache = 15f;
    private int remainingBounces;
    private float lastObstacleBounceTime = -10f;
    private readonly HashSet<int> hitTargetIds = new HashSet<int>();
    private ContactFilter2D enemyFilter;
    private bool isFilterInitialized;
    private Collider2D col;

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.isTrigger = true;
        }
        EnsureFilterInitialized();
    }

    public void Initialize(
        Vector2 direction,
        float dmg,
        float spd,
        float kb,
        int pierce,
        DamageType type,
        GameObject owner,
        float maxRange = 15f,
        bool crit = false,
        int bounce = 0)
    {
        EnsureFilterInitialized();

        moveDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        damage = dmg;
        speed = spd;
        knockback = kb;
        pierceCount = Mathf.Max(1, pierce);
        bounceCount = Mathf.Max(0, bounce);
        remainingBounces = bounceCount;
        damageType = type;
        sourceOwner = owner;
        isCrit = crit;
        maxRangeCache = Mathf.Max(1f, maxRange);
        lifetime = spd > 0.01f ? (maxRangeCache / spd) : 2f;
        lifeTimer = 0f;
        lastObstacleBounceTime = -10f;
        hitTargetIds.Clear();
        isInitialized = true;

        if (col != null)
        {
            col.enabled = true;
            col.isTrigger = true;
        }

        // Xoay đạn theo hướng bắn ban đầu
        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void OnSpawnFromPool()
    {
        EnsureFilterInitialized();
        lifeTimer = 0f;
        isCrit = false;
        remainingBounces = bounceCount;
        lastObstacleBounceTime = -10f;
        hitTargetIds.Clear();
        isInitialized = true;
        if (col != null)
        {
            col.enabled = true;
        }
    }

    public void OnReturnToPool()
    {
        isInitialized = false;
        hitTargetIds.Clear();
        if (col != null)
        {
            col.enabled = false;
        }
        gameObject.SetActive(false);
    }

    private void DeactivateOrDestroy()
    {
        if (!isInitialized)
        {
            return;
        }

        isInitialized = false;
        if (ObjectPoolManager.Instance != null)
        {
            ObjectPoolManager.Instance.Return(gameObject);
        }
        else
        {
            OnReturnToPool();
        }
    }

    private void Update()
    {
        if (!isInitialized) return;

        // Đếm thời gian sống của đạn theo tầm bắn
        lifeTimer += Time.deltaTime;
        if (lifeTimer >= lifetime)
        {
            DeactivateOrDestroy();
            return;
        }

        // Di chuyển đạn
        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);

        // Xoay tròn khi bay (nếu bật)
        if (spinInFlight)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isInitialized || other == null)
        {
            return;
        }

        // Bỏ qua va chạm với Player hoặc các viên đạn đồng minh
        if (other.CompareTag("Player") || other.GetComponent<Projectile>() != null)
        {
            return;
        }

        // Kiểm tra đối tượng có thể nhận sát thương (Quái vật, Thùng, Boss...)
        IDamageable damageable = other.GetComponent<IDamageable>();
        if (damageable == null)
        {
            damageable = other.GetComponentInParent<IDamageable>();
        }

        if (damageable != null)
        {
            EnemyController enemyTarget = other.GetComponent<EnemyController>() ?? other.GetComponentInParent<EnemyController>();
            if (enemyTarget != null && enemyTarget.IsDead)
            {
                return;
            }

            int targetId = enemyTarget != null ? enemyTarget.gameObject.GetInstanceID() : other.gameObject.GetInstanceID();
            if (!hitTargetIds.Add(targetId))
            {
                return;
            }

            DamageInfo damageInfo = new DamageInfo(damage, damageType, knockback, moveDirection, sourceOwner, isCrit);
            damageable.TakeDamage(damageInfo);

            pierceCount--;
            if (pierceCount <= 0)
            {
                if (remainingBounces > 0 && TryBounceToNextEnemy())
                {
                    remainingBounces--;
                    return;
                }

                DeactivateOrDestroy();
            }
        }
        else if (!other.isTrigger && !other.CompareTag("Player") && !other.CompareTag("Pickup"))
        {
            if (remainingBounces > 0 && (Time.time - lastObstacleBounceTime) >= 0.06f)
            {
                BounceOffStaticObstacle(other);
                return;
            }

            // Trúng vật cản tĩnh (Cây cối / Đá / Tường)
            DeactivateOrDestroy();
        }
    }

    private bool TryBounceToNextEnemy()
    {
        EnsureFilterInitialized();

        int hitCount = Physics2D.OverlapCircle((Vector2)transform.position, bounceSearchRadius, enemyFilter, bounceBuffer);
        EnemyController best = null;
        float bestDistSqr = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D c = bounceBuffer[i];
            if (c == null) continue;

            EnemyController candidate = c.GetComponent<EnemyController>();
            if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (hitTargetIds.Contains(candidate.gameObject.GetInstanceID()))
            {
                continue;
            }

            float distSqr = ((Vector2)candidate.transform.position - (Vector2)transform.position).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                best = candidate;
            }
        }

        if (best == null)
        {
            return false;
        }

        Vector2 nextDir = ((Vector2)best.transform.position - (Vector2)transform.position);
        if (nextDir.sqrMagnitude > 0.0001f)
        {
            moveDirection = nextDir.normalized;
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        pierceCount = 1;
        lifeTimer = 0f;
        lifetime = speed > 0.01f ? (maxRangeCache / speed) : 2f;
        return true;
    }

    private void BounceOffStaticObstacle(Collider2D obstacle)
    {
        remainingBounces--;
        lastObstacleBounceTime = Time.time;

        Vector2 normal = -moveDirection;
        RaycastHit2D hit = Physics2D.Raycast((Vector2)transform.position - moveDirection * 0.25f, moveDirection, 0.8f);
        if (hit.collider == obstacle && hit.normal.sqrMagnitude > 0.0001f)
        {
            normal = hit.normal.normalized;
        }

        Vector2 reflected = Vector2.Reflect(moveDirection, normal);
        if (reflected.sqrMagnitude > 0.0001f)
        {
            moveDirection = reflected.normalized;
            transform.position += (Vector3)(moveDirection * 0.08f);
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void EnsureFilterInitialized()
    {
        if (isFilterInitialized)
        {
            return;
        }

        enemyFilter = new ContactFilter2D();
        enemyFilter.useTriggers = true;
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer != -1)
        {
            enemyFilter.useLayerMask = true;
            enemyFilter.layerMask = 1 << enemyLayer;
        }
        else
        {
            enemyFilter.useLayerMask = false;
        }

        isFilterInitialized = true;
    }
}
