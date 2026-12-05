using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lắng nghe EnemyController.OnEnemyDamaged để sinh FloatingDamageText từ ObjectPoolManager.
/// Bộ đệm màu được xây dựng 1 lần ở Awake() để tránh cấp phát chuỗi ở runtime.
/// </summary>
public class DamageTextManager : MonoBehaviour
{
    public static DamageTextManager Instance { get; private set; }

    [Header("Tham chiếu Hệ thống")]
    [SerializeField] private ObjectPoolManager poolManager;
    [SerializeField] private GameObject damageTextPrefab;

    [Header("Cấu hình Hiển thị")]
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.55f, 0f);
    [SerializeField] private float positionJitter = 0.2f;

    [Header("Bảng Màu Sát Thương")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color critColor = new Color(1f, 0.88f, 0.2f, 1f);
    [SerializeField] private Color fireColor = new Color(1f, 0.45f, 0.15f, 1f);
    [SerializeField] private Color iceColor = new Color(0.35f, 0.88f, 1f, 1f);
    [SerializeField] private Color lightningColor = new Color(0.65f, 0.92f, 1f, 1f);
    [SerializeField] private Color curseVoidColor = new Color(0.82f, 0.42f, 1f, 1f);
    [SerializeField] private Color poisonColor = new Color(0.45f, 1f, 0.45f, 1f);

    private readonly Dictionary<DamageType, Color> typeColorCache = new Dictionary<DamageType, Color>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveReferences();
        BuildColorCache();
    }

    private void OnEnable()
    {
        ResolveReferences();
        EnemyController.OnEnemyDamaged += HandleEnemyDamaged;
    }

    private void OnDisable()
    {
        EnemyController.OnEnemyDamaged -= HandleEnemyDamaged;
    }

    private void OnDestroy()
    {
        EnemyController.OnEnemyDamaged -= HandleEnemyDamaged;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ShowDamage(Vector3 worldPos, float amount, DamageType damageType, bool isCrit = false)
    {
        if (damageTextPrefab == null || amount <= 0f)
        {
            return;
        }

        ResolveReferences();
        Vector3 spawnPos = ComputeSpawnPosition(worldPos);

        GameObject go = poolManager != null
            ? poolManager.Spawn(damageTextPrefab, spawnPos, Quaternion.identity)
            : Instantiate(damageTextPrefab, spawnPos, Quaternion.identity);

        if (go == null)
        {
            return;
        }

        FloatingDamageText textComp = go.GetComponent<FloatingDamageText>();
        if (textComp != null)
        {
            Color color = isCrit ? critColor : GetColorForDamageType(damageType);
            textComp.SetupNumeric(amount, color, isCrit);
        }
    }

    public void ShowStatusText(Vector3 worldPos, string label, Color color, float scaleMultiplier = 1.15f)
    {
        ShowCustomText(worldPos, label, color, scaleMultiplier);
    }

    public void ShowCustomText(Vector3 worldPos, string message, Color color, float scaleMultiplier = 1f)
    {
        if (damageTextPrefab == null || string.IsNullOrEmpty(message))
        {
            return;
        }

        ResolveReferences();
        Vector3 spawnPos = ComputeSpawnPosition(worldPos);

        GameObject go = poolManager != null
            ? poolManager.Spawn(damageTextPrefab, spawnPos, Quaternion.identity)
            : Instantiate(damageTextPrefab, spawnPos, Quaternion.identity);

        if (go == null)
        {
            return;
        }

        FloatingDamageText textComp = go.GetComponent<FloatingDamageText>();
        if (textComp != null)
        {
            textComp.SetupCustomText(message, color, scaleMultiplier);
        }
    }

    private void HandleEnemyDamaged(Vector3 position, float amount, DamageType type, bool isCrit)
    {
        ShowDamage(position, amount, type, isCrit);
    }

    private Vector3 ComputeSpawnPosition(Vector3 worldPos)
    {
        float rx = UnityEngine.Random.Range(-positionJitter, positionJitter);
        float ry = UnityEngine.Random.Range(0f, positionJitter);
        return new Vector3(worldPos.x + spawnOffset.x + rx, worldPos.y + spawnOffset.y + ry, 0f);
    }

    private void BuildColorCache()
    {
        typeColorCache.Clear();
        Array values = Enum.GetValues(typeof(DamageType));
        for (int i = 0; i < values.Length; i++)
        {
            DamageType dt = (DamageType)values.GetValue(i);
            string upper = dt.ToString().ToUpperInvariant();

            if (upper.Contains("FIRE") || upper.Contains("BURN"))
                typeColorCache[dt] = fireColor;
            else if (upper.Contains("ICE") || upper.Contains("FROST") || upper.Contains("WATER") || upper.Contains("COLD"))
                typeColorCache[dt] = iceColor;
            else if (upper.Contains("LIGHT") || upper.Contains("ELECTR") || upper.Contains("SHOCK"))
                typeColorCache[dt] = lightningColor;
            else if (upper.Contains("VOID") || upper.Contains("CURSE") || upper.Contains("MAGIC") || upper.Contains("SHADOW") || upper.Contains("DARK"))
                typeColorCache[dt] = curseVoidColor;
            else if (upper.Contains("POISON") || upper.Contains("TOXIC") || upper.Contains("ACID"))
                typeColorCache[dt] = poisonColor;
            else
                typeColorCache[dt] = normalColor;
        }
    }

    private Color GetColorForDamageType(DamageType type)
    {
        return typeColorCache.TryGetValue(type, out Color c) ? c : normalColor;
    }

    private void ResolveReferences()
    {
        if (poolManager == null)
        {
            poolManager = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance
                : FindFirstObjectByType<ObjectPoolManager>();
        }
    }
}
