using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerStatus))]
public class PlayerDash : MonoBehaviour
{
    [Header("Dash Settings (Theo GDD)")]
    [SerializeField] private float dashSpeed = 22f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 3f;           // Cooldown 3s theo GDD
    [SerializeField] private float invincibleDuration = 0.5f;   // 0.5s i-frame theo GDD

    [Header("Lướt xuyên quái vật")]
    [SerializeField] private bool ignoreEnemyCollisionDuringDash = true;

    private Rigidbody2D rb;
    private PlayerController playerController;
    private PlayerStatus playerStatus;
    private Collider2D playerCollider;

    private bool isDashing = false;
    private bool canDash = true;

    public bool IsDashing => isDashing;
    public bool CanDash => canDash;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerController = GetComponent<PlayerController>();
        playerStatus = GetComponent<PlayerStatus>();
        playerCollider = GetComponent<Collider2D>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f || playerStatus.isDead) return;

        bool dashInput = false;

        // Spacebar hoặc nút bấm trên tay cầm
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            dashInput = true;
        }

        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
        {
            dashInput = true;
        }

        if (dashInput && canDash && !isDashing)
        {
            StartCoroutine(DashRoutine());
        }
    }

    private IEnumerator DashRoutine()
    {
        isDashing = true;
        canDash = false;

        playerController.CanMove = false;

        Vector2 dashDirection = playerController.Movement != Vector2.zero
            ? playerController.Movement
            : playerController.LastMoveDirection;

        // Bật i-frame bất tử
        playerStatus.IsInvincible = true;

        // Bỏ qua va chạm vật lý với Layer Enemy để lướt xuyên vòng vây
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        int playerLayer = gameObject.layer;
        if (ignoreEnemyCollisionDuringDash && enemyLayer != -1)
        {
            Physics2D.IgnoreLayerCollision(playerLayer, enemyLayer, true);
        }

        // Bắt đầu lướt
        rb.linearVelocity = dashDirection * dashSpeed;

        yield return new WaitForSeconds(dashDuration);

        isDashing = false;
        rb.linearVelocity = Vector2.zero;
        playerController.CanMove = true;

        // Phục hồi lại va chạm vật lý với Enemy
        if (ignoreEnemyCollisionDuringDash && enemyLayer != -1)
        {
            Physics2D.IgnoreLayerCollision(playerLayer, enemyLayer, false);
        }

        // Duy trì i-frame đủ 0.5s
        float remainingInvincibleTime = invincibleDuration - dashDuration;
        if (remainingInvincibleTime > 0)
        {
            yield return new WaitForSeconds(remainingInvincibleTime);
        }

        playerStatus.IsInvincible = false;

        // Đếm hồi chiêu 3s
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }
}
