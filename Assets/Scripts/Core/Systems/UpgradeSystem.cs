using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý toàn bộ luồng nâng cấp bằng ScriptableObject:
/// XPSystem.OnLevelUp -> hàng đợi cấp độ -> GameManager.EnterLevelUp()
/// -> phát danh sách lựa chọn cho UpgradeUIController -> áp dụng chỉ số thực vào TV1
/// -> GameManager.ExitLevelUp().
/// </summary>
public class UpgradeSystem : MonoBehaviour
{
    public static UpgradeSystem Instance { get; private set; }

    [Header("Tham chiếu hệ thống")]
    [SerializeField] private XPSystem xpSystem;
    [SerializeField] private PlayerStatus playerStatus;
    [SerializeField] private WeaponController weaponController;

    [Header("Danh sách nâng cấp (ScriptableObject)")]
    [SerializeField] private List<UpgradeData> availableUpgrades = new List<UpgradeData>();
    [SerializeField, Min(1)] private int choicesPerLevelUp = 3;

    [Header("Debug")]
    [SerializeField] private bool enableLogs = true;

    private readonly Queue<int> pendingLevelUps = new Queue<int>();
    private readonly List<UpgradeData> currentChoices = new List<UpgradeData>();
    private PlayerStatsContainer statsContainer;
    private bool isChoosingUpgrade;
    private bool isSubscribed;

    // Lưu chỉ số gốc và tổng nâng cấp đã áp dụng để phục vụ ResetSystem()
    private float baseMoveSpeed;
    private int baseMaxHealth;
    private bool hasCachedBaseStats;
    private float appliedDamageTotal;
    private float appliedCooldownTotal;
    private int appliedPierceTotal;
    private float appliedProjectileSpeedTotal;

    public bool IsChoosingUpgrade => isChoosingUpgrade;
    public int PendingLevelUpCount => pendingLevelUps.Count;
    public IReadOnlyList<UpgradeData> CurrentChoices => currentChoices;
    public IReadOnlyList<UpgradeData> AvailableUpgrades => availableUpgrades;

    /// <summary>
    /// Phát khi có lượt chọn Upgrade mới: (levelĐangChọn, danhSáchLựaChọn).
    /// </summary>
    public event Action<int, IReadOnlyList<UpgradeData>> OnUpgradeChoicesPresented;

    /// <summary>
    /// Phát khi một Upgrade vừa được áp dụng thành công.
    /// </summary>
    public event Action<UpgradeData> OnUpgradeApplied;

