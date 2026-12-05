using UnityEngine;

public enum EnemyType
{
    ShadowBeast,    // Quái cơ bản (HP thấp, Speed TB, Dame thấp)
    Crawler,        // Quái nhanh (HP thấp, Speed cao, Dame TB - ép dash)
    Brute,          // Quái lớn (HP cao, Speed thấp, Dame cao - phút 5)
    Phantom,        // Spawn đột ngột gần player (HP TB, Speed cao, Dame cao)
    EliteGolem,     // Golem Xanh (Mini-Boss / Elite giữa trận)
    BossGolem       // Golem Cam (Final Boss cuối trận)
}

[CreateAssetMenu(fileName = "NewEnemyData", menuName = "DarkMinutes/Enemy Data")]
public class EnemyDataSO : ScriptableObject
{
    [Header("Thông tin Quái vật")]
    public EnemyType enemyType = EnemyType.ShadowBeast;
    public string enemyName = "Shadow Beast";
    public bool isElite = false;
    public bool isBoss = false;

    [Header("Chỉ số chiến đấu")]
    public float maxHealth = 30f;
    public float moveSpeed = 3.5f;
    public int touchDamage = 1;
    public float damageCooldown = 0.5f;
    public int expReward = 15;
    public float healthDropChance = 0.05f;
    [Range(0f, 1f)] public float knockbackResistance = 0f;
    [Min(0f)] public float deathDelay = 0f;
    public bool ignoreObstacles = false;

    [Header("Hiển thị & Animation")]
    public Sprite defaultSprite;
    public RuntimeAnimatorController animatorController;
    public Color tintColor = Color.white;
    public Vector3 scale = new Vector3(1f, 1f, 1f);

    [Header("Cơ chế đặc biệt")]
    [Tooltip("Khoảng cách tối thiểu để kích hoạt lướt hoặc áp sát (dành cho Phantom / Crawler)")]
    public float specialAbilityCooldown = 5f;
}
