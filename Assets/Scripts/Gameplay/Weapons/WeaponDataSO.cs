using UnityEngine;

[CreateAssetMenu(fileName = "NewWeaponData", menuName = "DarkMinutes/Weapon Data")]
public class WeaponDataSO : ScriptableObject
{
    [Header("Thông tin chung")]
    public WeaponType weaponType = WeaponType.Pistol;
    public string weaponName = "Pistol";
    [TextArea(2, 3)]
    public string description = "Vũ khí cân bằng.";

    [Header("Hiển thị & Âm thanh")]
    public Sprite weaponSprite;
    public Sprite bulletSprite;
    public Color bulletColor = Color.white;
    public AudioClip shootSound;

    [Header("Chỉ số chiến đấu")]
    public float damage = 10f;
    public float fireRate = 0.35f;           // Giây giữa các lần bắn (nhỏ hơn = bắn nhanh hơn)
    public float bulletSpeed = 16f;
    public float range = 12f;                 // Tầm bắn (quyết định thời gian tồn tại của đạn)
    public float knockback = 4f;
    public int pierceCount = 1;               // Số lượng mục tiêu xuyên qua
    public DamageType damageType = DamageType.Physical;

    [Header("Cơ chế bắn chùm (Shotgun / Multi-shot)")]
    public int projectileCount = 1;          // Số viên đạn mỗi lần bóp cò (Shotgun = 5)
    public float spreadAngle = 0f;           // Góc tỏa của chùm đạn (độ)
    public bool spinBullet = false;          // Đạn xoay tròn khi bay

    [Header("Băng đạn & Nạp đạn (Alpha A5)")]
    [Min(1)] public int magSize = 12;
    [Min(0.1f)] public float reloadDuration = 1.35f;
    [Range(0.2f, 1.2f)] public float firingMoveSpeedMultiplier = 0.68f;
    [Min(0)] public int bounceCount = 0;
    public AudioClip reloadStartSound;
    public AudioClip reloadCompleteSound;

    [Header("Vị trí hiển thị trên nhân vật")]
    public Vector3 weaponOffset = new Vector3(0.08f, 0f, 0f);
    public Vector3 weaponScale = new Vector3(1f, 1f, 1f);
}
