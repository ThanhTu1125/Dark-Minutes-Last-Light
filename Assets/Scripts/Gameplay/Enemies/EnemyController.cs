using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class EnemyController : MonoBehaviour, IDamageable, IPoolable
{
    [Header("Cấu hình ScriptableObject")]
    [SerializeField] private EnemyDataSO enemyData;

    [Header("Chỉ số Quái vật (Runtime)")]
    [SerializeField] private float maxHealth = 30f;
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private int touchDamage = 1;
    [SerializeField] private float damageCooldown = 0.5f;
    [SerializeField] private int expReward = 15;
    [SerializeField] private float healthDropChance = 0.05f;
    [SerializeField] private bool isElite = false;
    [SerializeField] private bool isBoss = false;
    [SerializeField, Range(0f, 1f)] private float knockbackResistance = 0f;
    [SerializeField, Min(0f)] private float deathDelay = 0f;
    [SerializeField] private bool ignoreObstacles = false;
    [SerializeField, Min(0.05f)] private float obstacleSlideRadius = 0.2f;
    public string enemyName = "Shadow Beast";

    [Header("Giới hạn di chuyển")]
    [SerializeField] private bool clampToArena = false; // Mặc định tắt để hỗ trợ map mở
    [SerializeField] private Vector2 arenaMin = new Vector2(-20f, -20f);
    [SerializeField] private Vector2 arenaMax = new Vector2(20f, 20f);

    private float baseMaxHealth;
    private float baseMoveSpeed;
    private float currentHealth;
    private bool isDead = false;
    private float lastDamageTime = 0f;

    private Transform targetPlayer;
    private PlayerStatus playerStatus;
    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private Rigidbody2D rb;
    private Collider2D col;
    private GameObject lastDamageSource;
    private GolemSpriteAnimator golemAnimator;
    private GolemBossBehavior bossBehavior;
    private StatusEffectController statusEffectController;
    private Coroutine flashCoroutine;
    private Coroutine deathCoroutine;

    public bool IsDead => isDead;
    public bool IsElite => isElite;
    public bool IsBoss => isBoss;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public string EnemyName => enemyName;
    public Transform TargetPlayer => targetPlayer;
    public PlayerStatus TargetPlayerStatus => playerStatus;
    public bool ExternalMovementOverride { get; set; }
    public float StatusSpeedMultiplier { get; set; } = 1f;
    public bool IsFrozen => StatusSpeedMultiplier <= 0.001f;
    public Color StatusTint { get; set; } = Color.white;
    public StatusEffectController StatusEffects => ResolveStatusEffectController();

    // EVENT KẾT NỐI VỚI THÀNH VIÊN 2 (OBJECT POOL & ESSENCE DROP) & BOSS UI (A3)
    public static event Action<Vector3, int, bool> OnEnemyDied;
    public static event Action<Vector3, float, DamageType, bool> OnEnemyDamaged;
    public event Action<float, float> OnHealthChanged;
    public event Action<EnemyController> OnDeathStarted;
    public event Action<EnemyController> OnDeathFinished;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        golemAnimator = GetComponent<GolemSpriteAnimator>();
        bossBehavior = GetComponent<GolemBossBehavior>();
        statusEffectController = GetComponent<StatusEffectController>();

        if (enemyData != null)
        {
            ApplyData(enemyData);
        }
        else
        {
            baseMaxHealth = maxHealth;
            baseMoveSpeed = moveSpeed;
            currentHealth = maxHealth;
        }
    }

    private void Start()
    {
        FindPlayer();
    }

    public void ApplyData(EnemyDataSO data)
    {
        if (data == null) return;
        enemyData = data;
        enemyName = data.enemyName;
        baseMaxHealth = data.maxHealth;
        maxHealth = data.maxHealth;
        currentHealth = data.maxHealth;
        baseMoveSpeed = data.moveSpeed;
        moveSpeed = data.moveSpeed;
        touchDamage = data.touchDamage;
        damageCooldown = data.damageCooldown;
        expReward = data.expReward;
        healthDropChance = data.healthDropChance;
        isElite = data.isElite;
        isBoss = data.isBoss;
        knockbackResistance = Mathf.Clamp01(data.knockbackResistance);
        deathDelay = Mathf.Max(0f, data.deathDelay);
        ignoreObstacles = data.ignoreObstacles;

        if (spriteRenderer != null)
        {
            if (data.defaultSprite != null) spriteRenderer.sprite = data.defaultSprite;
            spriteRenderer.color = data.tintColor;
            originalColor = data.tintColor;
        }

        transform.localScale = data.scale;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void SetStats(float hp, float speed, int damage, int exp, string name)
    {
        baseMaxHealth = hp;
        maxHealth = hp;
        currentHealth = hp;
        baseMoveSpeed = speed;
        moveSpeed = speed;
        touchDamage = damage;
        expReward = exp;
        enemyName = name;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void ApplyWaveMultipliers(float hpMult, float speedMult)
    {
        float safeHp = Mathf.Max(0.1f, hpMult);
        float safeSpd = Mathf.Max(0.1f, speedMult);

        if (baseMaxHealth <= 0f) baseMaxHealth = maxHealth;
        if (baseMoveSpeed <= 0f) baseMoveSpeed = moveSpeed;

        maxHealth = Mathf.Max(1f, baseMaxHealth * safeHp);
        currentHealth = maxHealth;
        moveSpeed = baseMoveSpeed * safeSpd;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void ApplySpeedMultiplier(float mult)
    {
        if (baseMoveSpeed <= 0f) baseMoveSpeed = moveSpeed;
        moveSpeed = baseMoveSpeed * Mathf.Max(0.1f, mult);
    }

    public void OnSpawnFromPool()
    {
        StopActiveCoroutines();

        if (enemyData != null)
        {
            baseMaxHealth = enemyData.maxHealth;
            baseMoveSpeed = enemyData.moveSpeed;
            maxHealth = baseMaxHealth;
            moveSpeed = baseMoveSpeed;
            isElite = enemyData.isElite;
            isBoss = enemyData.isBoss;
            knockbackResistance = Mathf.Clamp01(enemyData.knockbackResistance);
            deathDelay = Mathf.Max(0f, enemyData.deathDelay);
            ignoreObstacles = enemyData.ignoreObstacles;
        }
        else
        {
            if (baseMaxHealth <= 0f) baseMaxHealth = maxHealth;
            if (baseMoveSpeed <= 0f) baseMoveSpeed = moveSpeed;
            maxHealth = baseMaxHealth;
            moveSpeed = baseMoveSpeed;
        }

        isDead = false;
        ExternalMovementOverride = false;
        StatusSpeedMultiplier = 1f;
        StatusTint = Color.white;
        currentHealth = maxHealth;
        lastDamageTime = 0f;
        lastDamageSource = null;

        if (col != null) col.enabled = true;
        if (spriteRenderer != null) spriteRenderer.color = originalColor;
        if (golemAnimator != null) golemAnimator.ResetAnimator();
        if (bossBehavior != null) bossBehavior.ResetBehavior();
        StatusEffectController statusCtrl = ResolveStatusEffectController();
        if (statusCtrl != null) statusCtrl.ResetAllStatuses();

        FindPlayer();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void OnReturnToPool()
    {
        StopActiveCoroutines();
        isDead = true;
        ExternalMovementOverride = false;
        StatusSpeedMultiplier = 1f;
        StatusTint = Color.white;
        if (col != null) col.enabled = false;
        if (bossBehavior != null) bossBehavior.AbortImmediately();
        StatusEffectController statusCtrl = ResolveStatusEffectController();
        if (statusCtrl != null) statusCtrl.ResetAllStatuses();
        gameObject.SetActive(false);
    }

    public void RefreshVisualColor()
    {
        if (spriteRenderer != null && flashCoroutine == null)
        {
            spriteRenderer.color = originalColor * StatusTint;
        }
    }

    private void FindPlayer()
    {
        if (targetPlayer == null)
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo != null)
            {
                targetPlayer = playerGo.transform;
                playerStatus = playerGo.GetComponent<PlayerStatus>();
            }
        }
    }

    private void Update()
    {
        if (isDead || Time.timeScale <= 0.001f) return;

        if (targetPlayer == null)
        {
            FindPlayer();
            return;
        }

        if (ExternalMovementOverride)
        {
            return;
        }

        MoveTowardsPlayer();
    }

    private void MoveTowardsPlayer()
    {
        float effectiveSpeed = moveSpeed * Mathf.Clamp01(StatusSpeedMultiplier);
        if (effectiveSpeed <= 0.001f)
        {
            if (golemAnimator != null)
            {
                golemAnimator.SetMoving(false);
            }
            return;
        }

        Vector2 dir = (targetPlayer.position - transform.position);
        bool moved = false;
        if (dir.sqrMagnitude > 0.01f)
        {
            Vector2 moveDir = dir.normalized;
            float stepDistance = effectiveSpeed * Time.deltaTime;
            moved = true;

            if (!ignoreObstacles)
            {
                // Kiểm tra va chạm với vật cản tĩnh (Cây cối / Tảng đá)
                RaycastHit2D hit = Physics2D.CircleCast(transform.position, obstacleSlideRadius, moveDir, stepDistance);
                if (hit.collider != null && !hit.collider.isTrigger && hit.collider.CompareTag("Obstacle"))
                {
                    Vector2 normal = hit.normal;
                    Vector2 slideDir = new Vector2(-normal.y, normal.x);
                    if (Vector2.Dot(slideDir, moveDir) < 0f) slideDir = -slideDir;

                    transform.position += (Vector3)(slideDir * (effectiveSpeed * 0.85f * Time.deltaTime));
                }
                else
                {
                    transform.position += (Vector3)(moveDir * stepDistance);
                }
            }
            else
            {
                transform.position += (Vector3)(moveDir * stepDistance);
            }

            // Lật mặt quái theo hướng di chuyển
            if (spriteRenderer != null && Mathf.Abs(moveDir.x) > 0.05f)
            {
                spriteRenderer.flipX = (moveDir.x < 0f);
            }
        }

        if (golemAnimator != null)
        {
            golemAnimator.SetMoving(moved);
        }

        if (BossArenaController.Instance != null && BossArenaController.Instance.IsActive)
        {
            transform.position = BossArenaController.Instance.ClampPositionInside(transform.position, 0.55f);
        }

        if (clampToArena)
        {
            Vector3 pos = transform.position;
            float cX = Mathf.Clamp(pos.x, arenaMin.x, arenaMax.x);
            float cY = Mathf.Clamp(pos.y, arenaMin.y, arenaMax.y);
            if (cX != pos.x || cY != pos.y)
            {
                transform.position = new Vector3(cX, cY, pos.z);
            }
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (isDead || Time.timeScale <= 0.001f) return;

        if (collision.CompareTag("Player"))
        {
            if (Time.time >= lastDamageTime + damageCooldown)
            {
                lastDamageTime = Time.time;
                if (playerStatus != null)
                {
                    playerStatus.TakeDamage(touchDamage);
                }
            }
        }
    }

    public void TakeDamage(DamageInfo damage)
    {
        if (isDead) return;

        lastDamageSource = damage.Source;
        currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
        OnEnemyDamaged?.Invoke(transform.position, damage.Amount, damage.Type, damage.IsCrit);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        CombatEventBus.RaiseHit(new HitEventContext(damage.Source, gameObject, transform.position, damage.Amount, damage.Type, damage.IsCrit, damage.IsProjectileHit));

        if (golemAnimator != null)
        {
            golemAnimator.PlayHurt();
        }

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        if (gameObject.activeInHierarchy)
        {
            flashCoroutine = StartCoroutine(FlashRed());
        }

        // Đẩy lùi (Knockback có tính kháng đẩy lùi cho Elite/Boss)
        float knockbackScale = 1f - Mathf.Clamp01(knockbackResistance);
        if (damage.Knockback > 0f && knockbackScale > 0.001f)
        {
            transform.position += (Vector3)(damage.KnockbackDirection * (damage.Knockback * 0.06f * knockbackScale));
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
        else
        {
            StatusEffectController statusCtrl = ResolveStatusEffectController();
            if (statusCtrl != null)
            {
                statusCtrl.NotifyDamageTaken(damage.Amount, damage.Source, damage.Type);
            }
        }
    }

    private IEnumerator FlashRed()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = new Color(1f, 0.25f, 0.25f, 1f);
            yield return new WaitForSeconds(0.09f);
            spriteRenderer.color = originalColor * StatusTint;
        }
        flashCoroutine = null;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;
        ExternalMovementOverride = false;
        StatusSpeedMultiplier = 1f;
        StatusTint = Color.white;

        // Tắt ngay collider, dừng AI Boss & ẩn vòng cảnh báo để tránh Player dính sát thương trong deathDelay
        if (col != null) col.enabled = false;
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        if (spriteRenderer != null) spriteRenderer.color = originalColor;
        if (bossBehavior != null) bossBehavior.AbortImmediately();
        if (golemAnimator != null) golemAnimator.PlayDie();

        GameSessionData.EnemiesKilled++;

        // BẮN SỰ KIỆN ĐỂ THÀNH VIÊN 2 (OBJECT POOL) SINH ESSENCE/ITEM
        OnEnemyDied?.Invoke(transform.position, expReward, isElite);
        CombatEventBus.RaiseKill(new KillEventContext(lastDamageSource, gameObject, transform.position, expReward, isElite, isBoss));
        OnDeathStarted?.Invoke(this);

        StatusEffectController statusCtrl = ResolveStatusEffectController();
        if (statusCtrl != null) statusCtrl.ResetAllStatuses();

        if (deathDelay > 0.01f && gameObject.activeInHierarchy)
        {
            if (deathCoroutine != null)
            {
                StopCoroutine(deathCoroutine);
            }
            deathCoroutine = StartCoroutine(DelayedDeathReturnRoutine(deathDelay));
            return;
        }

        CompleteDeathAndReturn();
    }

    private StatusEffectController ResolveStatusEffectController()
    {
        if (statusEffectController == null)
        {
            statusEffectController = GetComponent<StatusEffectController>();
        }
        return statusEffectController;
    }

    private IEnumerator DelayedDeathReturnRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        deathCoroutine = null;
        CompleteDeathAndReturn();
    }

    private void CompleteDeathAndReturn()
    {
        OnDeathFinished?.Invoke(this);

        if (ObjectPoolManager.Instance != null)
        {
            ObjectPoolManager.Instance.Return(gameObject);
        }
        else
        {
            OnReturnToPool();
        }
    }

    private void StopActiveCoroutines()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        if (deathCoroutine != null)
        {
            StopCoroutine(deathCoroutine);
            deathCoroutine = null;
        }
    }
}
