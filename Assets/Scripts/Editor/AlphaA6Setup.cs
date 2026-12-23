#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AlphaA6Setup
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string HubScenePath = "Assets/Scenes/Hub.unity";

    private const string MetaSOFolder = "Assets/ScriptableObjects/Meta";
    private const string RunesSOFolder = "Assets/ScriptableObjects/Meta/Runes";
    private const string IconsFolder = "Assets/Free - Raven Fantasy Icons/Free - Raven Fantasy Icons/Separated Files/64x64";

    private const string DarknessConfigPath = "Assets/ScriptableObjects/Meta/DarknessConfig_Alpha.asset";
    private const string MetaCatalogPath = "Assets/ScriptableObjects/Meta/MetaCatalog_Alpha.asset";

    private const string PistolAssetPath = "Assets/ScriptableObjects/Weapons/Pistol.asset";
    private const string ShotgunAssetPath = "Assets/ScriptableObjects/Weapons/Shotgun.asset";
    private const string ArcRifleAssetPath = "Assets/ScriptableObjects/Weapons/ArcRifle.asset";

    [MenuItem("Dark Minutes/Alpha Setup/Stage A6 - Meta-Progression (Save, Runes & Darkness)")]
    public static void RunStageA6Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[AlphaA6Setup] Đã hủy thiết lập vì Scene hiện tại chưa được lưu.");
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;

        EnsureFolderExists(MetaSOFolder);
        EnsureFolderExists(RunesSOFolder);

        // 1. Tạo / cập nhật 6 RuneDataSO, DarknessConfig_Alpha & MetaCatalog_Alpha và lưu ngay trước khi mở Scene khác
        MetaProgressionCatalogSO catalog = CreateOrUpdateMetaCatalog();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        catalog = AssetDatabase.LoadAssetAtPath<MetaProgressionCatalogSO>(MetaCatalogPath);

        // 2. Thiết lập MainMenu.unity (Play/Characters/Upgrades -> Hub, Quit -> QuitGame)
        bool mainMenuOk = SetupMainMenuScene();

        // 3. Thiết lập GameScene.unity & lưu lại
        bool gameSceneOk = SetupGameScene(catalog);

        // 4. Thiết lập Hub.unity (đủ 6 ô Ngọc) & lưu lại
        bool hubSceneOk = SetupHubScene(catalog, out int createdRuneSlots);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 5. Mở lại Scene ban đầu
        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            if (SceneManager.GetActiveScene().path != originalScenePath)
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }
        }

        Debug.Log(
            $"[AlphaA6Setup] Hoàn tất Chặng A6: Đã tạo 6 Ngọc (Runes), DarknessConfig_Alpha (0-15), MetaCatalog_Alpha; " +
            $"cấu hình MainMenu={(mainMenuOk ? "OK" : "SKIP")}, GameScene={(gameSceneOk ? "OK" : "SKIP")}, Hub={(hubSceneOk ? "OK" : "SKIP")}, RuneSlots={createdRuneSlots} và đã lưu các Scene."
        );
    }

    private static MetaProgressionCatalogSO CreateOrUpdateMetaCatalog()
    {
        List<string> iconPaths = CollectIconPaths();

        List<RuneDataSO> runes = new List<RuneDataSO>
        {
            CreateOrUpdateRune(
                $"{RunesSOFolder}/Rune_Vitality.asset",
                "rune_vitality",
                "Ngọc Sinh Mệnh",
                "Gia tăng Tim tối đa khi bắt đầu trận sinh tồn.",
                maxLevel: 3,
                baseCost: 60,
                costStep: 40,
                new Color(1f, 0.42f, 0.52f, 1f),
                LoadIconByIndex(iconPaths, 2),
                new[] { new StatModifierEntry(StatType.MaxHP, StatModType.Flat, 1f) }
            ),
            CreateOrUpdateRune(
                $"{RunesSOFolder}/Rune_Might.asset",
                "rune_might",
                "Ngọc Sức Mạnh",
                "Cường hóa sát thương nền của mọi loại vũ khí.",
                maxLevel: 5,
                baseCost: 50,
                costStep: 35,
                new Color(1f, 0.48f, 0.25f, 1f),
                LoadIconByIndex(iconPaths, 14),
                new[] { new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.08f) }
            ),
            CreateOrUpdateRune(
                $"{RunesSOFolder}/Rune_Haste.asset",
                "rune_haste",
                "Ngọc Tốc Chiến",
                "Tăng tốc độ di chuyển và nhịp độ xả đạn.",
                maxLevel: 4,
                baseCost: 55,
                costStep: 35,
                new Color(0.35f, 0.92f, 0.72f, 1f),
                LoadIconByIndex(iconPaths, 28),
                new[]
                {
                    new StatModifierEntry(StatType.MoveSpeed, StatModType.PercentAdd, 0.06f),
                    new StatModifierEntry(StatType.FireRate, StatModType.PercentAdd, 0.08f)
                }
            ),
            CreateOrUpdateRune(
                $"{RunesSOFolder}/Rune_QuickHands.asset",
                "rune_quick_hands",
                "Ngọc Tái Nạp",
                "Rút ngắn thời gian nạp đạn và mở rộng băng đạn.",
                maxLevel: 4,
                baseCost: 50,
                costStep: 30,
                new Color(1f, 0.84f, 0.35f, 1f),
                LoadIconByIndex(iconPaths, 40),
                new[]
                {
                    new StatModifierEntry(StatType.ReloadSpeed, StatModType.PercentAdd, 0.12f),
                    new StatModifierEntry(StatType.MaxAmmo, StatModType.Flat, 2f)
                }
            ),
            CreateOrUpdateRune(
                $"{RunesSOFolder}/Rune_Precision.asset",
                "rune_precision",
                "Ngọc Chí Mạng",
                "Tăng tỷ lệ và sát thương đòn đánh chí mạng.",
                maxLevel: 4,
                baseCost: 55,
                costStep: 40,
                new Color(0.95f, 0.75f, 0.22f, 1f),
                LoadIconByIndex(iconPaths, 52),
                new[]
                {
                    new StatModifierEntry(StatType.CritChance, StatModType.Flat, 0.04f),
                    new StatModifierEntry(StatType.CritDamage, StatModType.Flat, 0.15f)
                }
            ),
            CreateOrUpdateRune(
                $"{RunesSOFolder}/Rune_Magnetism.asset",
                "rune_magnetism",
                "Ngọc Hấp Thụ",
                "Mở rộng phạm vi hút Essence và tăng tốc độ bay đạn.",
                maxLevel: 3,
                baseCost: 45,
                costStep: 30,
                new Color(0.55f, 0.75f, 1f, 1f),
                LoadIconByIndex(iconPaths, 64),
                new[]
                {
                    new StatModifierEntry(StatType.PickupRadius, StatModType.PercentAdd, 0.20f),
                    new StatModifierEntry(StatType.ProjectileSpeed, StatModType.PercentAdd, 0.08f)
                }
            )
        };

        DarknessConfigSO darknessConfig = AssetDatabase.LoadAssetAtPath<DarknessConfigSO>(DarknessConfigPath);
        bool isNewDarkness = darknessConfig == null;
        if (isNewDarkness)
        {
            darknessConfig = ScriptableObject.CreateInstance<DarknessConfigSO>();
        }
        darknessConfig.maxDarknessLevel = 15;
        darknessConfig.enemyHpPerLevel = 0.12f;
        darknessConfig.enemySpeedPerLevel = 0.03f;
        darknessConfig.spawnIntervalReductionPerLevel = 0.03f;
        darknessConfig.minSpawnIntervalMultiplier = 0.55f;
        darknessConfig.xpGainPerLevel = 0.05f;
        darknessConfig.shardRewardPerLevel = 0.15f;
        if (isNewDarkness)
        {
            AssetDatabase.CreateAsset(darknessConfig, DarknessConfigPath);
        }
        else
        {
            EditorUtility.SetDirty(darknessConfig);
        }

        MetaProgressionCatalogSO catalog = AssetDatabase.LoadAssetAtPath<MetaProgressionCatalogSO>(MetaCatalogPath);
        bool isNewCatalog = catalog == null;
        if (isNewCatalog)
        {
            catalog = ScriptableObject.CreateInstance<MetaProgressionCatalogSO>();
        }
        catalog.runes = runes;
        catalog.darknessConfig = darknessConfig;
        catalog.femaleCharacterCost = 120;
        catalog.weaponAxeShotgunCost = 100;
        catalog.weaponStaffArcRifleCost = 150;
        if (isNewCatalog)
        {
            AssetDatabase.CreateAsset(catalog, MetaCatalogPath);
        }
        else
        {
            EditorUtility.SetDirty(catalog);
        }

        return catalog;
    }

    private static RuneDataSO CreateOrUpdateRune(
        string assetPath,
        string runeId,
        string displayName,
        string description,
        int maxLevel,
        int baseCost,
        int costStep,
        Color accentColor,
        Sprite icon,
        StatModifierEntry[] modifiers)
    {
        RuneDataSO rune = AssetDatabase.LoadAssetAtPath<RuneDataSO>(assetPath);
        bool isNew = rune == null;
        if (isNew)
        {
            rune = ScriptableObject.CreateInstance<RuneDataSO>();
        }

        rune.runeId = runeId;
        rune.displayName = displayName;
        rune.description = description;
        rune.maxLevel = maxLevel;
        rune.baseCost = baseCost;
        rune.costStep = costStep;
        rune.accentColor = accentColor;
        if (icon != null)
        {
            rune.icon = icon;
        }
        rune.modifiersPerLevel = modifiers != null ? new List<StatModifierEntry>(modifiers) : new List<StatModifierEntry>();

        if (isNew)
        {
            AssetDatabase.CreateAsset(rune, assetPath);
        }
        else
        {
            EditorUtility.SetDirty(rune);
        }

        return rune;
    }

    private static bool SetupGameScene(MetaProgressionCatalogSO catalog)
    {
        if (!File.Exists(GameScenePath))
        {
            Debug.LogWarning($"[AlphaA6Setup] Không tìm thấy '{GameScenePath}'.");
            return false;
        }

        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // 1. Gắn MetaProgressionApplier dưới GameSystems
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
        }

        MetaProgressionApplier applier = UnityEngine.Object.FindFirstObjectByType<MetaProgressionApplier>(FindObjectsInactive.Include);
        if (applier == null)
        {
            GameObject applierGo = new GameObject("MetaProgressionApplier");
            applierGo.transform.SetParent(systemsRoot.transform, false);
            applier = applierGo.AddComponent<MetaProgressionApplier>();
        }
        applier.SetCatalog(catalog);
        EditorUtility.SetDirty(applier);

        // 2. Đồng bộ danh sách 3 WeaponDataSO vào WeaponController
        WeaponController weaponCtrl = UnityEngine.Object.FindFirstObjectByType<WeaponController>(FindObjectsInactive.Include);
        if (weaponCtrl != null)
        {
            List<WeaponDataSO> weaponAssets = new List<WeaponDataSO>();
            WeaponDataSO pistol = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(PistolAssetPath);
            WeaponDataSO shotgun = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(ShotgunAssetPath);
            WeaponDataSO arcRifle = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(ArcRifleAssetPath);
            if (pistol != null) weaponAssets.Add(pistol);
            if (shotgun != null) weaponAssets.Add(shotgun);
            if (arcRifle != null) weaponAssets.Add(arcRifle);

            if (weaponAssets.Count > 0)
            {
                weaponCtrl.SetAvailableWeapons(weaponAssets);
                EditorUtility.SetDirty(weaponCtrl);
            }
        }

        // 3. Dựng MetaRewardText trên Defeat_Panel & Victory_Panel (idempotent)
        TMP_FontAsset sharedFont = FindSharedFont(GameObject.Find("InGameHUD_Canvas"));
        TextMeshProUGUI defeatRewardTmp = EnsureRewardTextOnCard("Defeat_Panel/Defeat_Card", sharedFont);
        TextMeshProUGUI victoryRewardTmp = EnsureRewardTextOnCard("Victory_Panel/Victory_Card", sharedFont);

        GameOverUIController gameOverCtrl = UnityEngine.Object.FindFirstObjectByType<GameOverUIController>(FindObjectsInactive.Include);
        if (gameOverCtrl != null)
        {
            gameOverCtrl.SetRewardTexts(defeatRewardTmp, victoryRewardTmp);
            EditorUtility.SetDirty(gameOverCtrl);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static TextMeshProUGUI EnsureRewardTextOnCard(string relativeCardPath, TMP_FontAsset font)
    {
        GameObject canvasGo = GameObject.Find("InGameHUD_Canvas");
        if (canvasGo == null) return null;

        Transform cardTf = canvasGo.transform.Find(relativeCardPath);
        if (cardTf == null) return null;

        Transform oldReward = cardTf.Find("MetaRewardText");
        if (oldReward != null)
        {
            UnityEngine.Object.DestroyImmediate(oldReward.gameObject);
        }

        GameObject rewardGo = CreateText(
            "MetaRewardText",
            cardTf,
            "NHẬN THƯỞNG: +0 SOUL SHARDS | DARKNESS 0",
            21f,
            FontStyles.Bold,
            new Color(0.86f, 0.72f, 1f, 1f),
            font
        );
        SetAnchored(rewardGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -158f), new Vector2(640f, 54f));
        return rewardGo.GetComponent<TextMeshProUGUI>();
    }

    private static bool SetupMainMenuScene()
    {
        if (!File.Exists(MainMenuScenePath))
        {
            Debug.LogWarning($"[AlphaA6Setup] Không tìm thấy '{MainMenuScenePath}'.");
            return false;
        }

        Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        MainMenu mainMenu = UnityEngine.Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (mainMenu == null)
        {
            Debug.LogWarning("[AlphaA6Setup] Không tìm thấy component MainMenu trong MainMenu.unity.");
            return false;
        }

        SerializedObject so = new SerializedObject(mainMenu);
        SerializedProperty gameSceneProp = so.FindProperty("gameSceneName");
        if (gameSceneProp != null)
        {
            gameSceneProp.stringValue = "Hub";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        WirePersistentButtonClick("PlayButton", mainMenu.PlayGame);
        WirePersistentButtonClick("CharactersButton", mainMenu.PlayGame);
        WirePersistentButtonClick("UpgradesButton", mainMenu.PlayGame);
        WirePersistentButtonClick("QuitButton", mainMenu.QuitGame);

        EditorUtility.SetDirty(mainMenu);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static void WirePersistentButtonClick(string buttonName, UnityEngine.Events.UnityAction action)
    {
        Button[] buttons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null || btn.gameObject.name != buttonName) continue;

            for (int listenerIndex = btn.onClick.GetPersistentEventCount() - 1; listenerIndex >= 0; listenerIndex--)
            {
                UnityEventTools.RemovePersistentListener(btn.onClick, listenerIndex);
            }

            UnityEventTools.AddPersistentListener(btn.onClick, action);
            EditorUtility.SetDirty(btn);
            return;
        }

        Debug.LogWarning($"[AlphaA6Setup] Không tìm thấy nút '{buttonName}' trong MainMenu.unity.");
    }

    private static bool SetupHubScene(MetaProgressionCatalogSO catalog, out int createdRuneSlots)
    {
        createdRuneSlots = 0;

        if (!File.Exists(HubScenePath))
        {
            Debug.LogWarning($"[AlphaA6Setup] Không tìm thấy '{HubScenePath}'.");
            return false;
        }

        if (catalog == null)
        {
            catalog = AssetDatabase.LoadAssetAtPath<MetaProgressionCatalogSO>(MetaCatalogPath);
        }

        if (catalog != null && (catalog.runes == null || catalog.runes.Count == 0))
        {
            string[] runeGuids = AssetDatabase.FindAssets("t:RuneDataSO", new[] { RunesSOFolder });
            List<RuneDataSO> fallbackRunes = new List<RuneDataSO>();
            for (int i = 0; i < runeGuids.Length; i++)
            {
                string runePath = AssetDatabase.GUIDToAssetPath(runeGuids[i]);
                RuneDataSO rune = AssetDatabase.LoadAssetAtPath<RuneDataSO>(runePath);
                if (rune != null)
                {
                    fallbackRunes.Add(rune);
                }
            }
            if (fallbackRunes.Count > 0)
            {
                catalog.runes = fallbackRunes;
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
        }

        Scene scene = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
        GameObject canvasGo = GameObject.Find("Canvas");
        if (canvasGo == null)
        {
            Debug.LogWarning("[AlphaA6Setup] Hub.unity không có Canvas. Hãy chạy 'Dark Minutes/Setup Hub UI' trước.");
            return false;
        }

        HubManager hubManager = UnityEngine.Object.FindFirstObjectByType<HubManager>(FindObjectsInactive.Include);
        if (hubManager == null)
        {
            Debug.LogWarning("[AlphaA6Setup] Không tìm thấy HubManager trong Hub.unity.");
            return false;
        }

        TMP_FontAsset sharedFont = FindSharedFont(canvasGo);
        Transform charPanel = canvasGo.transform.Find("CharacterSelectionPanel");
        Transform wepPanel = canvasGo.transform.Find("WeaponSelectionPanel");
        Transform deployTf = canvasGo.transform.Find("DeployButton");
        Button deployBtn = deployTf != null ? deployTf.GetComponent<Button>() : null;

        // Dọn các UI của Chặng A6 nếu đã tồn tại để chạy lại hoàn toàn idempotent
        DestroyChildIfExists(canvasGo.transform, "SoulShards_TopBar");
        DestroyChildIfExists(canvasGo.transform, "DarknessSelector_Panel");
        DestroyChildIfExists(canvasGo.transform, "OpenRunesBtn");
        DestroyChildIfExists(canvasGo.transform, "MetaStatusText");
        DestroyChildIfExists(canvasGo.transform, "RunesOverlay_Panel");
        if (charPanel != null) DestroyChildIfExists(charPanel, "UnlockCharacterBtn");
        if (wepPanel != null) DestroyChildIfExists(wepPanel, "UnlockWeaponBtn");

        // 1. Soul Shards Top-Right Bar
        GameObject shardsBar = CreatePanel("SoulShards_TopBar", canvasGo.transform, Vector2.zero, new Vector2(390f, 54f), new Color(0.11f, 0.09f, 0.18f, 0.94f));
        RectTransform shardsRt = shardsBar.GetComponent<RectTransform>();
        shardsRt.anchorMin = new Vector2(1f, 1f);
        shardsRt.anchorMax = new Vector2(1f, 1f);
        shardsRt.pivot = new Vector2(1f, 1f);
        shardsRt.anchoredPosition = new Vector2(-35f, -35f);
        shardsRt.sizeDelta = new Vector2(390f, 54f);
        GameObject shardsTmpGo = CreateText("SoulShardsText", shardsBar.transform, "SOUL SHARDS: 100", 20f, FontStyles.Bold, new Color(0.9f, 0.78f, 1f, 1f), sharedFont);
        SetFullScreenStretch(shardsTmpGo.GetComponent<RectTransform>());
        TextMeshProUGUI soulShardsText = shardsTmpGo.GetComponent<TextMeshProUGUI>();

        // 2. Nút Mở Bảng Ngọc (Top-Left)
        Button openRunesBtn = CreateButton("OpenRunesBtn", canvasGo.transform, "BẢNG NGỌC (RUNES)", Vector2.zero, new Vector2(300f, 54f), sharedFont, new Color(0.28f, 0.2f, 0.48f, 1f));
        RectTransform openRunesRt = openRunesBtn.GetComponent<RectTransform>();
        openRunesRt.anchorMin = new Vector2(0f, 1f);
        openRunesRt.anchorMax = new Vector2(0f, 1f);
        openRunesRt.pivot = new Vector2(0f, 1f);
        openRunesRt.anchoredPosition = new Vector2(35f, -35f);
        openRunesRt.sizeDelta = new Vector2(300f, 54f);

        // 3. Nút Mở Khóa Nhân vật & Vũ khí
        Button unlockCharBtn = null;
        TextMeshProUGUI unlockCharBtnText = null;
        if (charPanel != null)
        {
            unlockCharBtn = CreateButton("UnlockCharacterBtn", charPanel, "MỞ KHÓA (120 SHARDS)", new Vector2(0f, -322f), new Vector2(320f, 44f), sharedFont, new Color(0.55f, 0.34f, 0.12f, 1f));
            unlockCharBtnText = unlockCharBtn.GetComponentInChildren<TextMeshProUGUI>();
            unlockCharBtn.gameObject.SetActive(false);
        }

        Button unlockWepBtn = null;
        TextMeshProUGUI unlockWepBtnText = null;
        if (wepPanel != null)
        {
            unlockWepBtn = CreateButton("UnlockWeaponBtn", wepPanel, "MỞ KHÓA (100 SHARDS)", new Vector2(0f, -322f), new Vector2(320f, 44f), sharedFont, new Color(0.55f, 0.34f, 0.12f, 1f));
            unlockWepBtnText = unlockWepBtn.GetComponentInChildren<TextMeshProUGUI>();
            unlockWepBtn.gameObject.SetActive(false);
        }

        // 4. Thông báo trạng thái Meta phía trên thanh chọn Darkness
        GameObject statusGo = CreateText("MetaStatusText", canvasGo.transform, string.Empty, 17f, FontStyles.Bold, new Color(1f, 0.85f, 0.4f, 1f), sharedFont);
        SetAnchored(statusGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-25f, -400f), new Vector2(760f, 28f));
        TextMeshProUGUI statusText = statusGo.GetComponent<TextMeshProUGUI>();

        // 5. Bộ chọn Độ khó Darkness 0–15 giữa BackButton & DeployButton
        GameObject darkPanel = CreatePanel("DarknessSelector_Panel", canvasGo.transform, new Vector2(-25f, -458f), new Vector2(450f, 82f), new Color(0.11f, 0.11f, 0.17f, 0.95f));
        Button darkPrevBtn = CreateButton("DarknessPrevBtn", darkPanel.transform, "<", new Vector2(-185f, 0f), new Vector2(54f, 54f), sharedFont, new Color(0.22f, 0.24f, 0.34f, 1f));
        Button darkNextBtn = CreateButton("DarknessNextBtn", darkPanel.transform, ">", new Vector2(185f, 0f), new Vector2(54f, 54f), sharedFont, new Color(0.22f, 0.24f, 0.34f, 1f));

        GameObject darkLevelGo = CreateText("DarknessLevelText", darkPanel.transform, "DARKNESS  0 / 0", 20f, FontStyles.Bold, new Color(1f, 0.72f, 0.35f, 1f), sharedFont);
        SetAnchored(darkLevelGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(310f, 30f));
        TextMeshProUGUI darkLevelText = darkLevelGo.GetComponent<TextMeshProUGUI>();

        GameObject darkSummaryGo = CreateText("DarknessSummaryText", darkPanel.transform, "Chuẩn Alpha (x1.00)", 13f, FontStyles.Normal, new Color(0.82f, 0.86f, 0.92f, 1f), sharedFont);
        SetAnchored(darkSummaryGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(310f, 28f));
        TextMeshProUGUI darkSummaryText = darkSummaryGo.GetComponent<TextMeshProUGUI>();

        // 6. Popup Bảng Ngọc (RunesOverlay_Panel) - Lưới 2x3 cho 6 Runes
        GameObject runesOverlay = CreatePanel("RunesOverlay_Panel", canvasGo.transform, Vector2.zero, Vector2.zero, new Color(0.02f, 0.02f, 0.04f, 0.88f));
        SetFullScreenStretch(runesOverlay.GetComponent<RectTransform>());

        GameObject runesCard = CreatePanel("RunesCard", runesOverlay.transform, Vector2.zero, new Vector2(1180f, 760f), new Color(0.09f, 0.1f, 0.15f, 0.98f));

        GameObject rTitleGo = CreateText("RunesTitle", runesCard.transform, "BẢNG NGỌC CỔ ĐẠI (RUNES)", 34f, FontStyles.Bold, new Color(0.82f, 0.65f, 1f, 1f), sharedFont);
        SetAnchored(rTitleGo.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(700f, 44f));

        GameObject rShardsGo = CreateText("RunesPopupShardsText", runesCard.transform, "SOUL SHARDS HIỆN CÓ: 100", 20f, FontStyles.Bold, Color.white, sharedFont);
        SetAnchored(rShardsGo.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(600f, 32f));
        TextMeshProUGUI runesPopupShardsText = rShardsGo.GetComponent<TextMeshProUGUI>();

        List<HubMetaUIController.RuneSlotView> slotViews = new List<HubMetaUIController.RuneSlotView>();
        int slotCount = catalog != null && catalog.runes != null ? catalog.runes.Count : 0;
        for (int i = 0; i < slotCount; i++)
        {
            RuneDataSO rune = catalog.runes[i];
            if (rune == null) continue;

            int col = i % 3;
            int row = i / 3;
            float x = (col - 1) * 375f;
            float y = 145f - row * 245f;

            GameObject slotPanel = CreatePanel($"RuneSlot_{rune.runeId}", runesCard.transform, new Vector2(x, y), new Vector2(350f, 220f), new Color(0.13f, 0.15f, 0.22f, 1f));

            GameObject iconBg = CreatePanel("IconBg", slotPanel.transform, new Vector2(-120f, 58f), new Vector2(66f, 66f), new Color(0.07f, 0.08f, 0.12f, 1f));
            GameObject iconGo = CreateUIElement("RuneIcon", iconBg.transform);
            SetAnchored(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            if (rune.icon != null) iconImg.sprite = rune.icon;

            GameObject nameGo = CreateText("RuneTitle", slotPanel.transform, rune.displayName, 20f, FontStyles.Bold, rune.accentColor, sharedFont);
            TextMeshProUGUI nameTmp = nameGo.GetComponent<TextMeshProUGUI>();
            nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
            SetAnchored(nameGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(40f, 70f), new Vector2(235f, 32f));

            GameObject lvlGo = CreateText("RuneLevel", slotPanel.transform, $"Cấp 0 / {rune.maxLevel}", 16f, FontStyles.Bold, new Color(0.95f, 0.9f, 0.55f, 1f), sharedFont);
            TextMeshProUGUI lvlTmp = lvlGo.GetComponent<TextMeshProUGUI>();
            lvlTmp.alignment = TextAlignmentOptions.MidlineLeft;
            SetAnchored(lvlGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(40f, 42f), new Vector2(235f, 26f));

            GameObject descGo = CreateText("RuneDesc", slotPanel.transform, rune.description, 14f, FontStyles.Normal, new Color(0.88f, 0.9f, 0.94f, 1f), sharedFont);
            TextMeshProUGUI descTmp = descGo.GetComponent<TextMeshProUGUI>();
            descTmp.alignment = TextAlignmentOptions.TopLeft;
            SetAnchored(descGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), new Vector2(316f, 74f));

            Button upgBtn = CreateButton("UpgradeRuneBtn", slotPanel.transform, $"NÂNG CẤP ({rune.baseCost})", new Vector2(0f, -78f), new Vector2(300f, 40f), sharedFont, new Color(0.24f, 0.42f, 0.28f, 1f));
            TextMeshProUGUI upgTmp = upgBtn.GetComponentInChildren<TextMeshProUGUI>();
            upgTmp.fontSize = 17f;

            slotViews.Add(new HubMetaUIController.RuneSlotView
            {
                runeId = rune.runeId,
                iconImage = iconImg,
                titleText = nameTmp,
                levelText = lvlTmp,
                descText = descTmp,
                upgradeButton = upgBtn,
                upgradeButtonText = upgTmp
            });
        }

        createdRuneSlots = slotViews.Count;

        Button refundBtn = CreateButton("RefundRunesBtn", runesCard.transform, "HOÀN TRẢ NGỌC (100%)", new Vector2(-190f, -325f), new Vector2(320f, 52f), sharedFont, new Color(0.52f, 0.25f, 0.18f, 1f));
        Button closeBtn = CreateButton("CloseRunesBtn", runesCard.transform, "ĐÓNG", new Vector2(190f, -325f), new Vector2(240f, 52f), sharedFont, new Color(0.26f, 0.28f, 0.36f, 1f));

        runesOverlay.SetActive(false);

        // 7. Gắn và wire HubMetaUIController lên HubController
        HubMetaUIController metaCtrl = hubManager.GetComponent<HubMetaUIController>();
        if (metaCtrl == null)
        {
            metaCtrl = hubManager.gameObject.AddComponent<HubMetaUIController>();
        }

        metaCtrl.ConfigureReferences(
            catalog,
            hubManager,
            soulShardsText,
            statusText,
            unlockCharBtn,
            unlockCharBtnText,
            unlockWepBtn,
            unlockWepBtnText,
            deployBtn,
            darkPrevBtn,
            darkNextBtn,
            darkLevelText,
            darkSummaryText,
            openRunesBtn,
            runesOverlay,
            closeBtn,
            refundBtn,
            runesPopupShardsText,
            slotViews
        );

        hubManager.SetMetaUIController(metaCtrl);
        EditorUtility.SetDirty(metaCtrl);
        EditorUtility.SetDirty(hubManager);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static List<string> CollectIconPaths()
    {
        List<string> paths = new List<string>();
        if (!Directory.Exists(IconsFolder))
        {
            Debug.LogWarning($"[AlphaA6Setup] Không tìm thấy thư mục icon: {IconsFolder}");
            return paths;
        }

        string[] files = Directory.GetFiles(IconsFolder, "*.png", SearchOption.TopDirectoryOnly);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < files.Length; i++)
        {
            paths.Add(files[i].Replace('\\', '/'));
        }

        return paths;
    }

    private static Sprite LoadIconByIndex(List<string> iconPaths, int index)
    {
        if (iconPaths == null || iconPaths.Count == 0) return null;

        int safeIndex = ((index % iconPaths.Count) + iconPaths.Count) % iconPaths.Count;
        string path = iconPaths[safeIndex];

        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is Sprite sprite)
            {
                return sprite;
            }
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static TMP_FontAsset FindSharedFont(GameObject root)
    {
        if (root != null)
        {
            TextMeshProUGUI existing = root.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existing != null && existing.font != null)
            {
                return existing.font;
            }
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static void DestroyChildIfExists(Transform parent, string childName)
    {
        if (parent == null) return;
        Transform child = parent.Find(childName);
        if (child != null)
        {
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    private static GameObject CreateUIElement(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void SetFullScreenStretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetAnchored(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static GameObject CreatePanel(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        GameObject panelGo = CreateUIElement(name, parent);
        SetAnchored(panelGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, size);
        Image img = panelGo.AddComponent<Image>();
        img.color = color;
        return panelGo;
    }

    private static GameObject CreateText(string name, Transform parent, string text, float fontSize, FontStyles style, Color color, TMP_FontAsset font)
    {
        GameObject textGo = CreateUIElement(name, parent);
        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        if (font != null) tmp.font = font;
        return textGo;
    }

    private static Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, TMP_FontAsset font, Color bgColor)
    {
        GameObject btnGo = CreatePanel(name, parent, pos, size, bgColor);
        Button btn = btnGo.AddComponent<Button>();

        GameObject lblGo = CreateText("Label", btnGo.transform, label, 18f, FontStyles.Bold, Color.white, font);
        SetFullScreenStretch(lblGo.GetComponent<RectTransform>());
        return btn;
    }

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath))
        {
            return;
        }

        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
#endif
