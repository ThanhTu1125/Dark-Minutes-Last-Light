using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Upgrade_New", menuName = "Dark Minutes/Upgrade Data")]
public class UpgradeData : ScriptableObject
{
    [Header("Thông tin hiển thị (MVP + Alpha)")]
    public string upgradeName = "New Upgrade";
    [TextArea(2, 4)]
    public string description = "Mô tả nâng cấp";
    public Sprite icon;
    public Color accentColor = Color.white;

    [Header("Định danh & Phân nhánh (Alpha v2)")]
    [Tooltip("ID duy nhất dùng cho Prerequisite & Synergy. Nếu để trống sẽ tự lấy tên asset.")]
    public string upgradeId;
    public List<UpgradeTag> tags = new List<UpgradeTag>();
    [Min(1)] public int maxRank = 3;
    public bool isSynergy = false;

    [Header("Điều kiện tiên quyết (Tùy chọn)")]
    [Tooltip("Các upgradeId bắt buộc đã sở hữu tối thiểu 1 cấp trước khi thẻ này xuất hiện trong Roll Pool.")]
    public List<string> requiredUpgradeIds = new List<string>();

    [Header("Chỉ số StatModifier (Alpha v2 - ưu tiên áp dụng nếu không rỗng)")]
    public List<StatModifierEntry> statModifiers = new List<StatModifierEntry>();

    [Header("Fallback MVP (chỉ dùng nếu danh sách statModifiers rỗng)")]
    public UpgradeType upgradeType = UpgradeType.Damage;
    public float value = 1f;

    public string EffectiveId => string.IsNullOrWhiteSpace(upgradeId) ? name : upgradeId;
    public int EffectiveMaxRank => Mathf.Max(1, maxRank);

    public bool HasTag(UpgradeTag tag)
    {
        if (tag == UpgradeTag.None || tags == null) return false;
        for (int i = 0; i < tags.Count; i++)
        {
            if (tags[i] == tag) return true;
        }
        return false;
    }
}
