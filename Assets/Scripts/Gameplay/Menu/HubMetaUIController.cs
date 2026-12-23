using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HubMetaUIController : MonoBehaviour
{
    [Serializable]
    public class RuneSlotView
    {
        public string runeId;
        public Image iconImage;
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI levelText;
        public TextMeshProUGUI descText;
        public Button upgradeButton;
        public TextMeshProUGUI upgradeButtonText;
    }

    [Header("Catalog & Tham chiếu")]
    [SerializeField] private MetaProgressionCatalogSO catalog;
    [SerializeField] private HubManager hubManager;

    [Header("Thanh Tiền tệ & Thông báo")]
    [SerializeField] private TextMeshProUGUI soulShardsText;
    [SerializeField] private TextMeshProUGUI statusMessageText;

    [Header("Mở khóa Nhân vật & Vũ khí")]
    [SerializeField] private Button unlockCharacterBtn;
    [SerializeField] private TextMeshProUGUI unlockCharacterBtnText;
    [SerializeField] private Button unlockWeaponBtn;
    [SerializeField] private TextMeshProUGUI unlockWeaponBtnText;
    [SerializeField] private Button deployButton;

    [Header("Bộ chọn Độ khó Darkness (0-15)")]
    [SerializeField] private Button darknessPrevBtn;
    [SerializeField] private Button darknessNextBtn;
    [SerializeField] private TextMeshProUGUI darknessLevelText;
    [SerializeField] private TextMeshProUGUI darknessSummaryText;

    [Header("Popup Bảng Ngọc (Runes)")]
    [SerializeField] private Button openRunesBtn;
    [SerializeField] private GameObject runesOverlayPanel;
    [SerializeField] private Button closeRunesBtn;
    [SerializeField] private Button refundRunesBtn;
    [SerializeField] private TextMeshProUGUI runesPopupShardsText;
    [SerializeField] private List<RuneSlotView> runeSlots = new List<RuneSlotView>();

    [Header("Debug")]
    [SerializeField] private bool enableDebugHotkeyF5 = true;

    private bool listenersBound;

    public MetaProgressionCatalogSO Catalog => catalog;
    public GameObject RunesOverlayPanel => runesOverlayPanel;
    public int RuneSlotCount => runeSlots != null ? runeSlots.Count : 0;

    private void Awake()
    {
        if (hubManager == null)
        {
            hubManager = FindFirstObjectByType<HubManager>();
        }
    }

    private void Start()
    {
        int maxDarkness = catalog != null ? catalog.MaxDarknessLevel : 15;
        SaveManager.Load(maxDarkness);
        SaveManager.SyncSessionFromSave(maxDarkness);

        BindListenersOnce();
        if (runesOverlayPanel != null)
        {
            runesOverlayPanel.SetActive(false);
        }

        RefreshAllUI();
    }

    private void Update()
    {
        if (!enableDebugHotkeyF5 || Keyboard.current == null)
        {
            return;
        }

        // Phím nóng F5 trên Hub: Cộng +200 Soul Shards để test nhanh mua mở khóa & nâng Ngọc
        if (Keyboard.current.f5Key.wasPressedThisFrame)
        {
            SaveManager.AddSoulShards(200);
            SetStatusMessage("Debug (+F5): Đã nhận +200 Soul Shards!", new Color(0.75f, 0.55f, 1f, 1f));
            RefreshAllUI();
        }
    }

    public void RefreshAllUI()
    {
        int maxDarkness = catalog != null ? catalog.MaxDarknessLevel : 15;
        PlayerSaveData data = SaveManager.Current;
        data.Sanitize(maxDarkness);

        GameSessionData.SelectedDarkness = Mathf.Clamp(GameSessionData.SelectedDarkness, 0, data.highestUnlockedDarkness);

        RefreshCurrencyUI(data.soulShards);
        RefreshSelectionLockState();
        RefreshDarknessUI(data);
        RefreshRunesUI(data.soulShards);
    }

    public void RefreshSelectionLockState()
    {
        PlayerSaveData data = SaveManager.Current;
        CharacterType selectedChar = GameSessionData.SelectedCharacter;
        WeaponType selectedWeapon = GameSessionData.SelectedWeapon;

        bool charUnlocked = SaveManager.IsCharacterUnlocked(selectedChar);
        if (unlockCharacterBtn != null)
        {
            unlockCharacterBtn.gameObject.SetActive(!charUnlocked);
            if (!charUnlocked && unlockCharacterBtnText != null)
            {
                int cost = catalog != null ? catalog.GetCharacterUnlockCost(selectedChar) : 120;
                unlockCharacterBtn.interactable = data.soulShards >= cost;
                unlockCharacterBtnText.text = $"MỞ KHÓA ({cost} SHARDS)";
            }
        }

        bool weaponUnlocked = SaveManager.IsWeaponUnlocked(selectedWeapon);
        if (unlockWeaponBtn != null)
        {
            unlockWeaponBtn.gameObject.SetActive(!weaponUnlocked);
            if (!weaponUnlocked && unlockWeaponBtnText != null)
            {
                int cost = catalog != null ? catalog.GetWeaponUnlockCost(selectedWeapon) : 100;
                unlockWeaponBtn.interactable = data.soulShards >= cost;
                unlockWeaponBtnText.text = $"MỞ KHÓA ({cost} SHARDS)";
            }
        }

        bool canDeploy = charUnlocked && weaponUnlocked;
        if (deployButton != null)
        {
            Image deployBg = deployButton.GetComponent<Image>();
            if (deployBg != null)
            {
                deployBg.color = canDeploy
                    ? new Color(0.75f, 0.16f, 0.16f, 1f)
                    : new Color(0.32f, 0.24f, 0.24f, 1f);
            }
        }
    }

    public bool CanDeployCurrentSelection(bool showWarningIfLocked = false)
    {
        bool charUnlocked = SaveManager.IsCharacterUnlocked(GameSessionData.SelectedCharacter);
        bool weaponUnlocked = SaveManager.IsWeaponUnlocked(GameSessionData.SelectedWeapon);
        if (charUnlocked && weaponUnlocked)
        {
            return true;
        }

        if (showWarningIfLocked)
        {
            string missing = !charUnlocked && !weaponUnlocked
                ? "Nhân vật và Vũ khí"
                : (!charUnlocked ? "Nhân vật" : "Vũ khí");
            SetStatusMessage($"Chưa thể vào trận: {missing} đang chọn vẫn đang khóa! Hãy mở khóa bằng Soul Shards.", new Color(1f, 0.4f, 0.35f, 1f));
        }

        return false;
    }

    private static string GetCharacterDisplayName(CharacterType type)
    {
        return type == CharacterType.Female ? "Elena" : "Aiden";
    }

    private static string GetWeaponDisplayName(WeaponType type)
    {
        return (int)type switch
        {
            0 => "Kiếm Ánh Sáng",
            1 => "Rìu Huyết Thần",
            2 => "Trượng Ma Năng",
            _ => type.ToString()
        };
    }

    public void OnUnlockCharacterClicked()
    {
        CharacterType target = GameSessionData.SelectedCharacter;
        int cost = catalog != null ? catalog.GetCharacterUnlockCost(target) : 120;

        if (SaveManager.TryUnlockCharacter(target, cost))
        {
            SaveManager.SetSelectedCharacter(target);
            SetStatusMessage($"Đã mở khóa chiến binh {GetCharacterDisplayName(target)}!", new Color(0.35f, 1f, 0.55f, 1f));
        }
        else
        {
            SetStatusMessage($"Không đủ Soul Shards (cần {cost}).", new Color(1f, 0.45f, 0.35f, 1f));
        }

        RefreshAllUI();
    }

    public void OnUnlockWeaponClicked()
    {
        WeaponType target = GameSessionData.SelectedWeapon;
        int cost = catalog != null ? catalog.GetWeaponUnlockCost(target) : 100;

        if (SaveManager.TryUnlockWeapon(target, cost))
        {
            SaveManager.SetSelectedWeapon(target);
            SetStatusMessage($"Đã mở khóa vũ khí {GetWeaponDisplayName(target)}!", new Color(0.35f, 1f, 0.55f, 1f));
        }
        else
        {
            SetStatusMessage($"Không đủ Soul Shards (cần {cost}).", new Color(1f, 0.45f, 0.35f, 1f));
        }

        RefreshAllUI();
    }

    public void ChangeDarkness(int delta)
    {
        int maxDarkness = catalog != null ? catalog.MaxDarknessLevel : 15;
        PlayerSaveData data = SaveManager.Current;
        int target = Mathf.Clamp(GameSessionData.SelectedDarkness + delta, 0, Mathf.Min(maxDarkness, data.highestUnlockedDarkness));

        GameSessionData.SelectedDarkness = target;
        SaveManager.SetSelectedDarkness(target, maxDarkness);
        RefreshDarknessUI(SaveManager.Current);
    }

    public void OpenRunesPopup()
    {
        if (runesOverlayPanel != null)
        {
            runesOverlayPanel.SetActive(true);
        }
        RefreshAllUI();
    }

    public void CloseRunesPopup()
    {
        if (runesOverlayPanel != null)
        {
            runesOverlayPanel.SetActive(false);
        }
    }

    public void OnUpgradeRuneClicked(string runeId)
    {
        if (catalog == null) return;
        RuneDataSO rune = catalog.GetRuneById(runeId);
        if (rune == null) return;

        if (SaveManager.TryUpgradeRune(rune))
        {
            int newLvl = SaveManager.GetRuneLevel(rune.runeId);
            SetStatusMessage($"Đã nâng {rune.displayName} lên Cấp {newLvl}/{rune.maxLevel}!", new Color(0.45f, 0.9f, 1f, 1f));
        }
        else
        {
            int lvl = SaveManager.GetRuneLevel(rune.runeId);
            int nextCost = rune.GetCostForNextLevel(lvl);
            string msg = nextCost < 0
                ? $"{rune.displayName} đã đạt cấp tối đa."
                : $"Không đủ Soul Shards để nâng {rune.displayName} (cần {nextCost}).";
            SetStatusMessage(msg, new Color(1f, 0.5f, 0.35f, 1f));
        }

        RefreshAllUI();
    }

    public void OnRefundAllRunesClicked()
    {
        if (catalog == null) return;
        int refunded = SaveManager.RefundAllRunes(catalog.runes);
        if (refunded > 0)
        {
            SetStatusMessage($"Đã hoàn trả toàn bộ Ngọc (+{refunded} Soul Shards)!", new Color(1f, 0.85f, 0.35f, 1f));
        }
        else
        {
            SetStatusMessage("Chưa có Ngọc nào được nâng để hoàn trả.", new Color(0.8f, 0.8f, 0.85f, 1f));
        }

        RefreshAllUI();
    }

    private void RefreshCurrencyUI(int soulShards)
    {
        if (soulShardsText != null)
        {
            soulShardsText.text = $"SOUL SHARDS: <color=#C58CFF>{soulShards}</color>   <size=15><color=#9AA4B2>(F5: +200 Debug)</color></size>";
        }

        if (runesPopupShardsText != null)
        {
            runesPopupShardsText.text = $"SOUL SHARDS HIỆN CÓ: <color=#C58CFF>{soulShards}</color>";
        }
    }

    private void RefreshDarknessUI(PlayerSaveData data)
    {
        int selected = Mathf.Clamp(GameSessionData.SelectedDarkness, 0, data.highestUnlockedDarkness);
        int maxDarkness = catalog != null ? catalog.MaxDarknessLevel : 15;

        if (darknessLevelText != null)
        {
            darknessLevelText.text = $"DARKNESS  {selected} / {data.highestUnlockedDarkness}  <size=14><color=#8F98A8>(Tối đa {maxDarkness})</color></size>";
        }

        if (darknessSummaryText != null)
        {
            DarknessModifiers mods = catalog != null
                ? catalog.GetDarknessModifiers(selected)
                : DarknessModifiers.Neutral;
            darknessSummaryText.text = selected == 0
                ? "Chuẩn Alpha (x1.00) | Thắng trận để mở Darkness +1"
                : mods.BuildSummaryText();
        }

        if (darknessPrevBtn != null)
        {
            darknessPrevBtn.interactable = selected > 0;
        }

        if (darknessNextBtn != null)
        {
            darknessNextBtn.interactable = selected < data.highestUnlockedDarkness;
        }
    }

    private void RefreshRunesUI(int soulShards)
    {
        if (catalog == null || runeSlots == null) return;

        for (int i = 0; i < runeSlots.Count; i++)
        {
            RuneSlotView slot = runeSlots[i];
            if (slot == null) continue;

            RuneDataSO rune = catalog.GetRuneById(slot.runeId);
            if (rune == null && catalog.runes != null && i < catalog.runes.Count)
            {
                rune = catalog.runes[i];
            }
            if (rune == null) continue;

            slot.runeId = rune.runeId;
            int currentLevel = SaveManager.GetRuneLevel(rune.runeId);
            int nextCost = rune.GetCostForNextLevel(currentLevel);

            if (slot.iconImage != null && rune.icon != null)
            {
                slot.iconImage.sprite = rune.icon;
                slot.iconImage.color = currentLevel > 0 ? Color.white : new Color(0.7f, 0.7f, 0.75f, 0.9f);
            }

            if (slot.titleText != null)
            {
                slot.titleText.text = rune.displayName;
                slot.titleText.color = rune.accentColor;
            }

            if (slot.levelText != null)
            {
                slot.levelText.text = $"Cấp {currentLevel} / {rune.maxLevel}";
            }

            if (slot.descText != null)
            {
                slot.descText.text = $"{rune.description}\n<color=#88FFBB>{rune.BuildBonusSummary(currentLevel)}</color>";
            }

            if (slot.upgradeButton != null)
            {
                bool isMax = nextCost < 0;
                slot.upgradeButton.interactable = !isMax && soulShards >= nextCost;
                if (slot.upgradeButtonText != null)
                {
                    slot.upgradeButtonText.text = isMax ? "TỐI ĐA" : $"NÂNG CẤP ({nextCost})";
                }
            }
        }
    }

    private void SetStatusMessage(string message, Color color)
    {
        if (statusMessageText == null) return;
        statusMessageText.text = message;
        statusMessageText.color = color;
    }

    private void BindListenersOnce()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (unlockCharacterBtn != null) unlockCharacterBtn.onClick.AddListener(OnUnlockCharacterClicked);
        if (unlockWeaponBtn != null) unlockWeaponBtn.onClick.AddListener(OnUnlockWeaponClicked);
        if (darknessPrevBtn != null) darknessPrevBtn.onClick.AddListener(() => ChangeDarkness(-1));
        if (darknessNextBtn != null) darknessNextBtn.onClick.AddListener(() => ChangeDarkness(1));
        if (openRunesBtn != null) openRunesBtn.onClick.AddListener(OpenRunesPopup);
        if (closeRunesBtn != null) closeRunesBtn.onClick.AddListener(CloseRunesPopup);
        if (refundRunesBtn != null) refundRunesBtn.onClick.AddListener(OnRefundAllRunesClicked);

        if (runeSlots != null)
        {
            for (int i = 0; i < runeSlots.Count; i++)
            {
                RuneSlotView slot = runeSlots[i];
                if (slot != null && slot.upgradeButton != null)
                {
                    string capturedId = slot.runeId;
                    slot.upgradeButton.onClick.AddListener(() => OnUpgradeRuneClicked(capturedId));
                }
            }
        }
    }

    public void ConfigureReferences(
        MetaProgressionCatalogSO metaCatalog,
        HubManager hub,
        TextMeshProUGUI shardsText,
        TextMeshProUGUI statusText,
        Button unlockChar,
        TextMeshProUGUI unlockCharText,
        Button unlockWep,
        TextMeshProUGUI unlockWepText,
        Button deployBtn,
        Button dPrevBtn,
        Button dNextBtn,
        TextMeshProUGUI dLevelText,
        TextMeshProUGUI dSummaryText,
        Button openRunes,
        GameObject runesPanel,
        Button closeRunes,
        Button refundRunes,
        TextMeshProUGUI popupShardsText,
        List<RuneSlotView> slots)
    {
        catalog = metaCatalog;
        hubManager = hub;
        soulShardsText = shardsText;
        statusMessageText = statusText;
        unlockCharacterBtn = unlockChar;
        unlockCharacterBtnText = unlockCharText;
        unlockWeaponBtn = unlockWep;
        unlockWeaponBtnText = unlockWepText;
        deployButton = deployBtn;
        darknessPrevBtn = dPrevBtn;
        darknessNextBtn = dNextBtn;
        darknessLevelText = dLevelText;
        darknessSummaryText = dSummaryText;
        openRunesBtn = openRunes;
        runesOverlayPanel = runesPanel;
        closeRunesBtn = closeRunes;
        refundRunesBtn = refundRunes;
        runesPopupShardsText = popupShardsText;
        runeSlots = slots ?? new List<RuneSlotView>();
    }
}
