using System;

/// <summary>
/// Event Bus trung tâm tách rời logic vũ khí/đạn khỏi các kỹ năng nguyên tố, Synergy và hiệu ứng dây chuyền.
/// Dùng readonly struct context để đảm bảo Zero-Allocation trong vòng lặp chiến đấu.
/// </summary>
public static class CombatEventBus
{
    public static event Action<WeaponEventContext> OnShoot;
    public static event Action<HitEventContext> OnHit;
    public static event Action<KillEventContext> OnKill;
    public static event Action<WeaponEventContext> OnReload;
    public static event Action<PlayerDamageEventContext> OnTakeDamage;
    public static event Action<PlayerHealEventContext> OnHeal;

    public static void RaiseShoot(in WeaponEventContext context) => OnShoot?.Invoke(context);
    public static void RaiseHit(in HitEventContext context) => OnHit?.Invoke(context);
    public static void RaiseKill(in KillEventContext context) => OnKill?.Invoke(context);
    public static void RaiseReload(in WeaponEventContext context) => OnReload?.Invoke(context);
    public static void RaiseTakeDamage(in PlayerDamageEventContext context) => OnTakeDamage?.Invoke(context);
    public static void RaiseHeal(in PlayerHealEventContext context) => OnHeal?.Invoke(context);

    public static void ClearAllListeners()
    {
        OnShoot = null;
        OnHit = null;
        OnKill = null;
        OnReload = null;
        OnTakeDamage = null;
        OnHeal = null;
    }
}
