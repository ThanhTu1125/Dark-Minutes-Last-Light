using UnityEngine;

/// <summary>
/// Hành vi AI Zero-GC cho Golem (Blue Elite & Orange Final Boss) dùng State Machine + Timer.
/// - Ground Slam có vòng cảnh báo (LineRenderer con tái sử dụng).
/// - Final Boss khi dưới 50% HP kích hoạt Phase 2 (Enrage): tăng tốc, giảm cooldown, mở khóa Charge Lunge.
/// </summary>
[RequireComponent(typeof(EnemyController))]
public class GolemBossBehavior : MonoBehaviour
{
    private enum BehaviorState
    {
        Chasing,
        SlamTelegraph,
        SlamRecovery,
        ChargeWindup,
        Charging
    }

    [Header("Loại Golem")]
    [SerializeField] private bool isFinalBoss = false;

    [Header("Ground Slam (Đập Đất)")]
    [SerializeField] private float slamTriggerRange = 2.6f;
    [SerializeField] private float slamRadius = 2.9f;
    [SerializeField] private float slamTelegraphDuration = 0.72f;
    [SerializeField] private float slamRecoveryDuration = 0.42f;
    [SerializeField] private float slamCooldown = 4.0f;
    [SerializeField] private int slamDamage = 1;
    [SerializeField] private Color slamTelegraphColor = new Color(1f, 0.22f, 0.16f, 0.9f);

    [Header("Phase 2 Enrage & Charge (Chỉ Final Boss)")]
    [SerializeField, Range(0.1f, 0.9f)] private float enrageHealthRatio = 0.5f;
    [SerializeField] private float enrageSpeedMultiplier = 1.25f;
    [SerializeField] private float enrageCooldownMultiplier = 0.72f;
    [SerializeField] private float chargeMinRange = 3.5f;
    [SerializeField] private float chargeCooldown = 6.2f;
    [SerializeField] private float chargeWindupDuration = 0.35f;
    [SerializeField] private float chargeDuration = 0.55f;
    [SerializeField] private float chargeSpeed = 7.2f;

    [Header("Vòng Cảnh Báo (Tự tìm hoặc tạo sẵn)")]
    [SerializeField] private LineRenderer telegraphRing;
    [SerializeField, Range(16, 64)] private int telegraphSegments = 48;

    private EnemyController enemy;
    private GolemSpriteAnimator golemAnimator;
    private SpriteRenderer spriteRenderer;

    private BehaviorState currentState = BehaviorState.Chasing;
    private float stateTimer;
    private float slamCooldownTimer;
    private float chargeCooldownTimer;
    private bool isEnraged;
    private bool chainSlamAfterCharge;
    private Vector2 chargeDirection = Vector2.right;
    private Vector3[] ringPoints;