    /// <summary>
    /// Phát khi đã chọn hết toàn bộ hàng đợi Level Up và quay lại Playing.
    /// </summary>
    public event Action OnUpgradeFlowClosed;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveReferences();
        CacheBaseStats();
    }

    private void OnEnable()
    {
        ResolveReferences();
        CacheBaseStats();
        SubscribeEvents();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Kích hoạt thủ công 1 lượt chọn Upgrade (dùng cho phím tắt test U).
    /// </summary>
    public void TriggerManualUpgradeSelection()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameEnded)
        {
            return;
        }

        int displayLevel = xpSystem != null
            ? xpSystem.CurrentLevel
            : (playerStatus != null ? playerStatus.currentLevel : 2);

        HandleLevelUp(displayLevel);
    }

    /// <summary>
    /// TV3 gọi khi người chơi bấm chọn 1 trong 3 thẻ bài theo vị trí (0, 1, 2).
    /// </summary>
    public bool SelectUpgrade(int choiceIndex)
    {
        if (!isChoosingUpgrade)
        {
            return false;
        }

        if (choiceIndex < 0 || choiceIndex >= currentChoices.Count)
        {
            Debug.LogWarning($"[UpgradeSystem] Chỉ số lựa chọn không hợp lệ: {choiceIndex}");
            return false;
        }

        return ApplyUpgrade(currentChoices[choiceIndex]);
    }

    /// <summary>
    /// Áp dụng chỉ số thật từ UpgradeData vào PlayerStatus / WeaponController của TV1,
    /// sau đó xử lý cấp tiếp theo trong hàng đợi hoặc đưa GameState về Playing.
    /// </summary>
    public bool ApplyUpgrade(UpgradeData upgrade)
    {
        if (upgrade == null)
        {
            Debug.LogWarning("[UpgradeSystem] UpgradeData bị null, không thể áp dụng.");
            return false;
        }

        ResolveReferences();
        CacheBaseStats();

        bool applied = ApplyStatToPlayer(upgrade);
        if (!applied)
        {
            return false;
        }

        if (enableLogs)
        {
            Debug.Log($"[UpgradeSystem] Đã áp dụng nâng cấp: {upgrade.upgradeName} ({upgrade.upgradeType} +{upgrade.value})");
        }

        OnUpgradeApplied?.Invoke(upgrade);

        if (isChoosingUpgrade)
        {
            AdvanceOrCloseUpgradeFlow();
        }

        return true;
    }

    /// <summary>
    /// Khôi phục trạng thái UpgradeSystem và hoàn trả các chỉ số đã cộng cho Restart.
    /// </summary>
    public void ResetSystem()
    {
        pendingLevelUps.Clear();
        currentChoices.Clear();

        bool wasOpen = isChoosingUpgrade;
        isChoosingUpgrade = false;

        ResolveReferences();
        if (statsContainer != null)
        {
            statsContainer.RemoveAllModifiersFromSource(this);
        }
        else
        {
            if (playerStatus != null && hasCachedBaseStats)
            {
                playerStatus.speed = baseMoveSpeed;
                playerStatus.maxHealth = baseMaxHealth;
                playerStatus.currentHealth = Mathf.Min(playerStatus.currentHealth, playerStatus.maxHealth);
            }

            if (weaponController != null)
            {
                if (Mathf.Abs(appliedDamageTotal) > 0.0001f) weaponController.AddDamage(-appliedDamageTotal);
                if (Mathf.Abs(appliedCooldownTotal) > 0.0001f) weaponController.ReduceCooldown(-appliedCooldownTotal);
                if (appliedPierceTotal != 0) weaponController.AddPierce(-appliedPierceTotal);
                if (Mathf.Abs(appliedProjectileSpeedTotal) > 0.0001f) weaponController.AddProjectileSpeed(-appliedProjectileSpeedTotal);
            }
        }

        appliedDamageTotal = 0f;
        appliedCooldownTotal = 0f;
        appliedPierceTotal = 0;
        appliedProjectileSpeedTotal = 0f;

        if (wasOpen)
        {
            OnUpgradeFlowClosed?.Invoke();
        }
    }

    private void HandleLevelUp(int newLevel)
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameEnded)
        {
            return;
        }

        List<UpgradeData> validUpgrades = GetValidUpgrades();
        if (validUpgrades.Count == 0)
        {
            Debug.LogWarning("[UpgradeSystem] Danh sách availableUpgrades đang trống, bỏ qua LevelUp UI.");
            return;
        }

        pendingLevelUps.Enqueue(newLevel);

        if (!isChoosingUpgrade)
        {
            PresentNextLevelUp();
        }
    }

    private void PresentNextLevelUp()
    {
        if (pendingLevelUps.Count == 0)
        {
            CloseUpgradeFlow();
            return;
        }

        List<UpgradeData> validUpgrades = GetValidUpgrades();
        if (validUpgrades.Count == 0)
        {
            pendingLevelUps.Clear();
            CloseUpgradeFlow();
            return;
        }

        int levelToPresent = pendingLevelUps.Dequeue();
        isChoosingUpgrade = true;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.CurrentState == GameState.Playing)
            {
                GameManager.Instance.EnterLevelUp();
            }
            else if (GameManager.Instance.CurrentState != GameState.LevelUp)
            {
                // Nếu game đang Paused/GameOver/Victory thì hủy phiên chọn
                pendingLevelUps.Clear();
                isChoosingUpgrade = false;
                return;
            }
        }
        else
        {
            Time.timeScale = 0f;
        }

        BuildRandomChoices(validUpgrades);

        if (enableLogs)
        {
            Debug.Log($"[UpgradeSystem] Mở bảng chọn nâng cấp (Cấp {levelToPresent}) với {currentChoices.Count} lựa chọn. Còn chờ: {pendingLevelUps.Count}");
        }

        OnUpgradeChoicesPresented?.Invoke(levelToPresent, currentChoices);
    }

    private void AdvanceOrCloseUpgradeFlow()
    {
        if (pendingLevelUps.Count > 0)
        {
            PresentNextLevelUp();
        }
        else
        {
            CloseUpgradeFlow();
        }
    }

    private void CloseUpgradeFlow()
    {
        currentChoices.Clear();
        isChoosingUpgrade = false;
        OnUpgradeFlowClosed?.Invoke();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ExitLevelUp();
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    private bool ApplyStatToPlayer(UpgradeData upgrade)
    {
        if (statsContainer != null)
        {
            switch (upgrade.upgradeType)
            {
                case UpgradeType.Damage:
                    statsContainer.AddModifier(StatType.Damage, new StatModifier(upgrade.value, StatModType.Flat, this));
                    return true;

                case UpgradeType.MoveSpeed:
                    statsContainer.AddModifier(StatType.MoveSpeed, new StatModifier(upgrade.value, StatModType.Flat, this));
                    return true;

                case UpgradeType.MaxHealth:
                    int hpMod = Mathf.Max(1, Mathf.RoundToInt(upgrade.value));
                    statsContainer.AddModifier(StatType.MaxHP, new StatModifier(hpMod, StatModType.Flat, this));
                    return true;

                case UpgradeType.AttackSpeed:
                    statsContainer.AddModifier(StatType.FireRate, new StatModifier(upgrade.value, StatModType.PercentAdd, this));
                    return true;

                case UpgradeType.Pierce:
                    int pierceMod = Mathf.Max(1, Mathf.RoundToInt(upgrade.value));
                    statsContainer.AddModifier(StatType.Pierce, new StatModifier(pierceMod, StatModType.Flat, this));
                    return true;

                case UpgradeType.ProjectileSpeed:
                    statsContainer.AddModifier(StatType.ProjectileSpeed, new StatModifier(upgrade.value, StatModType.Flat, this));
                    return true;

                default:
                    Debug.LogWarning($"[UpgradeSystem] Chưa hỗ trợ UpgradeType: {upgrade.upgradeType}");
                    return false;
            }
        }

        switch (upgrade.upgradeType)
        {
            case UpgradeType.Damage:
                if (weaponController == null)
                {
                    Debug.LogWarning("[UpgradeSystem] Không tìm thấy WeaponController để cộng Damage.");
                    return false;
                }
                weaponController.AddDamage(upgrade.value);
                appliedDamageTotal += upgrade.value;
                return true;

            case UpgradeType.MoveSpeed:
                if (playerStatus == null)
                {
                    Debug.LogWarning("[UpgradeSystem] Không tìm thấy PlayerStatus để cộng MoveSpeed.");
                    return false;
                }
                playerStatus.speed += upgrade.value;
                return true;

            case UpgradeType.MaxHealth:
                if (playerStatus == null)
                {
                    Debug.LogWarning("[UpgradeSystem] Không tìm thấy PlayerStatus để cộng MaxHealth.");
                    return false;
                }
                int hpIncrease = Mathf.Max(1, Mathf.RoundToInt(upgrade.value));
                playerStatus.maxHealth += hpIncrease;
                playerStatus.Heal(hpIncrease);
                return true;

            case UpgradeType.AttackSpeed:
                if (weaponController == null)
                {
                    Debug.LogWarning("[UpgradeSystem] Không tìm thấy WeaponController để giảm Cooldown.");
                    return false;
                }
                weaponController.ReduceCooldown(upgrade.value);
                appliedCooldownTotal += upgrade.value;
                return true;

            case UpgradeType.Pierce:
                if (weaponController == null)
                {
                    Debug.LogWarning("[UpgradeSystem] Không tìm thấy WeaponController để cộng Pierce.");
                    return false;
                }
                int pierceIncrease = Mathf.Max(1, Mathf.RoundToInt(upgrade.value));
                weaponController.AddPierce(pierceIncrease);
                appliedPierceTotal += pierceIncrease;
                return true;

            case UpgradeType.ProjectileSpeed:
                if (weaponController == null)
                {
                    Debug.LogWarning("[UpgradeSystem] Không tìm thấy WeaponController để cộng ProjectileSpeed.");
                    return false;
                }
                weaponController.AddProjectileSpeed(upgrade.value);
                appliedProjectileSpeedTotal += upgrade.value;
                return true;

            default:
                Debug.LogWarning($"[UpgradeSystem] Chưa hỗ trợ UpgradeType: {upgrade.upgradeType}");
                return false;
        }
    }

    private List<UpgradeData> GetValidUpgrades()
    {
        List<UpgradeData> valid = new List<UpgradeData>();
        if (availableUpgrades == null)
        {
            return valid;
        }

        for (int i = 0; i < availableUpgrades.Count; i++)
        {
            if (availableUpgrades[i] != null)
            {
                valid.Add(availableUpgrades[i]);
            }
        }

        return valid;
    }

    private void BuildRandomChoices(List<UpgradeData> sourcePool)
    {
        currentChoices.Clear();
        List<UpgradeData> poolCopy = new List<UpgradeData>(sourcePool);
        int count = Mathf.Min(choicesPerLevelUp, poolCopy.Count);

        for (int i = 0; i < count; i++)
        {
            int randomIndex = UnityEngine.Random.Range(0, poolCopy.Count);
            currentChoices.Add(poolCopy[randomIndex]);
            poolCopy.RemoveAt(randomIndex);
        }
    }

    private void ResolveReferences()
    {
        if (xpSystem == null)
        {
            xpSystem = XPSystem.Instance != null ? XPSystem.Instance : FindFirstObjectByType<XPSystem>();
        }

        if (playerStatus == null)
        {
            playerStatus = FindFirstObjectByType<PlayerStatus>();
        }

        if (weaponController == null)
        {
            weaponController = FindFirstObjectByType<WeaponController>();
        }

        if (statsContainer == null)
        {
            statsContainer = PlayerStatsContainer.Instance != null
                ? PlayerStatsContainer.Instance
                : FindFirstObjectByType<PlayerStatsContainer>();
        }
    }

    private void CacheBaseStats()
    {
        if (hasCachedBaseStats || playerStatus == null)
        {
            return;
        }

        baseMoveSpeed = playerStatus.speed;
        baseMaxHealth = playerStatus.maxHealth;
        hasCachedBaseStats = true;
    }

    private void SubscribeEvents()
    {
        if (xpSystem == null || isSubscribed)
        {
            return;
        }

        xpSystem.OnLevelUp += HandleLevelUp;
        isSubscribed = true;
    }

    private void UnsubscribeEvents()
    {
        if (xpSystem == null || !isSubscribed)
        {
            return;
        }

        xpSystem.OnLevelUp -= HandleLevelUp;
        isSubscribed = false;
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Trigger 1 LevelUp Choice")]
    private void EditorTestTriggerSingleLevelUp() => TriggerManualUpgradeSelection();

    [ContextMenu("Test / Trigger 2 Queued LevelUps")]
    private void EditorTestTriggerDoubleLevelUp()
    {
        int lv = xpSystem != null ? xpSystem.CurrentLevel : 2;
        HandleLevelUp(lv + 1);
        HandleLevelUp(lv + 2);
    }

    [ContextMenu("Test / Select Choice 0")]
    private void EditorTestSelectFirstChoice() => SelectUpgrade(0);
#endif
}
