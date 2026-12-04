using System;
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
    public string enemyName = "Shadow Beast";

    [Header("Giới hạn di chuyển")]
    [SerializeField] private bool clampToArena = false; // Mặc định tắt để hỗ trợ map mở
    [SerializeField] private Vector2 arenaMin = new Vector2(-20f, -20f);
    [SerializeField] private Vector2 arenaMax = new Vector2(20f, 20f);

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

    public bool IsDead => isDead;
    public bool IsElite => isElite;

    // EVENT KẾT NỐI VỚI THÀNH VIÊN 2 (OBJECT POOL & ESSENCE DROP)
    public static event Action<Vector3, int, bool> OnEnemyDied;
    public static event Action<Vector3, float, DamageType, bool> OnEnemyDamaged;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        if (enemyData != null)
        {
            ApplyData(enemyData);
        }
        else
        {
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
        maxHealth = data.maxHealth;
        currentHealth = data.maxHealth;
        moveSpeed = data.moveSpeed;
        touchDamage = data.touchDamage;
        damageCooldown = data.damageCooldown;
        expReward = data.expReward;
        healthDropChance = data.healthDropChance;
        isElite = data.isElite;

        if (spriteRenderer != null)
        {
            if (data.defaultSprite != null) spriteRenderer.sprite = data.defaultSprite;
            spriteRenderer.color = data.tintColor;
            originalColor = data.tintColor;
        }

        transform.localScale = data.scale;
    }

    public void SetStats(float hp, float speed, int damage, int exp, string name)
    {
        maxHealth = hp;
        currentHealth = hp;
        moveSpeed = speed;
        touchDamage = damage;
        expReward = exp;
        enemyName = name;
    }

    public void OnSpawnFromPool()
    {
        isDead = false;
        currentHealth = maxHealth;
        lastDamageTime = 0f;
        lastDamageSource = null;

        if (col != null) col.enabled = true;
        if (spriteRenderer != null) spriteRenderer.color = originalColor;

        FindPlayer();
    }

    public void OnReturnToPool()
    {
        isDead = true;
        if (col != null) col.enabled = false;
        gameObject.SetActive(false);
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

        MoveTowardsPlayer();
    }

    private void MoveTowardsPlayer()
    {
        Vector2 dir = (targetPlayer.position - transform.position);
        if (dir.sqrMagnitude > 0.01f)
        {
            Vector2 moveDir = dir.normalized;
            float stepDistance = moveSpeed * Time.deltaTime;

            // Kiểm tra va chạm với vật cản tĩnh (Cây cối / Tảng đá)
            RaycastHit2D hit = Physics2D.CircleCast(transform.position, 0.22f, moveDir, stepDistance);
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.CompareTag("Obstacle"))
            {
                Vector2 normal = hit.normal;
                Vector2 slideDir = new Vector2(-normal.y, normal.x);
                if (Vector2.Dot(slideDir, moveDir) < 0f) slideDir = -slideDir;

                transform.position += (Vector3)(slideDir * (moveSpeed * 0.85f * Time.deltaTime));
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
        currentHealth -= damage.Amount;
        OnEnemyDamaged?.Invoke(transform.position, damage.Amount, damage.Type, damage.IsCrit);
        CombatEventBus.RaiseHit(new HitEventContext(damage.Source, gameObject, transform.position, damage.Amount, damage.Type, damage.IsCrit, true));

        StopAllCoroutines();
        StartCoroutine(FlashRed());

        // Đẩy lùi (Knockback)
        if (damage.Knockback > 0f)
        {
            transform.position += (Vector3)(damage.KnockbackDirection * (damage.Knockback * 0.06f));
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private IEnumerator FlashRed()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = new Color(1f, 0.25f, 0.25f, 1f);
            yield return new WaitForSeconds(0.09f);
            spriteRenderer.color = originalColor;
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        GameSessionData.EnemiesKilled++;

        // BẮN SỰ KIỆN ĐỂ THÀNH VIÊN 2 (OBJECT POOL) SINH ESSENCE/ITEM
        OnEnemyDied?.Invoke(transform.position, expReward, isElite);
        CombatEventBus.RaiseKill(new KillEventContext(lastDamageSource, gameObject, transform.position, expReward, isElite, false));

        // Trả quái về Object Pool
        OnReturnToPool();
    }
}
