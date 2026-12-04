using UnityEngine;

public readonly struct WeaponEventContext
{
    public readonly GameObject Owner;
    public readonly Vector3 FirePosition;
    public readonly Vector2 AimDirection;
    public readonly int CurrentAmmo;
    public readonly int MaxAmmo;

    public WeaponEventContext(GameObject owner, Vector3 firePosition, Vector2 aimDirection, int currentAmmo, int maxAmmo)
    {
        Owner = owner;
        FirePosition = firePosition;
        AimDirection = aimDirection;
        CurrentAmmo = currentAmmo;
        MaxAmmo = maxAmmo;
    }
}

public readonly struct HitEventContext
{
    public readonly GameObject Source;
    public readonly GameObject Target;
    public readonly Vector3 HitPosition;
    public readonly float DamageAmount;
    public readonly DamageType DamageType;
    public readonly bool IsCrit;
    public readonly bool IsProjectileHit;

    public HitEventContext(
        GameObject source,
        GameObject target,
        Vector3 hitPosition,
        float damageAmount,
        DamageType damageType,
        bool isCrit,
        bool isProjectileHit = true)
    {
        Source = source;
        Target = target;
        HitPosition = hitPosition;
        DamageAmount = damageAmount;
        DamageType = damageType;
        IsCrit = isCrit;
        IsProjectileHit = isProjectileHit;
    }
}

public readonly struct KillEventContext
{
    public readonly GameObject Killer;
    public readonly GameObject Target;
    public readonly Vector3 Position;
    public readonly int ExpReward;
    public readonly bool IsElite;
    public readonly bool IsBoss;

    public KillEventContext(
        GameObject killer,
        GameObject target,
        Vector3 position,
        int expReward,
        bool isElite = false,
        bool isBoss = false)
    {
        Killer = killer;
        Target = target;
        Position = position;
        ExpReward = expReward;
        IsElite = isElite;
        IsBoss = isBoss;
    }
}

public readonly struct PlayerDamageEventContext
{
    public readonly GameObject Player;
    public readonly GameObject Source;
    public readonly float DamageAmount;
    public readonly float CurrentHealth;
    public readonly float MaxHealth;

    public PlayerDamageEventContext(
        GameObject player,
        GameObject source,
        float damageAmount,
        float currentHealth,
        float maxHealth)
    {
        Player = player;
        Source = source;
        DamageAmount = damageAmount;
        CurrentHealth = currentHealth;
        MaxHealth = maxHealth;
    }
}

public readonly struct PlayerHealEventContext
{
    public readonly GameObject Player;
    public readonly float HealAmount;
    public readonly float CurrentHealth;
    public readonly float MaxHealth;

    public PlayerHealEventContext(
        GameObject player,
        float healAmount,
        float currentHealth,
        float maxHealth)
    {
        Player = player;
        HealAmount = healAmount;
        CurrentHealth = currentHealth;
        MaxHealth = maxHealth;
    }
}
