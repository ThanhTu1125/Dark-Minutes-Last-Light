using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MetaCatalog", menuName = "Dark Minutes/Meta/Meta Progression Catalog")]
public class MetaProgressionCatalogSO : ScriptableObject
{
    [Header("Bảng Ngọc (Runes)")]
    public List<RuneDataSO> runes = new List<RuneDataSO>();

    [Header("Độ khó Darkness (0-15)")]
    public DarknessConfigSO darknessConfig;

    [Header("Giá mở khóa Nhân vật & Vũ khí (Soul Shards)")]
    [Min(0)] public int femaleCharacterCost = 120;
    [Min(0)] public int weaponAxeShotgunCost = 100;
    [Min(0)] public int weaponStaffArcRifleCost = 150;

    public int MaxDarknessLevel => darknessConfig != null ? Mathf.Max(0, darknessConfig.maxDarknessLevel) : 15;

    public int GetCharacterUnlockCost(CharacterType characterType)
    {
        return characterType == CharacterType.Female ? Mathf.Max(0, femaleCharacterCost) : 0;
    }

    public int GetWeaponUnlockCost(WeaponType weaponType)
    {
        return weaponType switch
        {
            WeaponType.Axe => Mathf.Max(0, weaponAxeShotgunCost),
            WeaponType.Staff => Mathf.Max(0, weaponStaffArcRifleCost),
            _ => 0
        };
    }

    public RuneDataSO GetRuneById(string runeId)
    {
        if (string.IsNullOrWhiteSpace(runeId) || runes == null)
        {
            return null;
        }

        for (int i = 0; i < runes.Count; i++)
        {
            RuneDataSO r = runes[i];
            if (r != null && string.Equals(r.runeId, runeId, StringComparison.OrdinalIgnoreCase))
            {
                return r;
            }
        }

        return null;
    }

    public DarknessModifiers GetDarknessModifiers(int darknessLevel)
    {
        if (darknessConfig == null)
        {
            return DarknessModifiers.Neutral;
        }

        return darknessConfig.GetModifiers(darknessLevel);
    }
}
