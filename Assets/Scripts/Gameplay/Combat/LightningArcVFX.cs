using UnityEngine;

/// <summary>
/// Hiệu ứng tia sét ziczac bằng LineRenderer qua ObjectPoolManager (Zero-GC).
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class LightningArcVFX : MonoBehaviour, IPoolable
{
    private const int PointCount = 6;

    [SerializeField] private float defaultDuration = 0.14f;
    [SerializeField] private float jitterAmplitude = 0.22f;
    [SerializeField] private float lineWidth = 0.10f;

    private LineRenderer lineRenderer;
    private readonly Vector3[] arcPoints = new Vector3[PointCount];
    private Color baseColor = new Color(0.55f, 0.92f, 1f, 1f);
    private float duration;
    private float elapsed;
    private bool isActive;

    private void Awake()
    {
        EnsureLineRenderer();
    }

    public void OnSpawnFromPool()
    {
        EnsureLineRenderer();
        elapsed = 0f;
        isActive = false;
        if (lineRenderer != null)
        {
            lineRenderer.enabled = true;
        }
    }

    public void OnReturnToPool()
    {
        isActive = false;
        if (lineRenderer != null)
        {
            lineRenderer.enabled = false;
        }
        gameObject.SetActive(false);
    }

    public void Initialize(Vector3 startPos, Vector3 endPos, Color color, float customDuration = 0f)
    {
        EnsureLineRenderer();

        baseColor = color;
        duration = customDuration > 0.02f ? customDuration : defaultDuration;
        elapsed = 0f;
        isActive = true;

        Vector3 delta = endPos - startPos;
        float dist = delta.magnitude;
        Vector3 dir = dist > 0.001f ? delta / dist : Vector3.right;
        Vector3 perp = new Vector3(-dir.y, dir.x, 0f);

        arcPoints[0] = new Vector3(startPos.x, startPos.y, 0f);
        arcPoints[PointCount - 1] = new Vector3(endPos.x, endPos.y, 0f);

        for (int i = 1; i < PointCount - 1; i++)
        {
            float t = i / (float)(PointCount - 1);
            Vector3 basePt = Vector3.Lerp(arcPoints[0], arcPoints[PointCount - 1], t);
            float offset = Random.Range(-jitterAmplitude, jitterAmplitude);
            arcPoints[i] = basePt + perp * offset;
        }

        if (lineRenderer != null)
        {
            lineRenderer.positionCount = PointCount;
            lineRenderer.SetPositions(arcPoints);
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth * 0.7f;
            lineRenderer.startColor = baseColor;
            lineRenderer.endColor = baseColor;
            lineRenderer.enabled = true;
        }
    }

    private void Update()
    {
        if (!isActive)
        {
            return;
        }

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.02f, duration));

        if (lineRenderer != null)
        {
            Color c = baseColor;
            c.a = Mathf.Lerp(baseColor.a, 0f, t);
            lineRenderer.startColor = c;
            lineRenderer.endColor = c;
        }

        if (elapsed >= duration)
        {
            ReturnToPool();
        }
    }

    private void ReturnToPool()
    {
        if (!isActive)
        {
            return;
        }

        isActive = false;
        if (ObjectPoolManager.Instance != null)
        {
            ObjectPoolManager.Instance.Return(gameObject);
        }
        else
        {
            OnReturnToPool();
        }
    }

    private void EnsureLineRenderer()
    {
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
        }

        if (lineRenderer != null)
        {
            lineRenderer.useWorldSpace = true;
            lineRenderer.loop = false;
            lineRenderer.positionCount = PointCount;
            lineRenderer.sortingOrder = 15;
            if (lineRenderer.sharedMaterial == null)
            {
                Shader s = Shader.Find("Sprites/Default");
                if (s != null)
                {
                    lineRenderer.sharedMaterial = new Material(s);
                }
            }
        }
    }
}
