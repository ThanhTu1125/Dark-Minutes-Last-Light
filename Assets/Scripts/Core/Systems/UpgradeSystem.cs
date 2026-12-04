using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý toàn bộ luồng nâng cấp bằng ScriptableObject (MVP + Alpha v2):
/// XPSystem.OnLevelUp -> hàng đợi cấp độ -> GameManager.EnterLevelUp()
/// -> lọc Roll Pool (MaxRank, Prerequisites, SynergyRules) -> phát danh sách lựa chọn
/// -> áp dụng StatModifierEntry vào PlayerStatsContainer -> cập nhật Rank/Tag/Synergy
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

    [Header("Cộng hưởng (Synergies - Alpha v2)")]
    [SerializeField] private List<SynergyRuleSO> synergyRules = new List<SynergyRuleSO>();
    [SerializeField] private bool prioritizeEligibleSynergy = true;

    [Header("Debug")]
    [SerializeField] private bool enableLogs = true;

    private readonly Queue<int> pendingLevelUps = new Queue<int>();
    private readonly List<UpgradeData> currentChoices = new List<UpgradeData>();
    private readonly Dictionary<string, int> ownedRanks = new Dictionary<string, int>();
    private readonly Dictionary<UpgradeTag, int> ownedTagRanks = new Dictionary<UpgradeTag, int>();
    private readonly HashSet<string> announcedSynergyIds = new HashSet<string>();

    private PlayerStatsContainer statsContainer;
    private bool isChoosingUpgrade;
    private bool isSubscribed;

    // Lưu chỉ số gốc và tổng nâng cấp đã áp dụng để phục vụ ResetSystem() khi fallback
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
    public IReadOnlyDictionary<string, int> OwnedRanks => ownedRanks;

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

    /// <summary>
    /// Phát khi một SynergyRuleSO vừa đủ điều kiện mở khóa lần đầu trong trận.
    /// </summary>
    public event Action<SynergyRuleSO> OnSynergyUnlocked;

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

    public int GetUpgradeRank(string upgradeId)
    {
        if (string.IsNullOrWhiteSpace(upgradeId)) return 0;
        return ownedRanks.TryGetValue(upgradeId, out int rank) ? rank : 0;
    }

    public int GetUpgradeRank(UpgradeData upgrade)
    {
        return upgrade != null ? GetUpgradeRank(upgrade.EffectiveId) : 0;
    }

    public bool HasUpgrade(string upgradeId) => GetUpgradeRank(upgradeId) > 0;

    public int GetTagRank(UpgradeTag tag)
    {
        if (tag == UpgradeTag.None) return 0;
        return ownedTagRanks.TryGetValue(tag, out int rank) ? rank : 0;
    }

    public bool HasTag(UpgradeTag tag) => GetTagRank(tag) > 0;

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
    /// Áp dụng chỉ số thật từ UpgradeData vào PlayerStatsContainer / PlayerStatus / WeaponController,
    /// cập nhật Rank/Tag/Synergy, sau đó xử lý cấp tiếp theo hoặc đưa GameState về Playing.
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

        RecordUpgradeOwnership(upgrade);

        if (enableLogs)
        {
            int newRank = GetUpgradeRank(upgrade);
            Debug.Log($"[UpgradeSystem] Đã áp dụng nâng cấp: {upgrade.upgradeName} (Rank {newRank}/{upgrade.EffectiveMaxRank})");
        }

        OnUpgradeApplied?.Invoke(upgrade);
        CheckNewlyUnlockedSynergies();

        if (isChoosingUpgrade)
        {
            AdvanceOrCloseUpgradeFlow();
        }

        return true;
    }

    /// <summary>
    /// Khôi phục trạng thái UpgradeSystem và hoàn trả toàn bộ nâng cấp cho Restart.
    /// </summary>
    public void ResetSystem()
    {
        pendingLevelUps.Clear();
        currentChoices.Clear();
        ownedRanks.Clear();
        ownedTagRanks.Clear();
        announcedSynergyIds.Clear();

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

        if ((availableUpgrades == null || availableUpgrades.Count == 0) &&
            (synergyRules == null || synergyRules.Count == 0))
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

        BuildRandomChoices();
        if (currentChoices.Count == 0)
        {
            Debug.Log("[UpgradeSystem] Tất cả nâng cấp khả dụng đã đạt cấp tối đa -> tự động đóng luồng LevelUp.");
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
        if (statsContainer != null && upgrade.statModifiers != null && upgrade.statModifiers.Count > 0)
        {
            for (int i = 0; i < upgrade.statModifiers.Count; i++)
            {
                StatModifierEntry entry = upgrade.statModifiers[i];
                statsContainer.AddModifier(entry.statType, entry.ToStatModifier(this));
            }
            return true;
        }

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

    private void RecordUpgradeOwnership(UpgradeData upgrade)
    {
        string id = upgrade.EffectiveId;
        ownedRanks[id] = GetUpgradeRank(id) + 1;

        if (upgrade.tags == null || upgrade.tags.Count == 0)
        {
            return;
        }

        // Tránh cộng đúp nếu 1 thẻ lỡ gắn trùng cùng 1 UpgradeTag
        HashSet<UpgradeTag> uniqueTags = new HashSet<UpgradeTag>();
        for (int i = 0; i < upgrade.tags.Count; i++)
        {
            UpgradeTag tag = upgrade.tags[i];
            if (tag == UpgradeTag.None || tag == UpgradeTag.Synergy)
            {
                continue;
            }

            if (uniqueTags.Add(tag))
            {
                ownedTagRanks[tag] = GetTagRank(tag) + 1;
            }
        }
    }

    private void CheckNewlyUnlockedSynergies()
    {
        if (synergyRules == null || synergyRules.Count == 0) return;

        for (int i = 0; i < synergyRules.Count; i++)
        {
            SynergyRuleSO rule = synergyRules[i];
            if (!IsSynergyRuleSatisfied(rule)) continue;

            string ruleKey = !string.IsNullOrWhiteSpace(rule.synergyId) ? rule.synergyId : rule.name;
            if (announcedSynergyIds.Add(ruleKey))
            {
                string unlockedName = rule.unlockedSynergyUpgrade != null ? rule.unlockedSynergyUpgrade.upgradeName : rule.displayName;
                if (enableLogs)
                {
                    Debug.Log($"[UpgradeSystem] MỞ KHÓA CỘNG HƯỞNG: {rule.displayName} ({unlockedName})!");
                }
                OnSynergyUnlocked?.Invoke(rule);
            }
        }
    }

    private void BuildRandomChoices()
    {
        currentChoices.Clear();

        List<UpgradeData> eligibleRegular = new List<UpgradeData>();
        List<UpgradeData> eligibleSynergies = new List<UpgradeData>();
        HashSet<string> seenIds = new HashSet<string>();

        if (availableUpgrades != null)
        {
            for (int i = 0; i < availableUpgrades.Count; i++)
            {
                UpgradeData up = availableUpgrades[i];
                if (up == null || up.isSynergy) continue;

                string id = up.EffectiveId;
                if (GetUpgradeRank(id) >= up.EffectiveMaxRank) continue;
                if (!ArePrerequisitesMet(up)) continue;

                if (seenIds.Add(id))
                {
                    eligibleRegular.Add(up);
                }
            }
        }

        if (synergyRules != null)
        {
            for (int i = 0; i < synergyRules.Count; i++)
            {
                SynergyRuleSO rule = synergyRules[i];
                if (!IsSynergyRuleSatisfied(rule)) continue;

                UpgradeData synUp = rule.unlockedSynergyUpgrade;
                if (synUp == null) continue;

                string id = synUp.EffectiveId;
                if (GetUpgradeRank(id) >= synUp.EffectiveMaxRank) continue;

                if (seenIds.Add(id))
                {
                    eligibleSynergies.Add(synUp);
                }
            }
        }

        int targetCount = Mathf.Max(1, choicesPerLevelUp);

        if (prioritizeEligibleSynergy && eligibleSynergies.Count > 0)
        {
            int synIndex = UnityEngine.Random.Range(0, eligibleSynergies.Count);
            currentChoices.Add(eligibleSynergies[synIndex]);
            eligibleSynergies.RemoveAt(synIndex);

            List<UpgradeData> remainingPool = new List<UpgradeData>(eligibleRegular.Count + eligibleSynergies.Count);
            remainingPool.AddRange(eligibleRegular);
            remainingPool.AddRange(eligibleSynergies);
            ShuffleList(remainingPool);

            for (int i = 0; i < remainingPool.Count && currentChoices.Count < targetCount; i++)
            {
                currentChoices.Add(remainingPool[i]);
            }
        }
        else
        {
            List<UpgradeData> combinedPool = new List<UpgradeData>(eligibleRegular.Count + eligibleSynergies.Count);
            combinedPool.AddRange(eligibleRegular);
            combinedPool.AddRange(eligibleSynergies);
            ShuffleList(combinedPool);

            for (int i = 0; i < combinedPool.Count && currentChoices.Count < targetCount; i++)
            {
                currentChoices.Add(combinedPool[i]);
            }
        }
    }

    private bool ArePrerequisitesMet(UpgradeData upgrade)
    {
        if (upgrade == null || upgrade.requiredUpgradeIds == null || upgrade.requiredUpgradeIds.Count == 0)
        {
            return true;
        }

        for (int i = 0; i < upgrade.requiredUpgradeIds.Count; i++)
        {
            string reqId = upgrade.requiredUpgradeIds[i];
            if (string.IsNullOrWhiteSpace(reqId)) continue;
            if (!HasUpgrade(reqId)) return false;
        }

        return true;
    }

    private bool IsSynergyRuleSatisfied(SynergyRuleSO rule)
    {
        if (rule == null || rule.unlockedSynergyUpgrade == null)
        {
            return false;
        }

        if (rule.requiredUpgradeIds != null)
        {
            for (int i = 0; i < rule.requiredUpgradeIds.Count; i++)
            {
                string reqId = rule.requiredUpgradeIds[i];
                if (string.IsNullOrWhiteSpace(reqId)) continue;
                if (!HasUpgrade(reqId)) return false;
            }
        }

        if (rule.requiredTagRanks != null)
        {
            for (int i = 0; i < rule.requiredTagRanks.Count; i++)
            {
                UpgradeTagRequirement req = rule.requiredTagRanks[i];
                if (req.tag == UpgradeTag.None) continue;
                if (GetTagRank(req.tag) < Mathf.Max(1, req.minRanks)) return false;
            }
        }

        return true;
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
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
