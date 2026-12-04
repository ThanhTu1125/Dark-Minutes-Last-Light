using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponController : MonoBehaviour
{
    [System.Serializable]
    public class WeaponData
    {
        public WeaponType weaponType;
        public string weaponName;
        public Sprite weaponSprite;
        public Sprite bulletSprite;
        public Color bulletColor = Color.white;
        public float damage = 25f;
        public float fireRate = 0.3f;
        public float bulletSpeed = 16f;
        public float knockback = 4f;
        public int pierceCount = 1;
        public DamageType damageType = DamageType.Physical;
        public bool spinBullet = false;
        public Vector3 weaponOffset = new Vector3(0.08f, 0f, 0f);
        public Vector3 weaponScale = new Vector3(1f, 1f, 1f);
    }

    [Header("Cấu hình tương thích ngược (Legacy HUD Builder)")]
    public WeaponData bladeConfig = new WeaponData();
    public WeaponData axeConfig = new WeaponData();
    public WeaponData staffConfig = new WeaponData();

    [Header("Danh mục Vũ khí (ScriptableObject)")]
    [SerializeField] private List<WeaponDataSO> availableWeapons = new List<WeaponDataSO>();
    [SerializeField] private WeaponDataSO currentWeaponData;

    [Header("Tham chiếu Component")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private Transform weaponHolder;
    [SerializeField] private SpriteRenderer weaponSpriteRenderer;
    [SerializeField] private Transform firePoint;
    [SerializeField] private SpriteRenderer playerSpriteRenderer;
    [SerializeField] private GameObject bulletPrefab;

    [Header("Hiệu ứng Giật lùi (Recoil)")]
    [SerializeField] private float recoilDistance = 0.03f;
    [SerializeField] private float recoilRecoverSpeed = 16f;

    // Chỉ số bổ trợ từ Upgrade (Thành viên 2 gọi vào)
    private float bonusDamage = 0f;
    private float bonusDamagePercent = 0f;
    private float cooldownReductionPercent = 0f;
    private int extraPierce = 0;
    private float bonusProjectileSpeed = 0f;
    private int extraProjectiles = 0;

    private float fireTimer = 0f;
    private Vector2 aimDirection = Vector2.right;
    private Vector3 initialHolderLocalPos;
    private PlayerStatsContainer statsContainer;

    public Vector2 AimDirection => aimDirection;
    public WeaponDataSO CurrentWeapon => currentWeaponData;

    public void SetComponents(
        Transform pivot,
        Transform holder,
        SpriteRenderer weaponSr,
        Transform fp,
        SpriteRenderer playerSr,
        GameObject bullet)
    {
        weaponPivot = pivot;
        weaponHolder = holder;
        weaponSpriteRenderer = weaponSr;
        firePoint = fp;
        playerSpriteRenderer = playerSr;
        bulletPrefab = bullet;

        if (weaponHolder != null)
        {
            initialHolderLocalPos = weaponHolder.localPosition;
        }
    }

    private void Awake()
    {
        statsContainer = GetComponent<PlayerStatsContainer>();
        AutoWireMissingReferences();
        if (weaponHolder != null)
        {
            initialHolderLocalPos = weaponHolder.localPosition;
        }

        // Mặc định tạo dữ liệu dự phòng nếu chưa gắn SO
        if (currentWeaponData == null)
        {
            CreateDefaultPistolData();
        }
    }

    private void Start()
    {
        if (statsContainer == null) statsContainer = GetComponent<PlayerStatsContainer>();
        if (statsContainer != null && currentWeaponData != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }
        ApplyCurrentWeaponVisuals();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f) return;

        HandleAiming();
        HandleAutoFire();
        RecoverRecoil();
    }

    private void HandleAiming()
    {
        Vector2 mouseScreenPos = Vector2.zero;
        if (Mouse.current != null)
        {
            mouseScreenPos = Mouse.current.position.ReadValue();
        }

        Camera mainCam = Camera.main;
        if (mainCam == null) return;

        Vector3 mouseWorldPos = mainCam.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, 0f));
        Vector3 originPos = weaponPivot != null ? weaponPivot.position : transform.position;

        aimDirection = (mouseWorldPos - originPos);
        if (aimDirection.sqrMagnitude > 0.001f)
        {
            aimDirection.Normalize();
        }
        else
        {
            aimDirection = Vector2.right;
        }

        if (weaponPivot != null)
        {
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            weaponPivot.rotation = Quaternion.Euler(0f, 0f, angle);

            // Lật mặt súng và nhân vật theo hướng chuột
            bool isFacingLeft = (aimDirection.x < 0f);
            if (weaponHolder != null)
            {
                weaponHolder.localScale = new Vector3(
                    currentWeaponData != null ? currentWeaponData.weaponScale.x : 1f,
                    (isFacingLeft ? -1f : 1f) * (currentWeaponData != null ? currentWeaponData.weaponScale.y : 1f),
                    1f
                );
            }

            if (playerSpriteRenderer != null)
            {
                playerSpriteRenderer.flipX = isFacingLeft;
            }
        }
    }

    private void HandleAutoFire()
    {
        fireTimer -= Time.deltaTime;

        // Giữ chuột trái để Auto-fire theo GDD
        bool isFiring = false;
        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            isFiring = true;
        }
        else if (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed)
        {
            isFiring = true;
        }

        if (isFiring && fireTimer <= 0f)
        {
            Shoot();
            float baseInterval = currentWeaponData != null ? currentWeaponData.fireRate : 0.35f;
            float fireRateMult = statsContainer != null ? Mathf.Max(0.1f, statsContainer.GetValue(StatType.FireRate)) : 1f;
            float actualInterval = Mathf.Max(0.05f, (baseInterval * (1f - cooldownReductionPercent)) / fireRateMult);
            fireTimer = actualInterval;
        }
    }

    private void Shoot()
    {
        if (currentWeaponData == null) return;

        Transform spawnPoint = firePoint != null ? firePoint : (weaponPivot != null ? weaponPivot : transform);
        float spread = currentWeaponData.spreadAngle;

        int totalProjectiles;
        float baseDmg;
        float actualSpeed;
        int actualPierce;
        float critChance;
        float critDamage;

        if (statsContainer != null)
        {
            totalProjectiles = Mathf.Max(1, statsContainer.GetIntValue(StatType.ProjectileCount) + extraProjectiles);
            baseDmg = (statsContainer.GetValue(StatType.Damage) + bonusDamage) * (1f + bonusDamagePercent);
            actualSpeed = statsContainer.GetValue(StatType.ProjectileSpeed) + bonusProjectileSpeed;
            actualPierce = Mathf.Max(1, statsContainer.GetIntValue(StatType.Pierce) + extraPierce);
            critChance = statsContainer.GetValue(StatType.CritChance);
            critDamage = statsContainer.GetValue(StatType.CritDamage);
        }
        else
        {
            totalProjectiles = Mathf.Max(1, currentWeaponData.projectileCount + extraProjectiles);
            baseDmg = (currentWeaponData.damage + bonusDamage) * (1f + bonusDamagePercent);
            actualSpeed = currentWeaponData.bulletSpeed + bonusProjectileSpeed;
            actualPierce = Mathf.Max(1, currentWeaponData.pierceCount + extraPierce);
            critChance = 0f;
            critDamage = 1.5f;
        }

        float startAngle = -spread * 0.5f;
        float angleStep = totalProjectiles > 1 ? (spread / (totalProjectiles - 1)) : 0f;

        for (int i = 0; i < totalProjectiles; i++)
        {
            float currentAngleOffset = totalProjectiles > 1 ? (startAngle + i * angleStep) : 0f;
            Vector2 shotDir = Quaternion.Euler(0f, 0f, currentAngleOffset) * aimDirection;

            bool isCrit = critChance > 0f && Random.value < critChance;
            float bulletDmg = isCrit ? baseDmg * critDamage : baseDmg;

            SpawnSingleBullet(spawnPoint.position, shotDir, bulletDmg, actualSpeed, actualPierce, isCrit);
        }

        CombatEventBus.RaiseShoot(new WeaponEventContext(gameObject, spawnPoint.position, aimDirection, 1, 1));

        // Hiệu ứng giật lùi (Recoil)
        if (weaponHolder != null)
        {
            weaponHolder.localPosition = initialHolderLocalPos - new Vector3(recoilDistance, 0f, 0f);
        }

        // Phát âm thanh bắn nếu có
        if (currentWeaponData.shootSound != null)
        {
            AudioSource.PlayClipAtPoint(currentWeaponData.shootSound, spawnPoint.position, 0.7f);
        }
    }

    private void SpawnSingleBullet(Vector3 position, Vector2 direction, float dmg, float spd, int pierce, bool isCrit = false)
    {
        GameObject bulletGo = null;

        // Ưu tiên instantiate hoặc lấy từ Pool nếu đã thiết lập
        if (bulletPrefab != null)
        {
            bulletGo = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance.Spawn(bulletPrefab, position, Quaternion.identity)
                : Instantiate(bulletPrefab, position, Quaternion.identity);
        }
        else
        {
            bulletGo = CreateDefaultBulletObject(position);
        }

        if (bulletGo == null) return;

        Projectile proj = bulletGo.GetComponent<Projectile>();
        if (proj == null)
        {
            proj = bulletGo.AddComponent<Projectile>();
        }

        proj.spinInFlight = currentWeaponData.spinBullet;
        proj.Initialize(
            direction,
            dmg,
            spd,
            currentWeaponData.knockback,
            pierce,
            currentWeaponData.damageType,
            gameObject,
            currentWeaponData.range,
            isCrit
        );
    }

    private GameObject CreateDefaultBulletObject(Vector3 position)
    {
        GameObject go = new GameObject("Projectile_Default");
        go.transform.position = position;
        go.transform.localScale = new Vector3(1.2f, 1.2f, 1f);

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.15f;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 10;
        if (currentWeaponData != null && currentWeaponData.bulletSprite != null)
        {
            sr.sprite = currentWeaponData.bulletSprite;
            sr.color = currentWeaponData.bulletColor;
        }
        else
        {
            sr.color = Color.yellow;
        }

        return go;
    }

    private void RecoverRecoil()
    {
        if (weaponHolder != null)
        {
            weaponHolder.localPosition = Vector3.Lerp(
                weaponHolder.localPosition,
                initialHolderLocalPos,
                recoilRecoverSpeed * Time.deltaTime
            );
        }
    }

    public void SwitchWeapon(WeaponDataSO newWeapon)
    {
        if (newWeapon == null) return;
        currentWeaponData = newWeapon;
        if (statsContainer != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }
        ApplyCurrentWeaponVisuals();
    }

    public void ApplyWeapon(WeaponType type)
    {
        if (currentWeaponData == null)
        {
            CreateDefaultPistolData();
        }
        if (statsContainer != null && currentWeaponData != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }
    }

    private void ApplyCurrentWeaponVisuals()
    {
        if (currentWeaponData == null) return;

        if (weaponSpriteRenderer != null)
        {
            if (currentWeaponData.weaponSprite != null)
            {
                weaponSpriteRenderer.sprite = currentWeaponData.weaponSprite;
                weaponSpriteRenderer.enabled = true;
            }
        }

        if (weaponHolder != null)
        {
            weaponHolder.localPosition = currentWeaponData.weaponOffset;
            initialHolderLocalPos = currentWeaponData.weaponOffset;
        }
    }

    // ==========================================
    // CÁC HÀM KẾT NỐI VỚI HỆ THỐNG UPGRADE (TV2)
    // ==========================================
    public void AddDamage(float amount)
    {
        bonusDamage += amount;
    }

    public void ReduceCooldown(float percent)
    {
        cooldownReductionPercent = Mathf.Clamp(cooldownReductionPercent + percent, 0f, 0.75f);
    }

    public void AddPierce(int amount)
    {
        extraPierce += amount;
    }

    public void AddProjectileSpeed(float amount)
    {
        bonusProjectileSpeed += amount;
    }

    public void ApplyWeaponUpgrade(
        float addDamagePercent,
        float addCooldownReductionPercent,
        int addPierce,
        int addExtraProjectiles,
        float addSpeed)
    {
        bonusDamagePercent += addDamagePercent;
        cooldownReductionPercent = Mathf.Clamp(cooldownReductionPercent + addCooldownReductionPercent, 0f, 0.75f);
        extraPierce += addPierce;
        extraProjectiles += addExtraProjectiles;
        bonusProjectileSpeed += addSpeed;
    }

    private void CreateDefaultPistolData()
    {
        currentWeaponData = ScriptableObject.CreateInstance<WeaponDataSO>();
        currentWeaponData.weaponType = WeaponType.Pistol;
        currentWeaponData.weaponName = "Pistol";
        currentWeaponData.damage = 10f;
        currentWeaponData.fireRate = 0.35f;
        currentWeaponData.bulletSpeed = 16f;
        currentWeaponData.range = 14f;
        currentWeaponData.knockback = 4f;
        currentWeaponData.pierceCount = 1;
        currentWeaponData.projectileCount = 1;
    }

    private void AutoWireMissingReferences()
    {
        if (weaponPivot == null)
        {
            Transform found = transform.Find("WeaponPivot");
            if (found != null) weaponPivot = found;
        }

        if (weaponHolder == null && weaponPivot != null)
        {
            Transform found = weaponPivot.Find("WeaponHolder");
            if (found != null) weaponHolder = found;
        }

        if (weaponSpriteRenderer == null && weaponHolder != null)
        {
            weaponSpriteRenderer = weaponHolder.GetComponent<SpriteRenderer>();
        }

        if (firePoint == null && weaponHolder != null)
        {
            Transform found = weaponHolder.Find("FirePoint");
            if (found != null) firePoint = found;
        }

        if (playerSpriteRenderer == null)
        {
            playerSpriteRenderer = GetComponent<SpriteRenderer>();
        }
    }
}
