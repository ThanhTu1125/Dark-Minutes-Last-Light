using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Điều phối kích hoạt Burn / Freeze+Shatter / Curse / Lightning Chain khi đạn trúng đích (CombatEventBus.OnHit)
/// và hiệu ứng lan/nổ khi hạ quái (CombatEventBus.OnKill).
/// Subscribe/Unsubscribe đối xứng ở OnEnable/OnDisable để chống rò rỉ listener.
/// </summary>
public class ElementalCombatSystem : MonoBehaviour
{
    public static ElementalCombatSystem Instance { get; private set; }

    [Header("Tham chiếu Hệ thống")]
    [SerializeField] private StatusEffectConfigSO config;
    [SerializeField] private UpgradeSystem upgradeSystem;
    [SerializeField] private PlayerStatsContainer statsContainer;
    [SerializeField] private LightningChainSystem lightningChainSystem;

    [Header("Debug (Phím F6)")]
    [SerializeField] private bool enableDebugHotkeys = true;
    [SerializeField] private bool debugForceAllElements = false;

    private readonly Collider2D[] killOverlapBuffer = new Collider2D[24];
    private ContactFilter2D enemyFilter;
    private bool isFilterInitialized;
    private bool isSubscribed;

    public bool DebugForceAllElements => debugForceAllElements;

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

    private void OnEnable()
    {
        EnsureFilterInitialized();
        ResolveReferences();
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!enableDebugHotkeys || Keyboard.current == null)
        {
            return;
        }

