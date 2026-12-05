using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Quản lý thanh máu Boss trên HUD (BossHealthBar_Panel) với lớp catch-up mượt mà (Zero-GC).
/// </summary>
public class BossHealthBarUI : MonoBehaviour
{
    [Header("Tham chiếu UI")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TextMeshProUGUI bossNameText;
    [SerializeField] private TextMeshProUGUI bossHpText;
    [SerializeField] private Image hpFillImage;
    [SerializeField] private Image delayedFillImage;

    [Header("Hiệu ứng Thanh Máu")]
    [SerializeField] private float delayedLerpSpeed = 4.5f;

    private EnemyController boundBoss;
    private float targetFill = 1f;

    public bool IsVisible => panelRoot != null && panelRoot.activeSelf;

    private void Awake()
    {
        EnsureFillSprite(hpFillImage);
        EnsureFillSprite(delayedFillImage);

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private static void EnsureFillSprite(Image img)
    {
        if (img != null && img.sprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    private void OnDestroy()
    {
        UnbindCurrentBoss();
    }

    private void Update()
    {
        if (delayedFillImage == null || panelRoot == null || !panelRoot.activeSelf)
        {
            return;
        }

        if (delayedFillImage.fillAmount > targetFill)
        {
            delayedFillImage.fillAmount = Mathf.MoveTowards(
                delayedFillImage.fillAmount,
                targetFill,
                Time.deltaTime * delayedLerpSpeed
            );
        }
        else
        {
            delayedFillImage.fillAmount = targetFill;
        }
    }

    public void BindBoss(EnemyController boss, string displayNameOverride = null)
    {
        UnbindCurrentBoss();

        if (boss == null)
        {
            HideAndReset();
            return;
        }

        boundBoss = boss;
        boundBoss.OnHealthChanged += HandleBossHealthChanged;

        if (bossNameText != null)
        {
            bossNameText.text = !string.IsNullOrWhiteSpace(displayNameOverride)
                ? displayNameOverride
                : boss.EnemyName.ToUpperInvariant();
        }

        targetFill = boss.MaxHealth > 0f ? Mathf.Clamp01(boss.CurrentHealth / boss.MaxHealth) : 1f;
        if (hpFillImage != null) hpFillImage.fillAmount = targetFill;
        if (delayedFillImage != null) delayedFillImage.fillAmount = targetFill;
        UpdateHpText(boss.CurrentHealth, boss.MaxHealth);

        if (panelRoot != null)
        {
            panelRoot.SetActive(true);
        }
    }

    public void HideAndReset()
    {
        UnbindCurrentBoss();
        targetFill = 1f;

        if (hpFillImage != null) hpFillImage.fillAmount = 1f;
        if (delayedFillImage != null) delayedFillImage.fillAmount = 1f;

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    public void SetComponents(
        GameObject root,
        TextMeshProUGUI nameText,
        TextMeshProUGUI hpText,
        Image fillImg,
        Image delayedImg)
    {
        panelRoot = root;
        bossNameText = nameText;
        bossHpText = hpText;
        hpFillImage = fillImg;
        delayedFillImage = delayedImg;

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void HandleBossHealthChanged(float current, float max)
    {
        float safeMax = Mathf.Max(1f, max);
        targetFill = Mathf.Clamp01(current / safeMax);

        if (hpFillImage != null)
        {
            hpFillImage.fillAmount = targetFill;
        }

        UpdateHpText(current, safeMax);
    }

    private void UpdateHpText(float current, float max)
    {
        if (bossHpText != null)
        {
            int curInt = Mathf.Max(0, Mathf.CeilToInt(current));
            int maxInt = Mathf.Max(1, Mathf.CeilToInt(max));
            bossHpText.text = $"{curInt} / {maxInt}";
        }
    }

    private void UnbindCurrentBoss()
    {
        if (boundBoss != null)
        {
            boundBoss.OnHealthChanged -= HandleBossHealthChanged;
            boundBoss = null;
        }
    }
}
