using UnityEngine;

/// <summary>
/// Quản lý 3 trạng thái bất lợi Zero-GC trên EnemyController: Burn, Freeze (+ Shatter), Curse.
/// Chạy bằng timer thuần trong Tick(float deltaTime), tương thích ObjectPoolManager & EditMode Tests.
/// </summary>
[RequireComponent(typeof(EnemyController))]
public class StatusEffectController : MonoBehaviour
{
    private const string ShatterLabel = "SHATTER!";
    private const string CurseLabel = "CURSE!";

    private static readonly Collider2D[] aoeBuffer = new Collider2D[32];

    [Header("Cấu hình Trạng thái")]
    [SerializeField] private StatusEffectConfigSO config;

    private EnemyController enemy;
    private GolemSpriteAnimator golemAnimator;
    private Animator legacyAnimator;
    private Rigidbody2D rb;
    private ContactFilter2D enemyFilter;
    private bool isInitialized;

    // Burn state
    private bool isBurning;
    private int burnStacks;
    private float burnRemaining;
    private float burnTickTimer;
    private float burnDamagePerTick;
    private GameObject burnSource;

    // Freeze + Shatter state
    private bool isFrozen;
    private float freezeRemaining;
    private float freezeImmunityTimer;
    private float freezeDamageAccumulated;
    private float shatterBonusMultiplier = 1f;
    private bool isTriggeringShatter;

    // Curse state
    private bool isCursed;
    private float curseRemaining;
    private float curseDetonationDamage;
    private GameObject curseSource;

