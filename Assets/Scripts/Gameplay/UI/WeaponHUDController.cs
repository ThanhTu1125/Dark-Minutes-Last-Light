using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiển thị số đạn, trạng thái Auto-Aim và thanh nạp đạn (HUD + World-Space trên đầu Player).
/// </summary>
public class WeaponHUDController : MonoBehaviour
{
    [Header("Tham chiếu Hệ thống")]
    [SerializeField] private WeaponController weaponController;

    [Header("HUD Ammo & Reload Bar")]
    [SerializeField] private TextMeshProUGUI ammoText;
    [SerializeField] private TextMeshProUGUI autoAimText;
    [SerializeField] private GameObject hudReloadBarRoot;
    [SerializeField] private Image hudReloadFillImage;

    [Header("World-Space Reload Bar (Trên đầu Player)")]
    [SerializeField] private Canvas worldReloadCanvas;
    [SerializeField] private Image worldReloadFillImage;

    private bool isSubscribed;
    private Vector3 initialWorldCanvasScale = Vector3.one;
    private bool hasCachedWorldScale;

    private void Start()
    {
        ResolveReferences();
        CacheWorldScale();
        SubscribeEvents();
        RefreshAll();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    private void Update()
    {
        if (weaponController == null)
        {
            return;
        }

        if (weaponController.IsReloading)
        {
            float progress = weaponController.ReloadProgress;
            if (hudReloadFillImage != null) hudReloadFillImage.fillAmount = progress;
            if (worldReloadFillImage != null) worldReloadFillImage.fillAmount = progress;
        }
    }

    private void LateUpdate()
    {
        if (worldReloadCanvas != null && worldReloadCanvas.gameObject.activeSelf)
        {
            worldReloadCanvas.transform.rotation = Quaternion.identity;
            if (hasCachedWorldScale)
            {
                Vector3 s = initialWorldCanvasScale;
                s.x = Mathf.Abs(s.x);
                worldReloadCanvas.transform.localScale = s;
            }
        }
    }

    public void SetComponents(
        WeaponController wc,
        TextMeshProUGUI ammoTmp,
        TextMeshProUGUI autoAimTmp,
        GameObject hudReloadRoot,
        Image hudReloadFill,
        Canvas worldCanvas,
        Image worldReloadFill)
    {
        UnsubscribeEvents();
        weaponController = wc;
        ammoText = ammoTmp;
        autoAimText = autoAimTmp;
        hudReloadBarRoot = hudReloadRoot;
        hudReloadFillImage = hudReloadFill;
        worldReloadCanvas = worldCanvas;
        worldReloadFillImage = worldReloadFill;
        hasCachedWorldScale = false;
        CacheWorldScale();
    }

    private void HandleAmmoChanged(int current, int max)
    {
        if (ammoText != null)
        {
            ammoText.text = weaponController != null && weaponController.IsReloading
                ? "RELOADING..."
                : $"AMMO  {current} / {max}";
        }
    }

    private void HandleStateChanged(WeaponState state)
    {
        bool reloading = state == WeaponState.Reloading;

        if (hudReloadBarRoot != null)
        {
            hudReloadBarRoot.SetActive(reloading);
        }

        if (worldReloadCanvas != null)
        {
            worldReloadCanvas.gameObject.SetActive(reloading);
        }

        if (reloading)
        {
            if (hudReloadFillImage != null) hudReloadFillImage.fillAmount = 0f;
            if (worldReloadFillImage != null) worldReloadFillImage.fillAmount = 0f;
        }

        if (weaponController != null)
        {
            HandleAmmoChanged(weaponController.CurrentAmmo, weaponController.MaxAmmo);
        }
    }

    private void HandleAutoAimChanged(bool enabled)
    {
        if (autoAimText != null)
        {
            autoAimText.text = enabled ? "AUTO-AIM: ON (Q)" : "AUTO-AIM: OFF (Q)";
            autoAimText.color = enabled
                ? new Color(0.35f, 0.95f, 0.65f, 1f)
                : new Color(0.75f, 0.78f, 0.85f, 1f);
        }
    }

    private void RefreshAll()
    {
        if (weaponController == null)
        {
            return;
        }

        HandleStateChanged(weaponController.CurrentState);
        HandleAmmoChanged(weaponController.CurrentAmmo, weaponController.MaxAmmo);
        HandleAutoAimChanged(weaponController.IsAutoAimEnabled);
    }

    private void CacheWorldScale()
    {
        if (!hasCachedWorldScale && worldReloadCanvas != null)
        {
            initialWorldCanvasScale = worldReloadCanvas.transform.localScale;
            hasCachedWorldScale = true;
        }
    }

    private void ResolveReferences()
    {
        if (weaponController == null)
        {
            weaponController = FindFirstObjectByType<WeaponController>();
        }
    }

    private void SubscribeEvents()
    {
        if (isSubscribed || weaponController == null)
        {
            return;
        }

        weaponController.OnAmmoChanged += HandleAmmoChanged;
        weaponController.OnStateChanged += HandleStateChanged;
        weaponController.OnAutoAimChanged += HandleAutoAimChanged;
        isSubscribed = true;
    }

    private void UnsubscribeEvents()
    {
        if (!isSubscribed)
        {
            return;
        }

        if (weaponController != null)
        {
            weaponController.OnAmmoChanged -= HandleAmmoChanged;
            weaponController.OnStateChanged -= HandleStateChanged;
            weaponController.OnAutoAimChanged -= HandleAutoAimChanged;
        }
        isSubscribed = false;
    }
}
