using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct UpgradeTagRequirement
{
    public UpgradeTag tag;
    [Min(1)] public int minRanks;

    public UpgradeTagRequirement(UpgradeTag tag, int minRanks)
    {
        this.tag = tag;
        this.minRanks = minRanks;
    }
}

[CreateAssetMenu(fileName = "SynergyRule_New", menuName = "Dark Minutes/Synergy Rule")]
public class SynergyRuleSO : ScriptableObject
{
    [Header("Định danh Cộng hưởng")]
    public string synergyId;
    public string displayName;

    [Header("Điều kiện Mở khóa")]
    [Tooltip("Danh sách upgradeId bắt buộc phải đã sở hữu ít nhất 1 cấp (tùy chọn).")]
    public List<string> requiredUpgradeIds = new List<string>();

    [Tooltip("Yêu cầu tổng số cấp (rank) tối thiểu theo từng nhánh Tag (ví dụ: Fire >= 2 và Lightning >= 2).")]
    public List<UpgradeTagRequirement> requiredTagRanks = new List<UpgradeTagRequirement>();

    [Header("Thẻ Synergy được đưa vào Roll Pool khi đủ điều kiện")]
    public UpgradeData unlockedSynergyUpgrade;
}
