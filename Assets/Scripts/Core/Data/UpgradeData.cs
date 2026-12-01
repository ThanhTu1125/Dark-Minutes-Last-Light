using UnityEngine;

[CreateAssetMenu(
    fileName = "UpgradeData",
    menuName = "Dark Minutes/Upgrade Data")]
public class UpgradeData : ScriptableObject
{
    [Header("Thông tin hiển thị")]
    public string upgradeName;
    [TextArea(2, 3)]
    public string description;
    public Sprite icon;
    public Color accentColor = Color.white;

    [Header("Chỉ số nâng cấp")]
    public UpgradeType upgradeType;
    public float value;
}