    public bool IsBurning => isBurning;
    public int BurnStacks => burnStacks;
    public bool IsFrozen => isFrozen;
    public float FreezeImmunityRemaining => freezeImmunityTimer;
    public bool IsCursed => isCursed;
    public float CurseRemaining => curseRemaining;
    public StatusEffectConfigSO Config => config;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f)
        {
            return;
        }

        Tick(Time.deltaTime);
    }

    public void SetConfig(StatusEffectConfigSO statusConfig)
    {
        config = statusConfig;
    }

    public void Tick(float deltaTime)
    {
        EnsureInitialized();

        if (deltaTime <= 0f || enemy == null || enemy.IsDead)
        {
            return;
        }

        if (freezeImmunityTimer > 0f)
        {
            freezeImmunityTimer = Mathf.Max(0f, freezeImmunityTimer - deltaTime);
        }

        if (isBurning)
        {
            TickBurn(deltaTime);
            if (enemy.IsDead)
            {
                return;
            }
        }

        if (isFrozen)
        {
            TickFreeze(deltaTime);
        }

        if (isCursed)
        {
            TickCurse(deltaTime);
        }
    }

    public void ApplyBurn(GameObject source, float tickDamagePerStack, float durationOverride = 0f)
    {
        EnsureInitialized();
        if (enemy == null || enemy.IsDead)
        {
            return;
        }

        int maxStacks = config != null ? Mathf.Max(1, config.burnMaxStacks) : 5;
        float duration = durationOverride > 0f
            ? durationOverride
            : (config != null ? config.burnDuration : 3.0f);
        float fallbackDmg = config != null ? config.burnBaseTickDamage : 4f;
        float perStackDmg = tickDamagePerStack > 0f ? tickDamagePerStack : fallbackDmg;

        if (!isBurning)
        {
            isBurning = true;
            burnStacks = 1;
            burnTickTimer = 0f;
            burnDamagePerTick = perStackDmg;
        }
        else
        {
            burnStacks = Mathf.Min(maxStacks, burnStacks + 1);
            burnDamagePerTick = Mathf.Max(burnDamagePerTick, perStackDmg);
        }

        burnRemaining = Mathf.Max(burnRemaining, duration);
        burnSource = source;
        UpdateVisualTint();
    }

    public bool ApplyFreeze(GameObject source, float durationOverride = 0f, float shatterBonusMult = 1f)
    {
        EnsureInitialized();
        if (enemy == null || enemy.IsDead || isFrozen || freezeImmunityTimer > 0f)
        {
            return false;
        }

        float baseDuration = durationOverride > 0f
            ? durationOverride
            : (config != null ? config.freezeDuration : 2.0f);
        float bossMult = config != null ? Mathf.Clamp(config.bossFreezeDurationMultiplier, 0.1f, 1f) : 0.45f;
        float finalDuration = (enemy.IsBoss || enemy.IsElite) ? baseDuration * bossMult : baseDuration;

        isFrozen = true;
        freezeRemaining = Mathf.Max(0.15f, finalDuration);
        freezeDamageAccumulated = 0f;
        shatterBonusMultiplier = Mathf.Max(0.5f, shatterBonusMult);

        enemy.StatusSpeedMultiplier = 0f;
        if (golemAnimator != null)
        {
            golemAnimator.IsAnimationPaused = true;
        }
        if (legacyAnimator != null)
        {
            legacyAnimator.speed = 0f;
        }
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        UpdateVisualTint();
        return true;
    }

    public void NotifyDamageTaken(float damageAmount, GameObject source, DamageType damageType)
    {
        EnsureInitialized();
        if (!isFrozen || isTriggeringShatter || damageType == DamageType.Frost || enemy == null || enemy.IsDead)
        {
            return;
        }

        freezeDamageAccumulated += Mathf.Max(0f, damageAmount);

        float ratio = config != null ? config.shatterDamageThresholdRatio : 0.20f;
        float minThreshold = config != null ? config.shatterMinThresholdDamage : 15f;
        float threshold = Mathf.Max(minThreshold, enemy.MaxHealth * ratio);

        if (freezeDamageAccumulated >= threshold)
        {
            TriggerShatter(source);
        }
    }

    public bool ApplyCurse(GameObject source, float detonationDamage, float delayOverride = 0f)
    {
        EnsureInitialized();
        if (enemy == null || enemy.IsDead)
        {
            return false;
        }

        float fallbackDmg = config != null ? config.curseBaseDamage : 35f;
        float resolvedDamage = detonationDamage > 0f ? detonationDamage : fallbackDmg;

        if (isCursed)
        {
            curseDetonationDamage = Mathf.Max(curseDetonationDamage, resolvedDamage);
            if (source != null) curseSource = source;
            return false;
        }

        float delay = delayOverride > 0f
            ? delayOverride
            : (config != null ? config.curseDelay : 0.85f);

        isCursed = true;
        curseRemaining = Mathf.Max(0.1f, delay);
        curseDetonationDamage = resolvedDamage;
        curseSource = source;
        UpdateVisualTint();
        return true;
    }

    public void ResetAllStatuses()
    {
        EnsureInitialized();

        isBurning = false;
        burnStacks = 0;
        burnRemaining = 0f;
        burnTickTimer = 0f;
        burnDamagePerTick = 0f;
        burnSource = null;

        isFrozen = false;
        freezeRemaining = 0f;
        freezeImmunityTimer = 0f;
        freezeDamageAccumulated = 0f;
        shatterBonusMultiplier = 1f;
        isTriggeringShatter = false;

        isCursed = false;
        curseRemaining = 0f;
        curseDetonationDamage = 0f;
        curseSource = null;

        if (enemy != null)
        {
            enemy.StatusSpeedMultiplier = 1f;
            enemy.StatusTint = Color.white;
            enemy.RefreshVisualColor();
        }

        if (golemAnimator != null)
        {
            golemAnimator.IsAnimationPaused = false;
        }

        if (legacyAnimator != null)
        {
            legacyAnimator.speed = 1f;
        }
    }

    private void TickBurn(float deltaTime)
    {
        burnRemaining -= deltaTime;
        burnTickTimer += deltaTime;

        float interval = config != null ? Mathf.Max(0.1f, config.burnTickInterval) : 0.5f;
        while (burnTickTimer >= interval && !enemy.IsDead)
        {
            burnTickTimer -= interval;
            float dmg = Mathf.Max(1f, burnDamagePerTick * Mathf.Max(1, burnStacks));
            enemy.TakeDamage(new DamageInfo(dmg, DamageType.Fire, 0f, Vector2.zero, burnSource, false, false));
        }

        if (burnRemaining <= 0f && !enemy.IsDead)
        {
            isBurning = false;
            burnStacks = 0;
            burnRemaining = 0f;
            burnTickTimer = 0f;
            burnDamagePerTick = 0f;
            burnSource = null;
            UpdateVisualTint();
        }
    }

    private void TickFreeze(float deltaTime)
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        freezeRemaining -= deltaTime;
        if (freezeRemaining <= 0f)
        {
            EndFreeze(applyImmunity: true);
        }
    }

    private void TickCurse(float deltaTime)
    {
        curseRemaining -= deltaTime;
        if (curseRemaining <= 0f)
        {
            DetonateCurse();
        }
    }

    private void EndFreeze(bool applyImmunity)
    {
        isFrozen = false;
        freezeRemaining = 0f;
        freezeDamageAccumulated = 0f;
        shatterBonusMultiplier = 1f;

        if (applyImmunity && enemy != null)
        {
            float normalImm = config != null ? config.freezeImmunityDuration : 0.5f;
            float bossImm = config != null ? config.eliteBossFreezeImmunityDuration : 2.5f;
            freezeImmunityTimer = (enemy.IsBoss || enemy.IsElite) ? bossImm : normalImm;
        }

        if (enemy != null)
        {
            enemy.StatusSpeedMultiplier = 1f;
        }

        if (golemAnimator != null)
        {
            golemAnimator.IsAnimationPaused = false;
        }

        if (legacyAnimator != null)
        {
            legacyAnimator.speed = 1f;
        }

        UpdateVisualTint();
    }

    private void TriggerShatter(GameObject source)
    {
        isTriggeringShatter = true;
        try
        {
            float bonusMult = shatterBonusMultiplier;
            EndFreeze(applyImmunity: true);

            float hpPct = enemy.IsBoss
                ? (config != null ? config.bossShatterMaxHpPercent : 0.06f)
                : (config != null ? config.shatterMaxHpPercent : 0.20f);
            float shatterDmg = Mathf.Max(5f, enemy.MaxHealth * hpPct * bonusMult);

            if (DamageTextManager.Instance != null)
            {
                Color txtColor = config != null ? config.shatterTextColor : new Color(0.45f, 0.92f, 1f, 1f);
                DamageTextManager.Instance.ShowStatusText(transform.position + Vector3.up * 0.25f, ShatterLabel, txtColor, 1.2f);
            }

            enemy.TakeDamage(new DamageInfo(shatterDmg, DamageType.Frost, 0f, Vector2.zero, source, false, false));

            float aoeRadius = config != null ? config.shatterAoERadius : 2.2f;
            float aoeMult = config != null ? config.shatterAoEDamageMultiplier : 0.50f;
            if (aoeRadius > 0.1f && aoeMult > 0f)
            {
                float aoeDmg = Mathf.Max(1f, shatterDmg * aoeMult);
                int hitCount = Physics2D.OverlapCircle((Vector2)transform.position, aoeRadius, enemyFilter, aoeBuffer);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider2D col = aoeBuffer[i];
                    if (col == null) continue;

                    EnemyController other = col.GetComponent<EnemyController>();
                    if (other == null || other == enemy || other.IsDead) continue;

                    other.TakeDamage(new DamageInfo(aoeDmg, DamageType.Frost, 0f, Vector2.zero, source, false, false));
                }
            }
        }
        finally
        {
            isTriggeringShatter = false;
        }
    }

    private void DetonateCurse()
    {
        float dmg = Mathf.Max(1f, curseDetonationDamage);
        GameObject src = curseSource;

        isCursed = false;
        curseRemaining = 0f;
        curseDetonationDamage = 0f;
        curseSource = null;
        UpdateVisualTint();

        if (DamageTextManager.Instance != null)
        {
            Color txtColor = config != null ? config.curseTextColor : new Color(0.85f, 0.42f, 1f, 1f);
            DamageTextManager.Instance.ShowStatusText(transform.position + Vector3.up * 0.25f, CurseLabel, txtColor, 1.2f);
        }

        if (enemy != null && !enemy.IsDead)
        {
            enemy.TakeDamage(new DamageInfo(dmg, DamageType.Curse, 0f, Vector2.zero, src, false, false));
        }
    }

    private void UpdateVisualTint()
    {
        if (enemy == null)
        {
            return;
        }

        Color targetTint = Color.white;
        if (isFrozen)
        {
            targetTint = config != null ? config.freezeTint : new Color(0.55f, 0.90f, 1f, 1f);
        }
        else if (isCursed)
        {
            targetTint = config != null ? config.curseTint : new Color(0.80f, 0.48f, 1f, 1f);
        }
        else if (isBurning)
        {
            targetTint = config != null ? config.burnTint : new Color(1f, 0.58f, 0.32f, 1f);
        }

        enemy.StatusTint = targetTint;
        enemy.RefreshVisualColor();
    }

    private void EnsureInitialized()
    {
        if (isInitialized)
        {
            return;
        }

        enemy = GetComponent<EnemyController>();
        golemAnimator = GetComponent<GolemSpriteAnimator>();
        legacyAnimator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();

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

        isInitialized = true;
    }
}