    public bool IsEnraged => isEnraged;
    public bool IsTelegraphRingEnabled => telegraphRing != null && telegraphRing.enabled;

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();
        golemAnimator = GetComponent<GolemSpriteAnimator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        EnsureTelegraphRing();
        HideTelegraphRing();
    }

    private void OnDisable()
    {
        HideTelegraphRing();
    }

    private void Update()
    {
        if (enemy == null || enemy.IsDead || enemy.IsFrozen || Time.timeScale <= 0.001f)
        {
            return;
        }

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            return;
        }

        Transform player = enemy.TargetPlayer;
        if (player == null)
        {
            return;
        }

        CheckPhase2Enrage();

        if (slamCooldownTimer > 0f)
        {
            slamCooldownTimer -= Time.deltaTime;
        }

        if (chargeCooldownTimer > 0f)
        {
            chargeCooldownTimer -= Time.deltaTime;
        }

        switch (currentState)
        {
            case BehaviorState.Chasing:
                UpdateChasing(player);
                break;
            case BehaviorState.SlamTelegraph:
                UpdateSlamTelegraph(player);
                break;
            case BehaviorState.SlamRecovery:
                UpdateSlamRecovery();
                break;
            case BehaviorState.ChargeWindup:
                UpdateChargeWindup(player);
                break;
            case BehaviorState.Charging:
                UpdateCharging();
                break;
        }
    }

    public void ResetBehavior()
    {
        currentState = BehaviorState.Chasing;
        stateTimer = 0f;
        slamCooldownTimer = 1.2f;
        chargeCooldownTimer = 2.5f;
        isEnraged = false;
        chainSlamAfterCharge = false;
        if (enemy != null)
        {
            enemy.ExternalMovementOverride = false;
            enemy.ApplySpeedMultiplier(1f);
        }
        HideTelegraphRing();
    }

    public void AbortImmediately()
    {
        currentState = BehaviorState.Chasing;
        stateTimer = 0f;
        chainSlamAfterCharge = false;
        if (enemy != null)
        {
            enemy.ExternalMovementOverride = false;
        }
        HideTelegraphRing();
    }

    private void UpdateChasing(Transform player)
    {
        float dist = Vector2.Distance(transform.position, player.position);

        if (isFinalBoss && isEnraged && chargeCooldownTimer <= 0f && dist >= chargeMinRange)
        {
            StartChargeWindup(player);
            return;
        }

        if (slamCooldownTimer <= 0f && dist <= slamTriggerRange)
        {
            StartSlamTelegraph(player, slamTelegraphDuration);
        }
    }

    private void StartSlamTelegraph(Transform player, float customTelegraphDuration)
    {
        currentState = BehaviorState.SlamTelegraph;
        stateTimer = Mathf.Max(0.25f, customTelegraphDuration);
        chainSlamAfterCharge = false;

        if (enemy != null)
        {
            enemy.ExternalMovementOverride = true;
        }

        FaceTarget(player.position);

        if (golemAnimator != null)
        {
            golemAnimator.SetMoving(false);
            golemAnimator.PlayAttack(stateTimer + slamRecoveryDuration);
        }

        ShowTelegraphRing(slamRadius * 0.25f);
    }

    private void UpdateSlamTelegraph(Transform player)
    {
        stateTimer -= Time.deltaTime;
        float total = Mathf.Max(0.25f, slamTelegraphDuration);
        float progress = Mathf.Clamp01(1f - (stateTimer / total));
        float visualRadius = Mathf.Lerp(slamRadius * 0.25f, slamRadius, progress);
        ShowTelegraphRing(visualRadius);

        if (stateTimer <= 0f)
        {
            HideTelegraphRing();
            ExecuteSlamHit(player);
            currentState = BehaviorState.SlamRecovery;
            stateTimer = slamRecoveryDuration;
            slamCooldownTimer = GetEffectiveSlamCooldown();
        }
    }

    private void UpdateSlamRecovery()
    {
        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            currentState = BehaviorState.Chasing;
            if (enemy != null)
            {
                enemy.ExternalMovementOverride = false;
            }
        }
    }

    private void StartChargeWindup(Transform player)
    {
        currentState = BehaviorState.ChargeWindup;
        stateTimer = chargeWindupDuration;
        chainSlamAfterCharge = true;

        if (enemy != null)
        {
            enemy.ExternalMovementOverride = true;
        }

        Vector2 dir = (player.position - transform.position);
        chargeDirection = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.right;
        FaceTarget(player.position);

        if (golemAnimator != null)
        {
            golemAnimator.SetMoving(false);
        }
    }

    private void UpdateChargeWindup(Transform player)
    {
        Vector2 dir = (player.position - transform.position);
        if (dir.sqrMagnitude > 0.001f)
        {
            chargeDirection = dir.normalized;
            FaceTarget(player.position);
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            currentState = BehaviorState.Charging;
            stateTimer = chargeDuration;
            chargeCooldownTimer = chargeCooldown * (isEnraged ? enrageCooldownMultiplier : 1f);
            if (golemAnimator != null)
            {
                golemAnimator.SetMoving(true);
            }
        }
    }

    private void UpdateCharging()
    {
        transform.position += (Vector3)(chargeDirection * (chargeSpeed * Time.deltaTime));

        if (BossArenaController.Instance != null && BossArenaController.Instance.IsActive)
        {
            transform.position = BossArenaController.Instance.ClampPositionInside(transform.position, 0.55f);
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (chainSlamAfterCharge && enemy != null && enemy.TargetPlayer != null)
            {
                StartSlamTelegraph(enemy.TargetPlayer, Mathf.Min(slamTelegraphDuration, 0.52f));
            }
            else
            {
                currentState = BehaviorState.Chasing;
                if (enemy != null)
                {
                    enemy.ExternalMovementOverride = false;
                }
            }
        }
    }

    private void ExecuteSlamHit(Transform player)
    {
        if (player == null || enemy == null || enemy.IsDead)
        {
            return;
        }

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist <= slamRadius)
        {
            PlayerStatus playerStatus = enemy.TargetPlayerStatus != null
                ? enemy.TargetPlayerStatus
                : player.GetComponent<PlayerStatus>();

            if (playerStatus != null)
            {
                playerStatus.TakeDamage(Mathf.Max(1, slamDamage));
            }
        }
    }

    private void CheckPhase2Enrage()
    {
        if (!isFinalBoss || isEnraged || enemy == null || enemy.MaxHealth <= 0f)
        {
            return;
        }

        if ((enemy.CurrentHealth / enemy.MaxHealth) <= enrageHealthRatio)
        {
            isEnraged = true;
            enemy.ApplySpeedMultiplier(enrageSpeedMultiplier);

            HUDController hud = FindFirstObjectByType<HUDController>();
            if (hud != null)
            {
                hud.ShowAnnouncement("⚠ SOLAR GOLEM CUỒNG NỘ (PHASE 2)! ⚠", new Color(1f, 0.4f, 0.1f, 1f), 3.2f);
            }
        }
    }

    private float GetEffectiveSlamCooldown()
    {
        return slamCooldown * (isEnraged ? enrageCooldownMultiplier : 1f);
    }

    private void FaceTarget(Vector3 targetPos)
    {
        if (spriteRenderer != null)
        {
            float dx = targetPos.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
            {
                spriteRenderer.flipX = dx < 0f;
            }
        }
    }

    private void EnsureTelegraphRing()
    {
        if (telegraphRing == null)
        {
            Transform child = transform.Find("SlamTelegraphRing");
            if (child != null)
            {
                telegraphRing = child.GetComponent<LineRenderer>();
            }
            else
            {
                GameObject ringGo = new GameObject("SlamTelegraphRing");
                ringGo.transform.SetParent(transform, false);
                telegraphRing = ringGo.AddComponent<LineRenderer>();
            }
        }

        int count = Mathf.Clamp(telegraphSegments, 16, 64);
        if (ringPoints == null || ringPoints.Length != count)
        {
            ringPoints = new Vector3[count];
        }

        if (telegraphRing != null)
        {
            telegraphRing.loop = true;
            telegraphRing.useWorldSpace = true;
            telegraphRing.positionCount = count;
            telegraphRing.startWidth = 0.1f;
            telegraphRing.endWidth = 0.1f;
            telegraphRing.startColor = slamTelegraphColor;
            telegraphRing.endColor = slamTelegraphColor;
            telegraphRing.sortingOrder = 4;

            if (telegraphRing.sharedMaterial == null)
            {
                Shader s = Shader.Find("Sprites/Default");
                if (s != null)
                {
                    telegraphRing.sharedMaterial = new Material(s);
                }
            }
        }
    }

    private void ShowTelegraphRing(float radius)
    {
        EnsureTelegraphRing();
        if (telegraphRing == null || ringPoints == null)
        {
            return;
        }

        Vector3 center = transform.position;
        int count = ringPoints.Length;
        float step = (Mathf.PI * 2f) / count;
        for (int i = 0; i < count; i++)
        {
            float angle = i * step;
            ringPoints[i] = new Vector3(
                center.x + Mathf.Cos(angle) * radius,
                center.y + Mathf.Sin(angle) * radius,
                0f
            );
        }

        telegraphRing.positionCount = count;
        telegraphRing.SetPositions(ringPoints);
        if (!telegraphRing.enabled)
        {
            telegraphRing.enabled = true;
        }
    }

    private void HideTelegraphRing()
    {
        if (telegraphRing != null)
        {
            telegraphRing.enabled = false;
        }
    }
}
