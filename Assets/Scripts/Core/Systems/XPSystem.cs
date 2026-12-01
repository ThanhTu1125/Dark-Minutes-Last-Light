using System;
using UnityEngine;

/// <summary>
/// Hệ thống XP & Level của TV2.
/// Đồng bộ trực tiếp với PlayerStatus của TV1 làm nguồn dữ liệu duy nhất khi có Player trong Scene,
/// đồng thời hỗ trợ chế độ độc lập (fallback) để kiểm thử riêng.
/// </summary>
public class XPSystem : MonoBehaviour
{
    public static XPSystem Instance { get; private set; }

    [Header("Tham chiếu TV1 (Tự tìm nếu để trống)")]
    [SerializeField] private PlayerStatus playerStatus;

    [Header("Thông số Reset / Fallback MVP")]
    [SerializeField] private int startingLevel = 1;
    [SerializeField] private int startingXP = 0;
    [SerializeField] private int fallbackRequiredXPPerLevel = 20;

    [Header("Debug")]
    [SerializeField] private bool enableLogs = true;

    private int fallbackCurrentXP;
    private int fallbackCurrentLevel;
    private int initialPlayerRequiredXP = 100;
    private bool isSubscribedToPlayer;

    public int CurrentXP => playerStatus != null ? playerStatus.currentExperience : fallbackCurrentXP;
    public int CurrentLevel => playerStatus != null ? playerStatus.currentLevel : fallbackCurrentLevel;
    public int RequiredXP => playerStatus != null
        ? playerStatus.experienceToNextLevel
        : Mathf.Max(1, fallbackCurrentLevel * fallbackRequiredXPPerLevel);

    public event Action<int, int> OnXPChanged;
    public event Action<int> OnLevelUp;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        fallbackCurrentLevel = Mathf.Max(1, startingLevel);
        fallbackCurrentXP = Mathf.Max(0, startingXP);

        ResolvePlayerStatus();
        if (playerStatus != null && playerStatus.experienceToNextLevel > 0)
        {
            initialPlayerRequiredXP = playerStatus.experienceToNextLevel;
        }
    }

    private void OnEnable()
    {
        ResolvePlayerStatus();
        SubscribePlayerEvents();
    }

    private void OnDisable()
    {
        UnsubscribePlayerEvents();
    }

    private void OnDestroy()
    {
        UnsubscribePlayerEvents();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void AddXP(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.IsGameEnded)
        {
            return;
        }

        ResolvePlayerStatus();

        if (playerStatus != null)
        {
            if (playerStatus.isDead)
            {
                return;
            }

            if (enableLogs)
            {
                Debug.Log($"[XPSystem] +{amount} XP -> PlayerStatus (Before: {playerStatus.currentExperience}/{playerStatus.experienceToNextLevel}, Lv.{playerStatus.currentLevel})");
            }

            playerStatus.GainExperience(amount);
            return;
        }

        // Chế độ fallback độc lập nếu chưa gắn PlayerStatus trong Scene test
        fallbackCurrentXP += amount;
        while (fallbackCurrentXP >= RequiredXP)
        {
            fallbackCurrentXP -= RequiredXP;
            fallbackCurrentLevel++;
            if (enableLogs)
            {
                Debug.Log($"[XPSystem] Level Up (Fallback) -> Lv.{fallbackCurrentLevel}");
            }
            OnLevelUp?.Invoke(fallbackCurrentLevel);
        }

        OnXPChanged?.Invoke(fallbackCurrentXP, RequiredXP);
    }

    public void ResetSystem()
    {
        fallbackCurrentLevel = Mathf.Max(1, startingLevel);
        fallbackCurrentXP = Mathf.Max(0, startingXP);

        ResolvePlayerStatus();
        if (playerStatus != null)
        {
            playerStatus.currentLevel = Mathf.Max(1, startingLevel);
            playerStatus.currentExperience = Mathf.Max(0, startingXP);
            playerStatus.experienceToNextLevel = initialPlayerRequiredXP;
        }

        OnXPChanged?.Invoke(CurrentXP, RequiredXP);
    }

    private void ResolvePlayerStatus()
    {
        if (playerStatus == null)
        {
            playerStatus = FindFirstObjectByType<PlayerStatus>();
        }
    }

    private void SubscribePlayerEvents()
    {
        if (playerStatus == null || isSubscribedToPlayer)
        {
            return;
        }

        playerStatus.OnExperienceChanged += HandlePlayerExperienceChanged;
        playerStatus.OnLevelUp += HandlePlayerLevelUp;
        isSubscribedToPlayer = true;
    }

    private void UnsubscribePlayerEvents()
    {
        if (playerStatus == null || !isSubscribedToPlayer)
        {
            return;
        }

        playerStatus.OnExperienceChanged -= HandlePlayerExperienceChanged;
        playerStatus.OnLevelUp -= HandlePlayerLevelUp;
        isSubscribedToPlayer = false;
    }

    private void HandlePlayerExperienceChanged(int current, int required)
    {
        OnXPChanged?.Invoke(current, required);
    }

    private void HandlePlayerLevelUp(int newLevel)
    {
        if (enableLogs)
        {
            Debug.Log($"[XPSystem] Level Up! CurrentLevel = {newLevel}");
        }

        OnLevelUp?.Invoke(newLevel);
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Add 10 XP")]
    private void EditorTestAdd10XP() => AddXP(10);

    [ContextMenu("Test / Add 100 XP (Trigger Level Up)")]
    private void EditorTestAdd100XP() => AddXP(100);

    [ContextMenu("Test / Reset XP System")]
    private void EditorTestResetXP() => ResetSystem();
#endif
}
