using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Quản lý tập trung toàn bộ chỉ số động (CharacterStat) của Player và Vũ khí đang trang bị.
/// Quy ước: FireRate & ReloadSpeed là hệ số nhân tốc độ (Base = 1.0f -> interval = baseInterval / FireRate).
/// </summary>
public class PlayerStatsContainer : MonoBehaviour
{
    public static PlayerStatsContainer Instance { get; private set; }

    [Header("Tham chiếu tự tìm trên cùng GameObject")]
    [SerializeField] private PlayerStatus playerStatus;
    [SerializeField] private WeaponController weaponController;

    [Header("Chỉ số nền mặc định")]
    [SerializeField] private float defaultCritChance = 0.05f;
    [SerializeField] private float defaultCritDamage = 1.5f;
    [SerializeField] private float defaultPickupRadius = 2.8f;
    [SerializeField] private float defaultMaxAmmo = 12f;

    private readonly Dictionary<StatType, CharacterStat> stats = new Dictionary<StatType, CharacterStat>();
    private bool isInitialized;
    private bool hasSyncedPlayerBase;

    public event Action<StatType, float> OnStatChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        ResolveComponents();
        EnsureStatsCreated();
        SyncPlayerBaseStatsOnce();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void EnsureStatsCreated()
    {
        if (isInitialized) return;

        CreateStat(StatType.MaxHP, 3f, 1f, 999f);
        CreateStat(StatType.MoveSpeed, 3.8f, 1f, 40f);
        CreateStat(StatType.Damage, 10f, 1f, 99999f);
        CreateStat(StatType.FireRate, 1f, 0.1f, 10f);
        CreateStat(StatType.ReloadSpeed, 1f, 0.2f, 6f);
        CreateStat(StatType.CritChance, defaultCritChance, 0f, 1f);
        CreateStat(StatType.CritDamage, defaultCritDamage, 1f, 10f);
        CreateStat(StatType.PickupRadius, defaultPickupRadius, 0.5f, 25f);
        CreateStat(StatType.ProjectileCount, 1f, 1f, 25f);
        CreateStat(StatType.ProjectileSpeed, 16f, 2f, 60f);
        CreateStat(StatType.Pierce, 1f, 1f, 25f);
        CreateStat(StatType.Bounce, 0f, 0f, 12f);
        CreateStat(StatType.MaxAmmo, defaultMaxAmmo, 1f, 300f);
        CreateStat(StatType.SummonPower, 1f, 0.1f, 20f);

        isInitialized = true;
    }

    public void SyncPlayerBaseStatsOnce()
    {
        ResolveComponents();
        EnsureStatsCreated();

        if (hasSyncedPlayerBase || playerStatus == null) return;

        stats[StatType.MaxHP].BaseValue = Mathf.Max(1, playerStatus.maxHealth);
        stats[StatType.MoveSpeed].BaseValue = Mathf.Max(1f, playerStatus.speed);
        hasSyncedPlayerBase = true;
    }

    public void SyncWeaponBaseStats(WeaponDataSO weaponData)
    {
        if (weaponData == null) return;
        EnsureStatsCreated();

        stats[StatType.Damage].BaseValue = Mathf.Max(1f, weaponData.damage);
        stats[StatType.ProjectileSpeed].BaseValue = Mathf.Max(2f, weaponData.bulletSpeed);
        stats[StatType.ProjectileCount].BaseValue = Mathf.Max(1, weaponData.projectileCount);
        stats[StatType.Pierce].BaseValue = Mathf.Max(1, weaponData.pierceCount);
        stats[StatType.MaxAmmo].BaseValue = Mathf.Max(1, weaponData.magSize);
        stats[StatType.Bounce].BaseValue = Mathf.Max(0, weaponData.bounceCount);
    }

    public CharacterStat GetStat(StatType type)
    {
        EnsureStatsCreated();
        return stats.TryGetValue(type, out CharacterStat stat) ? stat : null;
    }

    public float GetValue(StatType type)
    {
        CharacterStat stat = GetStat(type);
        return stat != null ? stat.Value : 0f;
    }

    public int GetIntValue(StatType type)
    {
        return Mathf.RoundToInt(GetValue(type));
    }

    public void AddModifier(StatType type, StatModifier modifier)
    {
        if (modifier == null) return;
        CharacterStat stat = GetStat(type);
        if (stat == null) return;

        stat.AddModifier(modifier);
    }

    public bool RemoveModifier(StatType type, StatModifier modifier)
    {
        if (modifier == null) return false;
        CharacterStat stat = GetStat(type);
        return stat != null && stat.RemoveModifier(modifier);
    }

    public int RemoveAllModifiersFromSource(object source)
    {
        if (source == null) return 0;
        EnsureStatsCreated();

        int totalRemoved = 0;
        foreach (KeyValuePair<StatType, CharacterStat> kvp in stats)
        {
            totalRemoved += kvp.Value.RemoveAllModifiersFromSource(source);
        }
        return totalRemoved;
    }

    public void ClearAllModifiers()
    {
        EnsureStatsCreated();
        foreach (KeyValuePair<StatType, CharacterStat> kvp in stats)
        {
            kvp.Value.ClearModifiers();
        }
    }

    public string BuildDebugSummary()
    {
        EnsureStatsCreated();
        StringBuilder sb = new StringBuilder(256);
        sb.AppendLine("[PlayerStatsContainer] Bảng chỉ số hiện tại:");
        foreach (KeyValuePair<StatType, CharacterStat> kvp in stats)
        {
            CharacterStat s = kvp.Value;
            sb.Append(" - ").Append(kvp.Key)
              .Append(": Final=").Append(s.Value.ToString("0.##"))
              .Append(" (Base=").Append(s.BaseValue.ToString("0.##"))
              .Append(", Mods=").Append(s.Modifiers.Count).AppendLine(")");
        }
        return sb.ToString();
    }

    private void CreateStat(StatType type, float baseVal, float minVal, float maxVal)
    {
        CharacterStat stat = new CharacterStat(baseVal, minVal, maxVal);
        stat.OnValueChanged += newVal => HandleStatValueChanged(type, newVal);
        stats[type] = stat;
    }

    private void HandleStatValueChanged(StatType type, float newValue)
    {
        if (type == StatType.MaxHP && playerStatus != null)
        {
            playerStatus.SyncMaxHealthFromStat(Mathf.Max(1, Mathf.RoundToInt(newValue)), true);
        }

        OnStatChanged?.Invoke(type, newValue);
    }

    private void ResolveComponents()
    {
        if (playerStatus == null) playerStatus = GetComponent<PlayerStatus>();
        if (weaponController == null) weaponController = GetComponent<WeaponController>();
    }
}
