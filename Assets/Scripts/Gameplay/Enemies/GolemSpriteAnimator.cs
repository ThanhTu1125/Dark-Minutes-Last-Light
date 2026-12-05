using UnityEngine;

/// <summary>
/// Trình chạy hoạt ảnh frame-array Zero-GC cho Golem (Idle / Walk / Attack / Hurt / Die).
/// Tương thích ObjectPoolManager thông qua ResetAnimator().
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class GolemSpriteAnimator : MonoBehaviour
{
    public enum AnimState
    {
        Idle,
        Walk,
        Attack,
        Hurt,
        Die
    }

    [Header("Frame Rates (FPS)")]
    [SerializeField, Min(1f)] private float idleFps = 8f;
    [SerializeField, Min(1f)] private float walkFps = 10f;
    [SerializeField, Min(1f)] private float attackFps = 12f;
    [SerializeField, Min(1f)] private float hurtFps = 12f;
    [SerializeField, Min(1f)] private float dieFps = 11f;

    [Header("Sprite Sheets (Đã cắt chuẩn lưới 90x64)")]
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] walkFrames;
    [SerializeField] private Sprite[] attackFrames;
    [SerializeField] private Sprite[] hurtFrames;
    [SerializeField] private Sprite[] dieFrames;

    private SpriteRenderer spriteRenderer;
    private AnimState currentState = AnimState.Idle;
    private Sprite[] activeFrames;
    private int currentFrameIndex;
    private float frameTimer;
    private float currentFps = 8f;
    private bool isMoving;
    private bool isDeadState;
    private bool isOneShotLocked;

    public AnimState CurrentState => currentState;
    public bool IsAnimationPaused { get; set; }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        ApplyState(AnimState.Idle, resetFrame: true);
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f)
        {
            return;
        }

        if (IsAnimationPaused && !isDeadState)
        {
            return;
        }

        if (activeFrames == null || activeFrames.Length == 0)
        {
            return;
        }

        float step = 1f / Mathf.Max(1f, currentFps);
        frameTimer += Time.deltaTime;
        if (frameTimer < step)
        {
            return;
        }

        while (frameTimer >= step)
        {
            frameTimer -= step;
            AdvanceFrame();
        }
    }

    public void SetFrames(Sprite[] idle, Sprite[] walk, Sprite[] attack, Sprite[] hurt, Sprite[] die)
    {
        idleFrames = idle;
        walkFrames = walk;
        attackFrames = attack;
        hurtFrames = hurt;
        dieFrames = die;
        ApplyState(currentState, resetFrame: true);
    }

    public void ResetAnimator()
    {
        IsAnimationPaused = false;
        isDeadState = false;
        isOneShotLocked = false;
        isMoving = false;
        ApplyState(AnimState.Idle, resetFrame: true);
    }

    public void SetMoving(bool moving)
    {
        if (isMoving == moving)
        {
            return;
        }

        isMoving = moving;
        if (!isDeadState && !isOneShotLocked)
        {
            ApplyState(isMoving ? AnimState.Walk : AnimState.Idle, resetFrame: true);
        }
    }

    public void PlayAttack(float durationOverride = 0f)
    {
        if (isDeadState)
        {
            return;
        }

        isOneShotLocked = true;
        ApplyState(AnimState.Attack, resetFrame: true);

        if (durationOverride > 0.05f && activeFrames != null && activeFrames.Length > 0)
        {
            currentFps = Mathf.Max(4f, activeFrames.Length / durationOverride);
        }
    }

    public void PlayHurt()
    {
        if (isDeadState || currentState == AnimState.Attack)
        {
            return;
        }

        if (hurtFrames == null || hurtFrames.Length == 0)
        {
            return;
        }

        isOneShotLocked = true;
        ApplyState(AnimState.Hurt, resetFrame: true);
    }

    public void PlayDie()
    {
        isDeadState = true;
        isOneShotLocked = true;
        ApplyState(AnimState.Die, resetFrame: true);
    }

    private void AdvanceFrame()
    {
        if (activeFrames == null || activeFrames.Length == 0)
        {
            return;
        }

        if (currentState == AnimState.Die)
        {
            if (currentFrameIndex < activeFrames.Length - 1)
            {
                currentFrameIndex++;
                UpdateSprite();
            }
            return;
        }

        if (currentState == AnimState.Attack || currentState == AnimState.Hurt)
        {
            if (currentFrameIndex < activeFrames.Length - 1)
            {
                currentFrameIndex++;
                UpdateSprite();
            }
            else
            {
                isOneShotLocked = false;
                ApplyState(isMoving ? AnimState.Walk : AnimState.Idle, resetFrame: true);
            }
            return;
        }

        currentFrameIndex = (currentFrameIndex + 1) % activeFrames.Length;
        UpdateSprite();
    }

    private void ApplyState(AnimState nextState, bool resetFrame)
    {
        currentState = nextState;
        switch (nextState)
        {
            case AnimState.Walk:
                activeFrames = (walkFrames != null && walkFrames.Length > 0) ? walkFrames : idleFrames;
                currentFps = walkFps;
                break;
            case AnimState.Attack:
                activeFrames = (attackFrames != null && attackFrames.Length > 0) ? attackFrames : idleFrames;
                currentFps = attackFps;
                break;
            case AnimState.Hurt:
                activeFrames = (hurtFrames != null && hurtFrames.Length > 0) ? hurtFrames : idleFrames;
                currentFps = hurtFps;
                break;
            case AnimState.Die:
                activeFrames = (dieFrames != null && dieFrames.Length > 0) ? dieFrames : idleFrames;
                currentFps = dieFps;
                break;
            default:
                activeFrames = idleFrames;
                currentFps = idleFps;
                break;
        }

        if (resetFrame)
        {
            currentFrameIndex = 0;
            frameTimer = 0f;
            UpdateSprite();
        }
    }

    private void UpdateSprite()
    {
        if (spriteRenderer != null && activeFrames != null && activeFrames.Length > 0)
        {
            int idx = Mathf.Clamp(currentFrameIndex, 0, activeFrames.Length - 1);
            if (activeFrames[idx] != null)
            {
                spriteRenderer.sprite = activeFrames[idx];
            }
        }
    }
}
