using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerStatus))]
public class PlayerController : MonoBehaviour
{
    [Header("Di chuyển")]
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private float acceleration = 60f;
    [SerializeField] private float deceleration = 70f;

    [Header("Giới hạn Khu đất (Arena Bounds)")]
    [SerializeField] private bool clampToArena = true;
    [SerializeField] private Vector2 arenaMin = new Vector2(-14.2f, -11.2f);
    [SerializeField] private Vector2 arenaMax = new Vector2(14.2f, 11.2f);

    [Header("Khóa Đấu Trường Hình Tròn (BossPhase)")]
    [SerializeField] private float circularArenaPadding = 0.35f;

    private Rigidbody2D rb;
    private PlayerStatus playerStatus;

    private Vector2 movement;
    private Vector2 lastMoveDirection = Vector2.down;
    private Vector2 currentVelocity;
    private bool isCircularArenaLocked;
    private Vector2 circularArenaCenter;
    private float circularArenaRadius;

    public Vector2 Movement => movement;
    public Vector2 LastMoveDirection => lastMoveDirection;
    public bool IsCircularArenaLocked => isCircularArenaLocked;
    public Vector2 CircularArenaCenter => circularArenaCenter;
    public float CircularArenaRadius => circularArenaRadius;

    public bool CanMove { get; set; } = true;
    public float ExternalSpeedMultiplier { get; set; } = 1f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerStatus = GetComponent<PlayerStatus>();

        // Đảm bảo bật nội suy vật lý để camera follow và di chuyển mượt mà nhất
        if (rb != null)
        {
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f || !CanMove || playerStatus.isDead)
        {
            movement = Vector2.zero;
            return;
        }

        float moveX = 0f;
        float moveY = 0f;

        // Đọc phím từ New Input System (hỗ trợ cả WASD và phím mũi tên)
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX += 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveY += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveY -= 1f;
        }

        // Hỗ trợ Gamepad cần gạt trái nếu có cắm tay cầm
        if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.04f)
            {
                moveX = stick.x;
                moveY = stick.y;
            }
        }

        movement = new Vector2(moveX, moveY).normalized;

        if (movement != Vector2.zero)
        {
            lastMoveDirection = movement;
        }
    }

    private void FixedUpdate()
    {
        if (playerStatus.isDead)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (!CanMove)
        {
            // Giữ vận tốc Dash hoạt động, nhưng vẫn kẹp trong vòng khóa Boss (nếu đang bật)
            ApplyCircularArenaClamp();
            return;
        }

        float baseSpeed = playerStatus.EffectiveSpeed > 0f
            ? playerStatus.EffectiveSpeed
            : moveSpeed;
        float targetSpeed = baseSpeed * Mathf.Clamp(ExternalSpeedMultiplier, 0.1f, 2f);

        Vector2 targetVelocity = movement * targetSpeed;
        float accelRate = (movement.sqrMagnitude > 0.01f) ? acceleration : deceleration;

        // Nội suy gia tốc mượt mà, tránh bị khựng/giật khi bấm hoặc nhả phím
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, targetVelocity, accelRate * Time.fixedDeltaTime);

        // Giới hạn nhân vật luôn ở trong khu vực đất hiện tại thông qua Rigidbody2D position
        if (clampToArena)
        {
            Vector2 pos = rb.position;
            float cX = Mathf.Clamp(pos.x, arenaMin.x, arenaMax.x);
            float cY = Mathf.Clamp(pos.y, arenaMin.y, arenaMax.y);
            if (cX != pos.x || cY != pos.y)
            {
                rb.position = new Vector2(cX, cY);
                // Triệt tiêu vận tốc theo trục đang chạm biên để tránh bị rung giật vật lý
                Vector2 vel = rb.linearVelocity;
                if ((pos.x <= arenaMin.x && vel.x < 0) || (pos.x >= arenaMax.x && vel.x > 0)) vel.x = 0;
                if ((pos.y <= arenaMin.y && vel.y < 0) || (pos.y >= arenaMax.y && vel.y > 0)) vel.y = 0;
                rb.linearVelocity = vel;
            }
        }

        ApplyCircularArenaClamp();
    }

    public void SetArenaClampEnabled(bool enabled)
    {
        clampToArena = enabled;
    }

    public void SetCircularArenaLock(bool enabled, Vector2 center, float radius)
    {
        isCircularArenaLocked = enabled && radius > 0.5f;
        circularArenaCenter = center;
        circularArenaRadius = Mathf.Max(0f, radius);

        if (isCircularArenaLocked)
        {
            ApplyCircularArenaClamp();
        }
    }

    private void ApplyCircularArenaClamp()
    {
        if (!isCircularArenaLocked || rb == null)
        {
            return;
        }

        float maxRadius = Mathf.Max(0.5f, circularArenaRadius - circularArenaPadding);
        Vector2 offset = rb.position - circularArenaCenter;
        float sqrDist = offset.sqrMagnitude;
        float maxRadiusSqr = maxRadius * maxRadius;

        if (sqrDist > maxRadiusSqr)
        {
            float dist = Mathf.Sqrt(sqrDist);
            Vector2 outwardNormal = dist > 0.0001f ? offset / dist : Vector2.right;
            rb.position = circularArenaCenter + outwardNormal * maxRadius;

            Vector2 vel = rb.linearVelocity;
            float outwardVel = Vector2.Dot(vel, outwardNormal);
            if (outwardVel > 0f)
            {
                rb.linearVelocity = vel - outwardNormal * outwardVel;
            }
        }
    }

    private void OnDisable()
    {
        ExternalSpeedMultiplier = 1f;
    }

    public void StopMovement()
    {
        movement = Vector2.zero;
        ExternalSpeedMultiplier = 1f;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
    }
}
