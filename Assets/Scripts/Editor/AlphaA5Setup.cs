#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AlphaA5Setup
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string AudioSOFolder = "Assets/ScriptableObjects/Audio";
    private const string SettingsFolder = "Assets/Settings";

    private const string PistolAssetPath = "Assets/ScriptableObjects/Weapons/Pistol.asset";
    private const string ShotgunAssetPath = "Assets/ScriptableObjects/Weapons/Shotgun.asset";
    private const string ArcRifleAssetPath = "Assets/ScriptableObjects/Weapons/ArcRifle.asset";
    private const string SoundLibraryPath = "Assets/ScriptableObjects/Audio/SoundLibrary_Alpha.asset";
    private const string VolumeProfilePath = "Assets/Settings/LastLightVolumeProfile.asset";

    [MenuItem("Dark Minutes/Alpha Setup/Stage A5 - Weapon Reload, URP 2D Lighting & SoundManager")]
    public static void RunStageA5Setup()
    {
        EnsureFolderExists(AudioSOFolder);
        EnsureFolderExists(SettingsFolder);

        if (SceneManager.GetActiveScene().path != GameScenePath && File.Exists(GameScenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }
            else
            {
                Debug.LogWarning("[AlphaA5Setup] Đã hủy thiết lập vì Scene hiện tại chưa được lưu.");
                return;
            }
        }

        // 1. Cập nhật thông số băng đạn & nạp đạn trên 3 WeaponDataSO
        UpdateWeaponData(PistolAssetPath, magSize: 12, reloadDuration: 1.35f, firingSpeedMult: 0.68f, bounce: 0);
        UpdateWeaponData(ShotgunAssetPath, magSize: 6, reloadDuration: 1.70f, firingSpeedMult: 0.65f, bounce: 0);
        UpdateWeaponData(ArcRifleAssetPath, magSize: 10, reloadDuration: 1.50f, firingSpeedMult: 0.70f, bounce: 1);

        // 2. Tạo/Cập nhật SoundLibrary_Alpha.asset & VolumeProfile LastLightVolumeProfile.asset
        SoundLibrarySO soundLib = CreateOrUpdateSoundLibrary();
        VolumeProfile volumeProfile = CreateOrUpdateVolumeProfile();

        // 3. Cấu hình Main Camera + GlobalVolume + URP 2D Lighting (chống trùng Global Light 2D)
        SetupCameraAndGlobalVolume(volumeProfile);
        SetupLighting2D();

        // 4. Cấu hình SoundManager dưới GameSystems
        SetupSoundManager(soundLib);

        // 5. Dựng WeaponAmmo_Panel (HUD) + WorldReloadBar_Canvas (SortingOrder 32000 trên đầu Player) + WeaponHUDController
        SetupWeaponHUDAndWorldReloadBar();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log(
            "[AlphaA5Setup] Hoàn tất Chặng A5: Đã cập nhật Pistol/Shotgun/ArcRifle, tạo SoundLibrary_Alpha & LastLightVolumeProfile (Bloom+Vignette), " +
            "bật Camera post-processing, cấu hình duy nhất 1 Global Light 2D + Player Point Light 2D, dựng SoundManager & Reload Bar (HUD + WorldSpace). " +
            "Nhấn Ctrl+S để lưu GameScene.unity."
        );
    }

    private static void UpdateWeaponData(string assetPath, int magSize, float reloadDuration, float firingSpeedMult, int bounce)
    {
        WeaponDataSO weapon = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(assetPath);
        if (weapon == null)
        {
            Debug.LogWarning($"[AlphaA5Setup] Không tìm thấy WeaponDataSO tại '{assetPath}'.");
            return;
        }

        weapon.magSize = Mathf.Max(1, magSize);
        weapon.reloadDuration = Mathf.Max(0.1f, reloadDuration);
        weapon.firingMoveSpeedMultiplier = Mathf.Clamp(firingSpeedMult, 0.2f, 1.2f);
        weapon.bounceCount = Mathf.Max(0, bounce);
        EditorUtility.SetDirty(weapon);
    }

    private static SoundLibrarySO CreateOrUpdateSoundLibrary()
    {
        SoundLibrarySO lib = AssetDatabase.LoadAssetAtPath<SoundLibrarySO>(SoundLibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<SoundLibrarySO>();
            AssetDatabase.CreateAsset(lib, SoundLibraryPath);
        }

        lib.masterVolume = 0.85f;
        lib.sfxVolume = 0.80f;
        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static VolumeProfile CreateOrUpdateVolumeProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(true);
        }
        EnsureVolumeComponentSubAsset(profile, bloom);
        bloom.active = true;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 0.88f;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.45f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.65f;
        EditorUtility.SetDirty(bloom);

        if (!profile.TryGet(out Vignette vignette))
        {
            vignette = profile.Add<Vignette>(true);
        }
        EnsureVolumeComponentSubAsset(profile, vignette);
        vignette.active = true;
        vignette.color.overrideState = true;
        vignette.color.value = new Color(0.03f, 0.02f, 0.06f, 1f);
        vignette.intensity.overrideState = true;
        vignette.intensity.value = 0.34f;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.42f;
        EditorUtility.SetDirty(vignette);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static void EnsureVolumeComponentSubAsset(VolumeProfile profile, VolumeComponent component)
    {
        if (profile == null || component == null) return;
        if (AssetDatabase.Contains(component) || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(component)))
        {
            return;
        }

        AssetDatabase.AddObjectToAsset(component, profile);
    }

    private static void SetupCameraAndGlobalVolume(VolumeProfile profile)
    {
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null)
            {
                camData = Undo.AddComponent<UniversalAdditionalCameraData>(mainCam.gameObject);
            }
            camData.renderPostProcessing = true;
            camData.volumeLayerMask |= 1; // Đảm bảo chứa Layer 0 (Default)
            EditorUtility.SetDirty(camData);
        }

        GameObject volGo = GameObject.Find("GlobalVolume");
        if (volGo == null)
        {
            volGo = new GameObject("GlobalVolume");
            Undo.RegisterCreatedObjectUndo(volGo, "Create GlobalVolume");
        }
        volGo.layer = 0;

        Volume vol = volGo.GetComponent<Volume>();
        if (vol == null)
        {
            vol = Undo.AddComponent<Volume>(volGo);
        }
        vol.enabled = true;
        vol.isGlobal = true;
        vol.priority = 1f;
        vol.weight = 1f;
        vol.sharedProfile = profile;
        EditorUtility.SetDirty(vol);
    }

    private static void SetupLighting2D()
    {
        // Chống trùng Global Light 2D trong URP 2D
        Light2D[] allLights = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Light2D globalLight = null;
        for (int i = 0; i < allLights.Length; i++)
        {
            Light2D l = allLights[i];
            if (l == null || l.lightType != Light2D.LightType.Global) continue;

            if (globalLight == null)
            {
                globalLight = l;
            }
            else
            {
                Undo.DestroyObjectImmediate(l.gameObject);
            }
        }

        if (globalLight == null)
        {
            GameObject gLightGo = new GameObject("GlobalLight2D");
            Undo.RegisterCreatedObjectUndo(gLightGo, "Create GlobalLight2D");
            globalLight = gLightGo.AddComponent<Light2D>();
        }

        globalLight.gameObject.name = "GlobalLight2D";
        globalLight.enabled = true;
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.color = new Color(0.58f, 0.64f, 0.82f, 1f);
        globalLight.intensity = 0.42f;
        EditorUtility.SetDirty(globalLight);

        // Player Point Light 2D
        Light2D playerLight = null;
        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            Transform child = playerGo.transform.Find("PlayerLight2D");
            GameObject pLightGo;
            if (child != null)
            {
                pLightGo = child.gameObject;
            }
            else
            {
                pLightGo = new GameObject("PlayerLight2D");
                Undo.RegisterCreatedObjectUndo(pLightGo, "Create PlayerLight2D");
                pLightGo.transform.SetParent(playerGo.transform, false);
            }
            pLightGo.transform.localPosition = Vector3.zero;

            playerLight = pLightGo.GetComponent<Light2D>();
            if (playerLight == null)
            {
                playerLight = pLightGo.AddComponent<Light2D>();
            }
            playerLight.enabled = true;
            playerLight.lightType = Light2D.LightType.Point;
            playerLight.color = new Color(1.0f, 0.84f, 0.58f, 1f);
            playerLight.intensity = 1.25f;
            playerLight.pointLightInnerRadius = 2.0f;
            playerLight.pointLightOuterRadius = 8.0f;
            playerLight.falloffIntensity = 0.55f;
            EditorUtility.SetDirty(playerLight);
        }

        // LastLightAtmosphereController dưới GameSystems
        GameObject systemsRoot = GetOrCreateGameSystems();
        LastLightAtmosphereController atmosphere = UnityEngine.Object.FindFirstObjectByType<LastLightAtmosphereController>();
        if (atmosphere == null)
        {
            GameObject atmGo = new GameObject("LastLightAtmosphereController");
            Undo.RegisterCreatedObjectUndo(atmGo, "Create LastLightAtmosphereController");
            atmGo.transform.SetParent(systemsRoot.transform, false);
            atmosphere = atmGo.AddComponent<LastLightAtmosphereController>();
        }
        atmosphere.SetLights(globalLight, playerLight);
        EditorUtility.SetDirty(atmosphere);
    }

    private static void SetupSoundManager(SoundLibrarySO soundLib)
    {
        GameObject systemsRoot = GetOrCreateGameSystems();
        SoundManager soundManager = UnityEngine.Object.FindFirstObjectByType<SoundManager>();
        if (soundManager == null)
        {
            GameObject smGo = new GameObject("SoundManager");
            Undo.RegisterCreatedObjectUndo(smGo, "Create SoundManager");
            smGo.transform.SetParent(systemsRoot.transform, false);
            soundManager = smGo.AddComponent<SoundManager>();
        }

        SerializedObject smSO = new SerializedObject(soundManager);
        smSO.FindProperty("soundLibrary").objectReferenceValue = soundLib;
        smSO.FindProperty("masterVolume").floatValue = 0.85f;
        smSO.FindProperty("isMuted").boolValue = false;
        smSO.ApplyModifiedProperties();
    }

    private static void SetupWeaponHUDAndWorldReloadBar()
    {
        WeaponController weaponCtrl = UnityEngine.Object.FindFirstObjectByType<WeaponController>();
        GameObject canvasGo = GameObject.Find("InGameHUD_Canvas");
        if (canvasGo == null)
        {
            Canvas anyCanvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (anyCanvas != null) canvasGo = anyCanvas.gameObject;
        }

        if (canvasGo == null)
        {
            Debug.LogWarning("[AlphaA5Setup] Không tìm thấy InGameHUD_Canvas để dựng WeaponAmmo_Panel!");
            return;
        }

        TMP_FontAsset sharedFont = TMP_Settings.defaultFontAsset;
        TextMeshProUGUI existingTmp = canvasGo.GetComponentInChildren<TextMeshProUGUI>(true);
        if (existingTmp != null && existingTmp.font != null)
        {
            sharedFont = existingTmp.font;
        }

        Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // 1. Canh StatusPanel sát góc trên bên trái & đặt WeaponAmmo_Panel ngay bên dưới
        float panelX = 20f;
        float panelY = -158f;
        float panelWidth = 460f;
        Transform statusPanelTf = canvasGo.transform.Find("StatusPanel");
        if (statusPanelTf != null && statusPanelTf.TryGetComponent(out RectTransform statusRt))
        {
            Undo.RecordObject(statusRt, "Align StatusPanel Top-Left");
            statusRt.anchorMin = new Vector2(0f, 1f);
            statusRt.anchorMax = new Vector2(0f, 1f);
            statusRt.pivot = new Vector2(0f, 1f);
            statusRt.anchoredPosition = new Vector2(20f, -20f);
            EditorUtility.SetDirty(statusRt);

            panelX = statusRt.anchoredPosition.x;
            panelWidth = statusRt.sizeDelta.x > 0f ? statusRt.sizeDelta.x : 460f;
            panelY = statusRt.anchoredPosition.y - statusRt.sizeDelta.y - 8f;
        }

        Transform oldAmmoPanel = canvasGo.transform.Find("WeaponAmmo_Panel");
        if (oldAmmoPanel != null)
        {
            Undo.DestroyObjectImmediate(oldAmmoPanel.gameObject);
        }

        GameObject panelGo = new GameObject("WeaponAmmo_Panel");
        Undo.RegisterCreatedObjectUndo(panelGo, "Create WeaponAmmo_Panel");
        panelGo.transform.SetParent(canvasGo.transform, false);

        RectTransform panelRt = panelGo.AddComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 1f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(panelX, panelY);
        panelRt.sizeDelta = new Vector2(panelWidth, 46f);

        Image panelBg = panelGo.AddComponent<Image>();
        panelBg.color = new Color(0.08f, 0.09f, 0.13f, 0.88f);

        GameObject ammoTextGo = new GameObject("AmmoText");
        ammoTextGo.transform.SetParent(panelGo.transform, false);
        RectTransform ammoRt = ammoTextGo.AddComponent<RectTransform>();
        ammoRt.anchorMin = new Vector2(0f, 0f);
        ammoRt.anchorMax = new Vector2(0.5f, 1f);
        ammoRt.offsetMin = new Vector2(14f, 4f);
        ammoRt.offsetMax = new Vector2(-4f, -4f);
        TextMeshProUGUI ammoTmp = ammoTextGo.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null) ammoTmp.font = sharedFont;
        ammoTmp.text = "AMMO  12 / 12";
        ammoTmp.fontSize = 18f;
        ammoTmp.fontStyle = FontStyles.Bold;
        ammoTmp.color = new Color(1f, 0.92f, 0.55f, 1f);
        ammoTmp.alignment = TextAlignmentOptions.MidlineLeft;

        GameObject autoAimGo = new GameObject("AutoAimText");
        autoAimGo.transform.SetParent(panelGo.transform, false);
        RectTransform autoAimRt = autoAimGo.AddComponent<RectTransform>();
        autoAimRt.anchorMin = new Vector2(0.5f, 0f);
        autoAimRt.anchorMax = new Vector2(1f, 1f);
        autoAimRt.offsetMin = new Vector2(4f, 4f);
        autoAimRt.offsetMax = new Vector2(-14f, -4f);
        TextMeshProUGUI autoAimTmp = autoAimGo.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null) autoAimTmp.font = sharedFont;
        autoAimTmp.text = "AUTO-AIM: OFF (Q)";
        autoAimTmp.fontSize = 15f;
        autoAimTmp.fontStyle = FontStyles.Bold;
        autoAimTmp.color = new Color(0.75f, 0.78f, 0.85f, 1f);
        autoAimTmp.alignment = TextAlignmentOptions.MidlineRight;

        // Thanh nạp đạn trên HUD
        GameObject hudReloadRoot = new GameObject("HUDReloadBar_Bg");
        hudReloadRoot.transform.SetParent(panelGo.transform, false);
        RectTransform hudReloadRt = hudReloadRoot.AddComponent<RectTransform>();
        hudReloadRt.anchorMin = new Vector2(0f, 0f);
        hudReloadRt.anchorMax = new Vector2(1f, 0f);
        hudReloadRt.pivot = new Vector2(0.5f, 0f);
        hudReloadRt.anchoredPosition = new Vector2(0f, 2f);
        hudReloadRt.sizeDelta = new Vector2(-16f, 6f);
        Image hudBgImg = hudReloadRoot.AddComponent<Image>();
        hudBgImg.color = new Color(0.18f, 0.2f, 0.25f, 1f);

        GameObject hudFillGo = new GameObject("HUDReloadBar_Fill");
        hudFillGo.transform.SetParent(hudReloadRoot.transform, false);
        RectTransform hudFillRt = hudFillGo.AddComponent<RectTransform>();
        hudFillRt.anchorMin = Vector2.zero;
        hudFillRt.anchorMax = Vector2.one;
        hudFillRt.offsetMin = Vector2.zero;
        hudFillRt.offsetMax = Vector2.zero;
        Image hudFillImg = hudFillGo.AddComponent<Image>();
        hudFillImg.sprite = uiSprite;
        hudFillImg.color = new Color(1f, 0.78f, 0.2f, 1f);
        hudFillImg.type = Image.Type.Filled;
        hudFillImg.fillMethod = Image.FillMethod.Horizontal;
        hudFillImg.fillAmount = 0f;
        hudReloadRoot.SetActive(false);

        // 2. World-Space Reload Bar trên đầu Player (sortingOrder 32000 nổi trên cây thông/Golem)
        Canvas worldCanvas = null;
        Image worldFillImg = null;
        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            Transform oldWorld = playerGo.transform.Find("WorldReloadBar_Canvas");
            if (oldWorld != null)
            {
                Undo.DestroyObjectImmediate(oldWorld.gameObject);
            }

            GameObject worldGo = new GameObject("WorldReloadBar_Canvas");
            Undo.RegisterCreatedObjectUndo(worldGo, "Create WorldReloadBar_Canvas");
            worldGo.transform.SetParent(playerGo.transform, false);

            float scaleCompensate = Mathf.Max(0.1f, Mathf.Abs(playerGo.transform.localScale.x));
            worldGo.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            worldGo.transform.localScale = Vector3.one * (0.01f / scaleCompensate);

            worldCanvas = worldGo.AddComponent<Canvas>();
            worldCanvas.renderMode = RenderMode.WorldSpace;
            worldCanvas.overrideSorting = true;
            worldCanvas.sortingOrder = 32000;

            RectTransform wcRt = worldGo.GetComponent<RectTransform>();
            wcRt.sizeDelta = new Vector2(110f, 16f);

            GameObject wBg = new GameObject("WorldReload_Bg");
            wBg.transform.SetParent(worldGo.transform, false);
            RectTransform wBgRt = wBg.AddComponent<RectTransform>();
            wBgRt.anchorMin = Vector2.zero;
            wBgRt.anchorMax = Vector2.one;
            wBgRt.offsetMin = Vector2.zero;
            wBgRt.offsetMax = Vector2.zero;
            Image wBgImg = wBg.AddComponent<Image>();
            wBgImg.color = new Color(0.05f, 0.06f, 0.08f, 0.92f);

            GameObject wFill = new GameObject("WorldReload_Fill");
            wFill.transform.SetParent(wBg.transform, false);
            RectTransform wFillRt = wFill.AddComponent<RectTransform>();
            wFillRt.anchorMin = Vector2.zero;
            wFillRt.anchorMax = Vector2.one;
            wFillRt.offsetMin = new Vector2(2f, 2f);
            wFillRt.offsetMax = new Vector2(-2f, -2f);
            worldFillImg = wFill.AddComponent<Image>();
            worldFillImg.sprite = uiSprite;
            worldFillImg.color = new Color(1f, 0.85f, 0.25f, 1f);
            worldFillImg.type = Image.Type.Filled;
            worldFillImg.fillMethod = Image.FillMethod.Horizontal;
            worldFillImg.fillAmount = 0f;

            worldGo.SetActive(false);
        }

        WeaponHUDController weaponHud = canvasGo.GetComponent<WeaponHUDController>();
        if (weaponHud == null)
        {
            weaponHud = Undo.AddComponent<WeaponHUDController>(canvasGo);
        }
        weaponHud.SetComponents(weaponCtrl, ammoTmp, autoAimTmp, hudReloadRoot, hudFillImg, worldCanvas, worldFillImg);
        EditorUtility.SetDirty(weaponHud);

        // Wire weaponController vào GameManager nếu có
        GameManager gm = UnityEngine.Object.FindFirstObjectByType<GameManager>();
        if (gm != null && weaponCtrl != null)
        {
            EditorUtility.SetDirty(gm);
        }

        Selection.activeGameObject = panelGo;
    }

    private static GameObject GetOrCreateGameSystems()
    {
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }
        return systemsRoot;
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
