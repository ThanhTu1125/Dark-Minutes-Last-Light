using UnityEngine;

/// <summary>
/// Quản lý vòng khóa đấu trường hình tròn bằng LineRenderer (Zero-GC) khi bước vào BossPhase.
/// Đồng thời khóa PlayerController bên trong bán kính và cung cấp helper kẹp vị trí Boss/Enemy.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class BossArenaController : MonoBehaviour
{
    public static BossArenaController Instance { get; private set; }

    [Header("Hiển thị Vòng Khóa (LineRenderer)")]
    [SerializeField, Range(24, 128)] private int segmentCount = 72;
    [SerializeField] private float lineWidth = 0.16f;
    [SerializeField] private Color ringColor = new Color(1f, 0.35f, 0.12f, 0.92f);
    [SerializeField] private int sortingOrder = 5;
    [SerializeField] private float pulseSpeed = 3.2f;
    [SerializeField] private float pulseWidthAmplitude = 0.03f;

    [Header("Tham chiếu Player (Tự tìm nếu trống)")]
    [SerializeField] private PlayerController playerController;

    private LineRenderer lineRenderer;
    private Vector3[] ringPoints;
    private bool isActive;
    private Vector2 arenaCenter;
    private float arenaRadius;
    private float pulseTimer;

    public bool IsActive => isActive;
    public Vector2 Center => arenaCenter;
    public float Radius => arenaRadius;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureLineRenderer();
        PreallocatePoints();
        HideLineRenderer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!isActive || lineRenderer == null || !lineRenderer.enabled)
        {
            return;
        }

        pulseTimer += Time.deltaTime * pulseSpeed;
        float sinVal = Mathf.Sin(pulseTimer);

        float width = Mathf.Max(0.05f, lineWidth + sinVal * pulseWidthAmplitude);
        lineRenderer.startWidth = width;
        lineRenderer.endWidth = width;

        Color c = ringColor;
        c.a = Mathf.Clamp01(ringColor.a * (0.82f + 0.18f * sinVal));
        lineRenderer.startColor = c;
        lineRenderer.endColor = c;
    }

    public void ActivateArena(Vector2 center, float radius)
    {
        EnsureLineRenderer();
        PreallocatePoints();

        arenaCenter = center;
        arenaRadius = Mathf.Max(2f, radius);
        isActive = true;
        pulseTimer = 0f;

        UpdateRingPositions();

        if (lineRenderer != null)
        {
            lineRenderer.enabled = true;
        }

        ResolvePlayerController();
        if (playerController != null)
        {
            playerController.SetCircularArenaLock(true, arenaCenter, arenaRadius);
        }
    }

    public void DeactivateArena()
    {
        isActive = false;
        arenaRadius = 0f;
        HideLineRenderer();

        ResolvePlayerController();
        if (playerController != null)
        {
            playerController.SetCircularArenaLock(false, Vector2.zero, 0f);
        }
    }

    public Vector3 ClampPositionInside(Vector3 worldPos, float padding = 0.4f)
    {
        if (!isActive || arenaRadius <= 0.5f)
        {
            return worldPos;
        }

        float maxR = Mathf.Max(0.5f, arenaRadius - padding);
        Vector2 offset = (Vector2)worldPos - arenaCenter;
        float sqrDist = offset.sqrMagnitude;
        if (sqrDist > maxR * maxR)
        {
            float dist = Mathf.Sqrt(sqrDist);
            Vector2 dir = dist > 0.0001f ? offset / dist : Vector2.right;
            Vector2 clamped = arenaCenter + dir * maxR;
            return new Vector3(clamped.x, clamped.y, worldPos.z);
        }

        return worldPos;
    }

    private void ResolvePlayerController()
    {
        if (playerController == null)
        {
            playerController = FindFirstObjectByType<PlayerController>();
        }
    }

    private void EnsureLineRenderer()
    {
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
        }

        if (lineRenderer == null)
        {
            lineRenderer = gameObject.AddComponent<LineRenderer>();
        }

        lineRenderer.loop = true;
        lineRenderer.useWorldSpace = true;
        lineRenderer.sortingOrder = sortingOrder;
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;
        lineRenderer.startColor = ringColor;
        lineRenderer.endColor = ringColor;
        lineRenderer.numCapVertices = 2;
        lineRenderer.numCornerVertices = 2;

        if (lineRenderer.sharedMaterial == null)
        {
            Shader defaultShader = Shader.Find("Sprites/Default");
            if (defaultShader != null)
            {
                lineRenderer.sharedMaterial = new Material(defaultShader);
            }
        }
    }

    private void PreallocatePoints()
    {
        int count = Mathf.Clamp(segmentCount, 24, 128);
        if (ringPoints == null || ringPoints.Length != count)
        {
            ringPoints = new Vector3[count];
        }

        if (lineRenderer != null)
        {
            lineRenderer.positionCount = count;
        }
    }

    private void UpdateRingPositions()
    {
        if (lineRenderer == null || ringPoints == null)
        {
            return;
        }

        int count = ringPoints.Length;
        float step = (Mathf.PI * 2f) / count;
        for (int i = 0; i < count; i++)
        {
            float angle = i * step;
            ringPoints[i] = new Vector3(
                arenaCenter.x + Mathf.Cos(angle) * arenaRadius,
                arenaCenter.y + Mathf.Sin(angle) * arenaRadius,
                0f
            );
        }

        lineRenderer.positionCount = count;
        lineRenderer.SetPositions(ringPoints);
    }

    private void HideLineRenderer()
    {
        if (lineRenderer != null)
        {
            lineRenderer.enabled = false;
        }
    }
}
