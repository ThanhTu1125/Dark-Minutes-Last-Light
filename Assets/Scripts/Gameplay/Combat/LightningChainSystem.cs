using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hệ thống Sét Lan Zero-GC:
/// Dùng Physics2D.OverlapCircle(..., ContactFilter2D, Collider2D[]) chuẩn Unity 6
/// và LightningArcVFX qua ObjectPoolManager.
/// </summary>
public class LightningChainSystem : MonoBehaviour
{
    public static LightningChainSystem Instance { get; private set; }

    [Header("Tham chiếu Hệ thống")]
    [SerializeField] private StatusEffectConfigSO config;
    [SerializeField] private ObjectPoolManager poolManager;
    [SerializeField] private GameObject lightningArcPrefab;

    private readonly Collider2D[] overlapBuffer = new Collider2D[32];
    private readonly HashSet<int> visitedEnemyIds = new HashSet<int>();
    private ContactFilter2D enemyFilter;
    private bool isFilterInitialized;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureFilterInitialized();
        ResolveReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public int TriggerChain(
        GameObject source,
        EnemyController initialTarget,
        float baseDamage,
        int maxBounces,
        float searchRadiusOverride = 0f,
        Vector3? originOverride = null)
    {
        EnsureFilterInitialized();
        ResolveReferences();

        if (maxBounces <= 0 || baseDamage <= 0f)
        {
            return 0;
        }

        Vector3 currentPos;
        if (initialTarget != null)
        {
            currentPos = initialTarget.transform.position;
        }
        else if (originOverride.HasValue)
        {
            currentPos = originOverride.Value;
        }
        else
        {
            return 0;
        }

        visitedEnemyIds.Clear();
        if (initialTarget != null)
        {
            visitedEnemyIds.Add(initialTarget.GetInstanceID());
        }

        float searchRadius = searchRadiusOverride > 0f
            ? searchRadiusOverride
            : (config != null ? config.chainRadius : 5.5f);
        float dmgRatio = config != null ? config.chainDamageRatio : 0.70f;
        float arcDuration = config != null ? config.chainArcDuration : 0.14f;
        Color arcColor = config != null ? config.chainArcColor : new Color(0.55f, 0.92f, 1f, 1f);

        float chainDamage = Mathf.Max(1f, baseDamage * dmgRatio);
        int bouncesDone = 0;

        for (int step = 0; step < maxBounces; step++)
        {
            EnemyController nextTarget = FindNearestUnvisitedEnemy(currentPos, searchRadius);
            if (nextTarget == null)
            {
                break;
            }

            visitedEnemyIds.Add(nextTarget.GetInstanceID());
            Vector3 nextPos = nextTarget.transform.position;

            SpawnArcVFX(currentPos, nextPos, arcColor, arcDuration);
            nextTarget.TakeDamage(new DamageInfo(chainDamage, DamageType.Lightning, 0f, Vector2.zero, source, false, false));

            currentPos = nextPos;
            bouncesDone++;
        }

        return bouncesDone;
    }

    private EnemyController FindNearestUnvisitedEnemy(Vector3 origin, float radius)
    {
        int hitCount = Physics2D.OverlapCircle((Vector2)origin, radius, enemyFilter, overlapBuffer);
        EnemyController best = null;
        float bestDistSqr = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null) continue;

            EnemyController candidate = col.GetComponent<EnemyController>();
            if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (visitedEnemyIds.Contains(candidate.GetInstanceID()))
            {
                continue;
            }

            float distSqr = ((Vector2)candidate.transform.position - (Vector2)origin).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                best = candidate;
            }
        }

        return best;
    }

    private void SpawnArcVFX(Vector3 startPos, Vector3 endPos, Color color, float duration)
    {
        if (lightningArcPrefab == null)
        {
            return;
        }

        GameObject go = poolManager != null
            ? poolManager.Spawn(lightningArcPrefab, startPos, Quaternion.identity)
            : Instantiate(lightningArcPrefab, startPos, Quaternion.identity);

        if (go == null)
        {
            return;
        }

        LightningArcVFX arc = go.GetComponent<LightningArcVFX>();
        if (arc != null)
        {
            arc.Initialize(startPos, endPos, color, duration);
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

    private void ResolveReferences()
    {
        if (poolManager == null)
        {
            poolManager = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance
                : FindFirstObjectByType<ObjectPoolManager>();
        }
    }
}
