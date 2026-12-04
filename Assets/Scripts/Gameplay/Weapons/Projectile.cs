using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour, IPoolable
{
    [Header("Chỉ số cơ bản")]
    [SerializeField] private float speed = 16f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private float knockback = 4f;
    [SerializeField] private int pierceCount = 1;
    [SerializeField] private DamageType damageType = DamageType.Physical;
    [SerializeField] private float lifetime = 2.5f;

    [Header("Hiệu ứng xoay khi bay")]
    public bool spinInFlight = false;
    [SerializeField] private float spinSpeed = 900f;

    private Vector2 moveDirection;
    private GameObject sourceOwner;
    private bool isCrit;
    private bool isInitialized = false;
    private float lifeTimer = 0f;
    private Collider2D col;

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    public void Initialize(
        Vector2 direction,
        float dmg,
        float spd,
        float kb,
        int pierce,
        DamageType type,
        GameObject owner,
        float maxRange = 15f,
        bool crit = false)
    {
        moveDirection = direction.normalized;
        damage = dmg;
        speed = spd;
        knockback = kb;
        pierceCount = Mathf.Max(1, pierce);
        damageType = type;
        sourceOwner = owner;
        isCrit = crit;
        lifetime = spd > 0.01f ? (maxRange / spd) : 2f;
        lifeTimer = 0f;
        isInitialized = true;

        if (col != null)
        {
            col.enabled = true;
            col.isTrigger = true;
        }

        // Xoay đạn theo hướng bắn ban đầu
        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void OnSpawnFromPool()
    {
        lifeTimer = 0f;
        isCrit = false;
        isInitialized = true;
        if (col != null)
        {
            col.enabled = true;
        }
    }

    public void OnReturnToPool()
    {
        isInitialized = false;
        if (col != null)
        {
            col.enabled = false;
        }
        gameObject.SetActive(false);
    }

    private void DeactivateOrDestroy()
    {
        // Nếu đối tượng được quản lý bởi Pool hoặc chỉ cần tắt để tái sử dụng
        OnReturnToPool();
    }

    private void Update()
    {
        if (!isInitialized) return;

        // Đếm thời gian sống của đạn theo tầm bắn
        lifeTimer += Time.deltaTime;
        if (lifeTimer >= lifetime)
        {
            DeactivateOrDestroy();
            return;
        }

        // Di chuyển đạn
        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);

        // Xoay tròn khi bay (nếu bật)
        if (spinInFlight)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Bỏ qua va chạm với Player hoặc các viên đạn đồng minh
        if (other.CompareTag("Player") || other.GetComponent<Projectile>() != null)
        {
            return;
        }

        // Kiểm tra đối tượng có thể nhận sát thương (Quái vật, Thùng, Boss...)
        IDamageable damageable = other.GetComponent<IDamageable>();
        if (damageable == null)
        {
            damageable = other.GetComponentInParent<IDamageable>();
        }

        if (damageable != null)
        {
            DamageInfo damageInfo = new DamageInfo(damage, damageType, knockback, moveDirection, sourceOwner, isCrit);
            damageable.TakeDamage(damageInfo);

            pierceCount--;
            if (pierceCount <= 0)
            {
                DeactivateOrDestroy();
            }
        }
        else if (!other.isTrigger && !other.CompareTag("Player") && !other.CompareTag("Pickup"))
        {
            // Trúng vật cản tĩnh (Cây cối / Đá / Tường)
            DeactivateOrDestroy();
        }
    }
}