        // Phím F6: Bật/tắt kích hoạt đồng thời Burn + Freeze + Curse + Sét lan (tránh trùng F7-F10)
        if (Keyboard.current.f6Key.wasPressedThisFrame)
        {
            debugForceAllElements = !debugForceAllElements;
            Debug.Log($"[ElementalCombatSystem] (Phím F6) Debug Force All Elements = {(debugForceAllElements ? "BẬT" : "TẮT")}");

            HUDController hud = FindFirstObjectByType<HUDController>();
            if (hud != null)
            {
                hud.ShowAnnouncement(
                    debugForceAllElements ? "DEBUG A4: BẬT TẤT CẢ HIỆU ỨNG NGUYÊN TỐ (F6)" : "DEBUG A4: TẮT CHẾ ĐỘ TEST NGUYÊN TỐ",
                    new Color(0.45f, 0.92f, 1f, 1f),
                    2.5f
                );
            }
        }
    }

    public void SetDebugForceAllElements(bool enabled)
    {
        debugForceAllElements = enabled;
    }

    private void HandleHit(HitEventContext ctx)
    {
        if (!ctx.IsProjectileHit || ctx.Target == null)
        {
            return;
        }

        EnemyController enemy = ctx.Target.GetComponent<EnemyController>();
        if (enemy == null || enemy.IsDead)
        {
            return;
        }

        StatusEffectController status = enemy.StatusEffects != null
            ? enemy.StatusEffects
            : ctx.Target.GetComponent<StatusEffectController>();

        ResolveReferences();

        int fireRank = GetTagRankSafe(UpgradeTag.Fire);
        int frostRank = GetTagRankSafe(UpgradeTag.Frost);
        int lightningRank = GetTagRankSafe(UpgradeTag.Lightning);
        int curseRank = GetTagRankSafe(UpgradeTag.Curse);

        bool hasShatterCore = HasUpgradeSafe("frost_shatter_core");
        bool hasPlasmaSynergy = HasUpgradeSafe("syn_plasma_overload");
        bool hasThermalSynergy = HasUpgradeSafe("syn_thermal_shock");

        if (status != null)
        {
            // 1. Burn (Fire)
            if (debugForceAllElements || fireRank > 0)
            {
                int effectiveRank = Mathf.Max(1, fireRank);
                float baseTick = config != null ? config.burnBaseTickDamage : 4f;
                float tickDmg = baseTick * (1f + 0.35f * (effectiveRank - 1));
                status.ApplyBurn(ctx.Source, tickDmg);
            }

            // 2. Freeze + Shatter (Frost)
            if (debugForceAllElements || frostRank > 0)
            {
                int effectiveRank = Mathf.Max(1, frostRank);
                float chance = debugForceAllElements ? 1f : Mathf.Clamp01(0.35f + 0.15f * (effectiveRank - 1));
                if (Random.value <= chance)
                {
                    float shatterBonus = 1f + (hasShatterCore ? 0.35f : 0f) + (hasThermalSynergy ? 0.25f : 0f);
                    status.ApplyFreeze(ctx.Source, 0f, shatterBonus);
                }
            }

            // 3. Curse
            if (debugForceAllElements || curseRank > 0)
            {
                int effectiveRank = Mathf.Max(1, curseRank);
                float baseCurse = config != null ? config.curseBaseDamage : 35f;
                float weaponRatio = config != null ? config.curseWeaponDamageRatio : 1.5f;
                float weaponDmg = statsContainer != null ? statsContainer.GetValue(StatType.Damage) : ctx.DamageAmount;
                float curseDmg = (baseCurse + weaponDmg * weaponRatio) * (1f + 0.30f * (effectiveRank - 1));
                status.ApplyCurse(ctx.Source, curseDmg);
            }
        }

        // 4. Lightning Chain
        if (lightningChainSystem != null && (debugForceAllElements || lightningRank > 0))
        {
            int effectiveRank = Mathf.Max(1, lightningRank);
            float chance = debugForceAllElements ? 1f : Mathf.Clamp01(0.35f + 0.15f * (effectiveRank - 1));
            if (Random.value <= chance)
            {
                int baseBounces = config != null ? config.chainBaseBounces : 2;
                int totalBounces = baseBounces + (effectiveRank - 1) + (hasPlasmaSynergy ? 2 : 0);
                lightningChainSystem.TriggerChain(ctx.Source, enemy, ctx.DamageAmount, totalBounces);
            }
        }
    }

    private void HandleKill(KillEventContext ctx)
    {
        if (ctx.Target == null)
        {
            return;
        }

        ResolveReferences();

        StatusEffectController status = ctx.Target.GetComponent<StatusEffectController>();
        if (status == null)
        {
            return;
        }

        int fireRank = GetTagRankSafe(UpgradeTag.Fire);
        bool hasThermalSynergy = HasUpgradeSafe("syn_thermal_shock");
        bool hasThunderSynergy = HasUpgradeSafe("syn_thunder_blizzard");

        // Lan Burn khi hạ quái đang cháy
        if (status.IsBurning && (debugForceAllElements || fireRank >= 2 || hasThermalSynergy))
        {
            float baseTick = config != null ? config.burnBaseTickDamage : 4f;
            float tickDmg = baseTick * (1f + 0.35f * Mathf.Max(0, fireRank - 1));
            int hitCount = Physics2D.OverlapCircle((Vector2)ctx.Position, 2.5f, enemyFilter, killOverlapBuffer);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = killOverlapBuffer[i];
                if (col == null || col.gameObject == ctx.Target) continue;

                EnemyController other = col.GetComponent<EnemyController>();
                if (other == null || other.IsDead) continue;

                StatusEffectController otherStatus = other.StatusEffects != null
                    ? other.StatusEffects
                    : col.GetComponent<StatusEffectController>();
                if (otherStatus != null)
                {
                    otherStatus.ApplyBurn(ctx.Killer, tickDmg);
                }
            }
        }

        // Bắn sét phụ khi hạ quái đang đóng băng
        if (status.IsFrozen && lightningChainSystem != null && (debugForceAllElements || hasThunderSynergy))
        {
            float baseDmg = statsContainer != null ? statsContainer.GetValue(StatType.Damage) : 12f;
            lightningChainSystem.TriggerChain(ctx.Killer, null, baseDmg, 2, 0f, ctx.Position);
        }
    }

    private int GetTagRankSafe(UpgradeTag tag)
    {
        return upgradeSystem != null ? upgradeSystem.GetTagRank(tag) : 0;
    }

    private bool HasUpgradeSafe(string upgradeId)
    {
        return upgradeSystem != null && upgradeSystem.HasUpgrade(upgradeId);
    }

    private void SubscribeEvents()
    {
        if (isSubscribed)
        {
            return;
        }

        CombatEventBus.OnHit += HandleHit;
        CombatEventBus.OnKill += HandleKill;
        isSubscribed = true;
    }

    private void UnsubscribeEvents()
    {
        if (!isSubscribed)
        {
            return;
        }

        CombatEventBus.OnHit -= HandleHit;
        CombatEventBus.OnKill -= HandleKill;
        isSubscribed = false;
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
        if (upgradeSystem == null)
        {
            upgradeSystem = UpgradeSystem.Instance != null ? UpgradeSystem.Instance : FindFirstObjectByType<UpgradeSystem>();
        }

        if (statsContainer == null)
        {
            statsContainer = PlayerStatsContainer.Instance != null ? PlayerStatsContainer.Instance : FindFirstObjectByType<PlayerStatsContainer>();
        }

        if (lightningChainSystem == null)
        {
            lightningChainSystem = LightningChainSystem.Instance != null ? LightningChainSystem.Instance : FindFirstObjectByType<LightningChainSystem>();
        }
    }
}
