using System;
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

    [Header("AutoAim & Nạp đạn (Alpha A5)")]
    [SerializeField] private bool autoAimEnabled = false;
    [SerializeField, Min(1f)] private float autoAimRange = 11f;

    // Chỉ số bổ trợ từ Upgrade (Thành viên 2 gọi vào)
    private float bonusDamage = 0f;
    private float bonusDamagePercent = 0f;
    private float cooldownReductionPercent = 0f;
    private int extraPierce = 0;
    private float bonusProjectileSpeed = 0f;
    private int extraProjectiles = 0;

    private float fireTimer = 0f;
    private float reloadTimer = 0f;
    private float currentReloadDuration = 1.35f;
    private int currentAmmo = 12;
    private WeaponState currentState = WeaponState.Ready;
    private Vector2 aimDirection = Vector2.right;
    private Vector3 initialHolderLocalPos;
    private PlayerStatsContainer statsContainer;
    private PlayerController playerController;
    private PlayerStatus playerStatus;
    private readonly Collider2D[] autoAimBuffer = new Collider2D[32];
    private ContactFilter2D enemyFilter;
    private bool isFilterInitialized;
    private bool isInitialized;

    public Vector2 AimDirection => aimDirection;
    public WeaponDataSO CurrentWeapon => currentWeaponData;
    public WeaponState CurrentState => currentState;
    public int CurrentAmmo => currentAmmo;
    public int MaxAmmo => statsContainer != null
        ? Mathf.Max(1, statsContainer.GetIntValue(StatType.MaxAmmo))
        : (currentWeaponData != null ? Mathf.Max(1, currentWeaponData.magSize) : 12);
    public float ReloadProgress => currentState == WeaponState.Reloading && currentReloadDuration > 0.01f
        ? Mathf.Clamp01(reloadTimer / currentReloadDuration)
        : 0f;
    public bool IsReloading => currentState == WeaponState.Reloading;
    public bool IsAutoAimEnabled => autoAimEnabled;
    public float FiringMoveSpeedMultiplier => currentWeaponData != null
        ? Mathf.Clamp(currentWeaponData.firingMoveSpeedMultiplier, 0.2f, 1.2f)
        : 0.68f;

    public event Action<int, int> OnAmmoChanged;
    public event Action<WeaponState> OnStateChanged;
    public event Action<bool> OnAutoAimChanged;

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
        EnsureInitialized();
    }

    private void Start()
    {
        EnsureInitialized();
        if (statsContainer != null && currentWeaponData != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }
        currentAmmo = MaxAmmo;
        ApplyCurrentWeaponVisuals();
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);
        OnStateChanged?.Invoke(currentState);
        OnAutoAimChanged?.Invoke(autoAimEnabled);
    }

    private void OnDisable()
    {
        RestorePlayerSpeedMultiplier();
    }

    public void EnsureInitialized()
    {
        if (statsContainer == null) statsContainer = GetComponent<PlayerStatsContainer>();
        if (playerController == null) playerController = GetComponent<PlayerController>();
        if (playerStatus == null) playerStatus = GetComponent<PlayerStatus>();
        EnsureEnemyFilterInitialized();

        if (isInitialized)
        {
            return;
        }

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

        if (statsContainer != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }

        currentAmmo = MaxAmmo;
        currentState = WeaponState.Ready;
        isInitialized = true;
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f ||
            (GameManager.Instance != null && !GameManager.Instance.IsCombatActive) ||
            (playerStatus != null && playerStatus.isDead))
        {
            RestorePlayerSpeedMultiplier();
            return;
        }

        EnsureInitialized();

        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
        {
            ToggleAutoAim();
        }

        bool manualReloadPressed = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);

        bool fireHeld = (Mouse.current != null && Mouse.current.leftButton.isPressed)
            || (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed);

        HandleAiming();
        TickWeapon(Time.deltaTime, fireHeld, manualReloadPressed);
        RecoverRecoil();
    }

    public void TickWeapon(float deltaTime, bool fireInputHeld, bool manualReloadPressed)
    {
        EnsureInitialized();
        if (deltaTime < 0f) deltaTime = 0f;

        if (fireTimer > 0f)
        {
            fireTimer = Mathf.Max(0f, fireTimer - deltaTime);
        }

        if (currentState == WeaponState.Reloading)
        {
            RestorePlayerSpeedMultiplier();
            reloadTimer += deltaTime;
            if (reloadTimer >= currentReloadDuration)
            {
                CompleteReload();
            }
            return;
        }

        if (manualReloadPressed && currentAmmo < MaxAmmo)
        {
            TryStartReload();
            return;
        }

        if (fireInputHeld)
        {
            if (currentAmmo <= 0)
            {
                TryStartReload();
                return;
            }

            SetState(WeaponState.Firing);
            ApplyFiringSpeedMultiplier();

            if (fireTimer <= 0f)
            {
                Shoot();
                float baseInterval = currentWeaponData != null ? currentWeaponData.fireRate : 0.35f;
                float fireRateMult = statsContainer != null ? Mathf.Max(0.1f, statsContainer.GetValue(StatType.FireRate)) : 1f;
                fireTimer = Mathf.Max(0.05f, (baseInterval * (1f - cooldownReductionPercent)) / fireRateMult);
            }
        }
        else
        {
            RestorePlayerSpeedMultiplier();
            SetState(WeaponState.Ready);
        }
    }

    public bool TryStartReload()
    {
        EnsureInitialized();
        if (currentState == WeaponState.Reloading || currentAmmo >= MaxAmmo)
        {
            return false;
        }

        float baseReload = currentWeaponData != null ? Mathf.Max(0.1f, currentWeaponData.reloadDuration) : 1.35f;
        float reloadSpeedStat = statsContainer != null ? Mathf.Max(0.2f, statsContainer.GetValue(StatType.ReloadSpeed)) : 1f;
        currentReloadDuration = Mathf.Max(0.1f, baseReload / reloadSpeedStat);
        reloadTimer = 0f;

        RestorePlayerSpeedMultiplier();
        SetState(WeaponState.Reloading);

        if (Application.isPlaying && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySfx(SoundEffectId.ReloadStart);
        }

        return true;
    }

    public void SetAutoAim(bool enabled)
    {
        if (autoAimEnabled == enabled)
        {
            return;
        }

        autoAimEnabled = enabled;
        OnAutoAimChanged?.Invoke(autoAimEnabled);
    }

    public void ToggleAutoAim()
    {
        SetAutoAim(!autoAimEnabled);
    }

    public void ResetWeapon()
    {
        EnsureInitialized();
        fireTimer = 0f;
        reloadTimer = 0f;
        currentAmmo = MaxAmmo;
        RestorePlayerSpeedMultiplier();
        SetState(WeaponState.Ready);
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);
    }

    private void CompleteReload()
    {
        reloadTimer = 0f;
        currentAmmo = MaxAmmo;
        SetState(WeaponState.Ready);
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);

        Transform spawnPoint = firePoint != null ? firePoint : (weaponPivot != null ? weaponPivot : transform);
        CombatEventBus.RaiseReload(new WeaponEventContext(gameObject, spawnPoint.position, aimDirection, currentAmmo, MaxAmmo));
    }

    private void SetState(WeaponState newState)
    {
        if (currentState == newState)
        {
            return;
        }

        currentState = newState;
        OnStateChanged?.Invoke(currentState);
    }

    private void ApplyFiringSpeedMultiplier()
    {
        if (playerController != null)
        {
            playerController.ExternalSpeedMultiplier = FiringMoveSpeedMultiplier;
        }
    }

    private void RestorePlayerSpeedMultiplier()
    {
        if (playerController != null)
        {
            playerController.ExternalSpeedMultiplier = 1f;
        }
    }

    private void HandleAiming()
    {
        Vector3 originPos = weaponPivot != null ? weaponPivot.position : transform.position;
        bool aimedAtEnemy = false;

        if (autoAimEnabled)
        {
            EnemyController nearest = FindNearestAutoAimTarget(originPos);
            if (nearest != null)
            {
                Vector2 toTarget = (nearest.transform.position - originPos);
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    aimDirection = toTarget.normalized;
                    aimedAtEnemy = true;
                }
            }
        }

        if (!aimedAtEnemy)
        {
            Vector2 mouseScreenPos = Vector2.zero;
            if (Mouse.current != null)
            {
                mouseScreenPos = Mouse.current.position.ReadValue();
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Vector3 mouseWorldPos = mainCam.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, 0f));
                aimDirection = (mouseWorldPos - originPos);
                if (aimDirection.sqrMagnitude > 0.001f)
                {
                    aimDirection.Normalize();
                }
                else
                {
                    aimDirection = Vector2.right;
                }
            }
        }

        if (weaponPivot != null)
        {
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            weaponPivot.rotation = Quaternion.Euler(0f, 0f, angle);

            // Lật mặt súng và nhân vật theo hướng ngắm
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

    private EnemyController FindNearestAutoAimTarget(Vector3 originPos)
    {
        EnsureEnemyFilterInitialized();
        int hitCount = Physics2D.OverlapCircle((Vector2)originPos, autoAimRange, enemyFilter, autoAimBuffer);
        EnemyController best = null;
        float bestDistSqr = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D col = autoAimBuffer[i];
            if (col == null) continue;

            EnemyController candidate = col.GetComponent<EnemyController>();
            if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }

            float distSqr = ((Vector2)candidate.transform.position - (Vector2)originPos).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                best = candidate;
            }
        }

        return best;
    }

    private void EnsureEnemyFilterInitialized()
    {
        if (isFilterInitialized)
        {
            return;
        }

        enemyFilter = new ContactFilter2D();
        enemyFilter.useTriggers = true;
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer != -1)
        {
            enemyFilter.useLayerMask = true;
            enemyFilter.layerMask = 1 << enemyLayer;
        }
        else
        {
            enemyFilter.useLayerMask = false;
        }

        isFilterInitialized = true;
    }

    private void Shoot()
    {
        if (currentWeaponData == null || currentAmmo <= 0) return;

        Transform spawnPoint = firePoint != null ? firePoint : (weaponPivot != null ? weaponPivot : transform);
        float spread = currentWeaponData.spreadAngle;

        int totalProjectiles;
        float baseDmg;
        float actualSpeed;
        int actualPierce;
        int actualBounce;
        float critChance;
        float critDamage;

        if (statsContainer != null)
        {
            totalProjectiles = Mathf.Max(1, statsContainer.GetIntValue(StatType.ProjectileCount) + extraProjectiles);
            baseDmg = (statsContainer.GetValue(StatType.Damage) + bonusDamage) * (1f + bonusDamagePercent);
            actualSpeed = statsContainer.GetValue(StatType.ProjectileSpeed) + bonusProjectileSpeed;
            actualPierce = Mathf.Max(1, statsContainer.GetIntValue(StatType.Pierce) + extraPierce);
            actualBounce = Mathf.Max(0, statsContainer.GetIntValue(StatType.Bounce));
            critChance = statsContainer.GetValue(StatType.CritChance);
            critDamage = statsContainer.GetValue(StatType.CritDamage);
        }
        else
        {
            totalProjectiles = Mathf.Max(1, currentWeaponData.projectileCount + extraProjectiles);
            baseDmg = (currentWeaponData.damage + bonusDamage) * (1f + bonusDamagePercent);
            actualSpeed = currentWeaponData.bulletSpeed + bonusProjectileSpeed;
            actualPierce = Mathf.Max(1, currentWeaponData.pierceCount + extraPierce);
            actualBounce = Mathf.Max(0, currentWeaponData.bounceCount);
            critChance = 0f;
            critDamage = 1.5f;
        }

        float startAngle = -spread * 0.5f;
        float angleStep = totalProjectiles > 1 ? (spread / (totalProjectiles - 1)) : 0f;

        if (Application.isPlaying || bulletPrefab != null)
        {
            for (int i = 0; i < totalProjectiles; i++)
            {
                float currentAngleOffset = totalProjectiles > 1 ? (startAngle + i * angleStep) : 0f;
                Vector2 shotDir = Quaternion.Euler(0f, 0f, currentAngleOffset) * aimDirection;

                bool isCrit = critChance > 0f && UnityEngine.Random.value < critChance;
                float bulletDmg = isCrit ? baseDmg * critDamage : baseDmg;

                SpawnSingleBullet(spawnPoint.position, shotDir, bulletDmg, actualSpeed, actualPierce, isCrit, actualBounce);
            }
        }

        currentAmmo = Mathf.Max(0, currentAmmo - 1);
        OnAmmoChanged?.Invoke(currentAmmo, MaxAmmo);
        CombatEventBus.RaiseShoot(new WeaponEventContext(gameObject, spawnPoint.position, aimDirection, currentAmmo, MaxAmmo));

        // Hiệu ứng giật lùi (Recoil)
        if (weaponHolder != null)
        {
            weaponHolder.localPosition = initialHolderLocalPos - new Vector3(recoilDistance, 0f, 0f);
        }

        if (currentAmmo <= 0)
        {
            TryStartReload();
        }
    }

    private void SpawnSingleBullet(Vector3 position, Vector2 direction, float dmg, float spd, int pierce, bool isCrit = false, int bounce = 0)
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

        WeaponData legacyVisual = currentWeaponData != null ? GetLegacyVisualConfig(currentWeaponData.weaponType) : null;
        bool hasCustomBulletSprite = currentWeaponData != null && currentWeaponData.bulletSprite != null;
        SpriteRenderer bulletSr = bulletGo.GetComponent<SpriteRenderer>();
        if (bulletSr != null && currentWeaponData != null)
        {
            Sprite targetBulletSprite = hasCustomBulletSprite
                ? currentWeaponData.bulletSprite
                : (legacyVisual != null ? legacyVisual.bulletSprite : null);
            Color targetBulletColor = hasCustomBulletSprite
                ? currentWeaponData.bulletColor
                : (legacyVisual != null ? legacyVisual.bulletColor : currentWeaponData.bulletColor);

            if (targetBulletSprite != null)
            {
                bulletSr.sprite = targetBulletSprite;
            }
            bulletSr.color = targetBulletColor;
        }

        proj.spinInFlight = currentWeaponData != null &&
            (currentWeaponData.spinBullet || (!hasCustomBulletSprite && legacyVisual != null && legacyVisual.spinBullet));
        proj.Initialize(
            direction,
            dmg,
            spd,
            currentWeaponData.knockback,
            pierce,
            currentWeaponData.damageType,
            gameObject,
            currentWeaponData.range,
            isCrit,
            bounce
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

    public void SetAvailableWeapons(List<WeaponDataSO> weapons)
    {
        availableWeapons = weapons != null ? new List<WeaponDataSO>(weapons) : new List<WeaponDataSO>();
    }

    public void SwitchWeapon(WeaponDataSO newWeapon)
    {
        if (newWeapon == null) return;
        currentWeaponData = newWeapon;
        if (statsContainer != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }
        ResetWeapon();
        ApplyCurrentWeaponVisuals();
    }

    public void ApplyWeapon(WeaponType type)
    {
        EnsureInitialized();

        WeaponDataSO matched = FindWeaponData(type);
        if (matched != null)
        {
            currentWeaponData = matched;
        }
        else if (currentWeaponData == null)
        {
            CreateDefaultPistolData();
        }

        if (statsContainer != null && currentWeaponData != null)
        {
            statsContainer.SyncWeaponBaseStats(currentWeaponData);
        }

        ApplyCurrentWeaponVisuals();
    }

    private WeaponDataSO FindWeaponData(WeaponType type)
    {
        if (availableWeapons == null || availableWeapons.Count == 0)
        {
            return null;
        }

        for (int i = 0; i < availableWeapons.Count; i++)
        {
            WeaponDataSO candidate = availableWeapons[i];
            if (candidate != null && candidate.weaponType == type)
            {
                return candidate;
            }
        }

        int index = (int)type;
        if (index >= 0 && index < availableWeapons.Count && availableWeapons[index] != null)
        {
            return availableWeapons[index];
        }

        return null;
    }

    private WeaponData GetLegacyVisualConfig(WeaponType type)
    {
        return (int)type switch
        {
            0 => bladeConfig,
            1 => axeConfig,
            2 => staffConfig,
            _ => bladeConfig
        };
    }

    private void ApplyCurrentWeaponVisuals()
    {
        if (currentWeaponData == null) return;

        WeaponData legacyVisual = GetLegacyVisualConfig(currentWeaponData.weaponType);
        bool hasCustomWeaponSprite = currentWeaponData.weaponSprite != null;
        Sprite targetSprite = hasCustomWeaponSprite
            ? currentWeaponData.weaponSprite
            : (legacyVisual != null ? legacyVisual.weaponSprite : null);

        if (weaponSpriteRenderer != null && targetSprite != null)
        {
            weaponSpriteRenderer.sprite = targetSprite;
            weaponSpriteRenderer.enabled = true;
        }

        if (weaponHolder != null)
        {
            Vector3 targetOffset = hasCustomWeaponSprite
                ? currentWeaponData.weaponOffset
                : (legacyVisual != null ? legacyVisual.weaponOffset : currentWeaponData.weaponOffset);
            Vector3 targetScale = hasCustomWeaponSprite
                ? currentWeaponData.weaponScale
                : (legacyVisual != null && legacyVisual.weaponScale.sqrMagnitude > 0.0001f
                    ? legacyVisual.weaponScale
                    : currentWeaponData.weaponScale);

            weaponHolder.localPosition = targetOffset;
            initialHolderLocalPos = targetOffset;
            weaponHolder.localScale = targetScale;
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
