using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Công cụ kiểm thử Chặng A1:
/// - Ghi log các sự kiện phát qua CombatEventBus (khi bật enableEventLogs).
/// - Phím F8: In toàn bộ bảng chỉ số hiện tại từ PlayerStatsContainer.
/// - Phím F9: Bật/tắt buff thử nghiệm (+50% Damage, +100% CritChance, +35% FireRate) để kiểm chứng StatModifier & Crit vàng.
/// </summary>
public class CombatEventDebugMonitor : MonoBehaviour
{
    [Header("Cấu hình Debug Chặng A1")]
    [SerializeField] private bool enableEventLogs = true;
    [SerializeField] private bool enableTestHotkeys = true;

    private readonly object testBuffSource = new object();
    private bool isTestBuffActive;

    private void OnEnable()
    {
        CombatEventBus.OnShoot += HandleShoot;
        CombatEventBus.OnHit += HandleHit;
        CombatEventBus.OnKill += HandleKill;
        CombatEventBus.OnReload += HandleReload;
        CombatEventBus.OnTakeDamage += HandleTakeDamage;
        CombatEventBus.OnHeal += HandleHeal;
    }

    private void OnDisable()
    {
        CombatEventBus.OnShoot -= HandleShoot;
        CombatEventBus.OnHit -= HandleHit;
        CombatEventBus.OnKill -= HandleKill;
        CombatEventBus.OnReload -= HandleReload;
        CombatEventBus.OnTakeDamage -= HandleTakeDamage;
        CombatEventBus.OnHeal -= HandleHeal;
    }

    private void Update()
    {
        if (!enableTestHotkeys) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f8Key.wasPressedThisFrame && PlayerStatsContainer.Instance != null)
        {
            Debug.Log(PlayerStatsContainer.Instance.BuildDebugSummary());
        }

        if (kb.f9Key.wasPressedThisFrame && PlayerStatsContainer.Instance != null)
        {
            ToggleTestBuff();
        }
    }

    private void ToggleTestBuff()
    {
        PlayerStatsContainer stats = PlayerStatsContainer.Instance;
        if (stats == null) return;

        if (!isTestBuffActive)
        {
            stats.AddModifier(StatType.Damage, new StatModifier(0.5f, StatModType.PercentAdd, testBuffSource));
            stats.AddModifier(StatType.CritChance, new StatModifier(1.0f, StatModType.Flat, testBuffSource));
            stats.AddModifier(StatType.FireRate, new StatModifier(0.35f, StatModType.PercentAdd, testBuffSource));
            stats.AddModifier(StatType.PickupRadius, new StatModifier(3.0f, StatModType.Flat, testBuffSource));
            isTestBuffActive = true;
            Debug.Log("[CombatEventDebugMonitor] BẬT Test Buff (+50% Damage, +100% CritChance, +35% FireRate, +3 PickupRadius).\n" + stats.BuildDebugSummary());
        }
        else
        {
            int removed = stats.RemoveAllModifiersFromSource(testBuffSource);
            isTestBuffActive = false;
            Debug.Log($"[CombatEventDebugMonitor] TẮT Test Buff (đã gỡ {removed} modifiers).\n" + stats.BuildDebugSummary());
        }
    }

    private void HandleShoot(WeaponEventContext ctx)
    {
        if (!enableEventLogs) return;
        Debug.Log($"[CombatEventBus] OnShoot | Owner={(ctx.Owner != null ? ctx.Owner.name : "null")} | Dir={ctx.AimDirection}");
    }

    private void HandleHit(HitEventContext ctx)
    {
        if (!enableEventLogs) return;
        Debug.Log($"[CombatEventBus] OnHit | Target={(ctx.Target != null ? ctx.Target.name : "null")} | Dmg={ctx.DamageAmount:0.##} | Type={ctx.DamageType} | Crit={ctx.IsCrit}");
    }

    private void HandleKill(KillEventContext ctx)
    {
        if (!enableEventLogs) return;
        Debug.Log($"[CombatEventBus] OnKill | Target={(ctx.Target != null ? ctx.Target.name : "null")} | EXP={ctx.ExpReward} | Elite={ctx.IsElite}");
    }

    private void HandleReload(WeaponEventContext ctx)
    {
        if (!enableEventLogs) return;
        Debug.Log($"[CombatEventBus] OnReload | Ammo={ctx.CurrentAmmo}/{ctx.MaxAmmo}");
    }

    private void HandleTakeDamage(PlayerDamageEventContext ctx)
    {
        if (!enableEventLogs) return;
        Debug.Log($"[CombatEventBus] OnTakeDamage | Lost={ctx.DamageAmount:0.##} | HP={ctx.CurrentHealth:0.##}/{ctx.MaxHealth:0.##}");
    }

    private void HandleHeal(PlayerHealEventContext ctx)
    {
        if (!enableEventLogs) return;
        Debug.Log($"[CombatEventBus] OnHeal | Healed={ctx.HealAmount:0.##} | HP={ctx.CurrentHealth:0.##}/{ctx.MaxHealth:0.##}");
    }
}
