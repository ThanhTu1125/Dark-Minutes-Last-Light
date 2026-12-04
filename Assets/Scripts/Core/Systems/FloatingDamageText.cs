using TMPro;
using UnityEngine;

/// <summary>
/// Số sát thương bay lên dùng TextMeshPro World Space và ObjectPoolManager (IPoolable).
/// Tối ưu Zero-Allocation bằng SetText() để chịu tải hàng trăm hit mỗi giây.
/// </summary>
[RequireComponent(typeof(TextMeshPro))]
public class FloatingDamageText : MonoBehaviour, IPoolable
{
    [Header("Thông số Hiệu ứng")]
    [SerializeField] private float lifetime = 0.65f;
    [SerializeField] private float floatSpeed = 1.6f;
    [SerializeField] private float horizontalSpread = 0.45f;
    [SerializeField] private float popScaleMultiplier = 1.25f;
    [SerializeField] private float popDuration = 0.12f;

    private TextMeshPro tmp;
    private MeshRenderer meshRenderer;
    private float elapsed;
    private Vector3 moveVelocity;
    private Vector3 baseScale = Vector3.one;
    private Color baseColor = Color.white;
    private bool isActive;

    private void Awake()
    {
        tmp = GetComponent<TextMeshPro>();
        meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.sortingOrder = 50;
        }
    }

    public void OnSpawnFromPool()
    {
        elapsed = 0f;
        isActive = true;
        transform.localScale = Vector3.one;
    }

    public void OnReturnToPool()
    {
        isActive = false;
        gameObject.SetActive(false);
    }

    public void SetupNumeric(float damageAmount, Color color, bool isCrit)
    {
        if (tmp == null) tmp = GetComponent<TextMeshPro>();

        int displayValue = Mathf.Max(1, Mathf.RoundToInt(damageAmount));
        if (isCrit)
        {
            tmp.SetText("{0}!", displayValue);
        }
        else
        {
            tmp.SetText("{0}", displayValue);
        }

        ApplyVisualConfig(color, isCrit ? 1.35f : 1f);
    }

    public void SetupCustomText(string text, Color color, float scaleMultiplier = 1f)
    {
        if (tmp == null) tmp = GetComponent<TextMeshPro>();
        tmp.text = text;
        ApplyVisualConfig(color, scaleMultiplier);
    }

    private void ApplyVisualConfig(Color color, float scaleMultiplier)
    {
        baseColor = color;
        baseScale = Vector3.one * Mathf.Max(0.4f, scaleMultiplier);

        if (tmp != null)
        {
            tmp.color = baseColor;
        }

        elapsed = 0f;
        isActive = true;
        float randomX = Random.Range(-horizontalSpread, horizontalSpread);
        moveVelocity = new Vector3(randomX, floatSpeed, 0f);
        transform.localScale = baseScale * popScaleMultiplier;
    }

    private void Update()
    {
        if (!isActive)
        {
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        elapsed += dt;
        float normalizedTime = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, lifetime));

        // Giảm dần tốc độ bay lên theo thời gian
        transform.position += moveVelocity * ((1f - normalizedTime * 0.5f) * dt);

        // Hiệu ứng nảy nhẹ lúc vừa hiện
        if (elapsed < popDuration)
        {
            float popT = elapsed / Mathf.Max(0.01f, popDuration);
            transform.localScale = Vector3.Lerp(baseScale * popScaleMultiplier, baseScale, popT);
        }
        else
        {
            transform.localScale = baseScale;
        }

        // Mờ dần trong 40% thời gian cuối
        if (tmp != null && normalizedTime > 0.6f)
        {
            float fadeT = (normalizedTime - 0.6f) / 0.4f;
            Color c = baseColor;
            c.a = Mathf.Lerp(baseColor.a, 0f, fadeT);
            tmp.color = c;
        }

        if (elapsed >= lifetime)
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

        if (ObjectPoolManager.Instance != null)
        {
            ObjectPoolManager.Instance.Return(gameObject);
        }
        else
        {
            OnReturnToPool();
        }
    }
}
