#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AlphaA4Setup
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string CombatSOFolder = "Assets/ScriptableObjects/Combat";
    private const string AlphaUpgradesFolder = "Assets/ScriptableObjects/Upgrades/Alpha";
    private const string PrefabFolder = "Assets/Prefab";
    private const string IconsFolder = "Assets/Free - Raven Fantasy Icons/Free - Raven Fantasy Icons/Separated Files/64x64";

    private const string StatusConfigPath = "Assets/ScriptableObjects/Combat/StatusEffectConfig_Alpha.asset";
    private const string CurseHexMarkPath = "Assets/ScriptableObjects/Upgrades/Alpha/Upgrade_Curse_HexMark.asset";
    private const string CurseDoomHarvestPath = "Assets/ScriptableObjects/Upgrades/Alpha/Upgrade_Curse_DoomHarvest.asset";
    private const string LightningArcPrefabPath = "Assets/Prefab/LightningArcVFX.prefab";

    private static readonly string[] EnemyPrefabPaths =
    {
        "Assets/Prefab/Enemy_ShadowBeast.prefab",
        "Assets/Prefab/Enemy_ForestGhoul.prefab",
        "Assets/Prefab/Enemy_DarkWraith.prefab",
        "Assets/Prefab/Enemy_EliteGolem.prefab",
        "Assets/Prefab/Boss_OrangeGolem.prefab"
    };

    [MenuItem("Dark Minutes/Alpha Setup/Stage A4 - Status Effects & Lightning Chain")]
    public static void RunStageA4Setup()
    {
        EnsureFolderExists(CombatSOFolder);
        EnsureFolderExists(AlphaUpgradesFolder);
        EnsureFolderExists(PrefabFolder);

        if (SceneManager.GetActiveScene().path != GameScenePath && File.Exists(GameScenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }
            else
            {
                Debug.LogWarning("[AlphaA4Setup] Đã hủy thiết lập vì Scene hiện tại chưa được lưu.");
                return;
            }
        }

        // 1. Tạo/Cập nhật StatusEffectConfig_Alpha.asset
        StatusEffectConfigSO statusConfig = CreateOrUpdateStatusConfig();

        // 2. Tạo/Cập nhật 2 thẻ Curse & đưa vào UpgradeSystem (idempotent)
        List<string> iconPaths = CollectIconPaths();
        Color curseColor = new Color(0.80f, 0.42f, 1f, 1f);

        UpgradeData hexMark = CreateOrUpdateUpgrade(
            CurseHexMarkPath,
            "curse_hex_mark",
            "Ấn Nguyền Rủa",
            "Đòn đánh gắn dấu Curse nổ sau 0.85s gây sát thương lớn; tăng +10% sát thương.",
            new[] { UpgradeTag.Curse },
            3,
            null,
            new[] { new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.10f) },
            UpgradeType.Damage,
            2f,
            curseColor,
            LoadIconByIndex(iconPaths, 156)
        );

        UpgradeData doomHarvest = CreateOrUpdateUpgrade(
            CurseDoomHarvestPath,
            "curse_doom_harvest",
            "Lưỡi Hái Lời Nguyền",
            "(Cần: Ấn Nguyền Rủa) Tăng +25% sát thương chí mạng và +10% tỷ lệ chí mạng.",
            new[] { UpgradeTag.Curse, UpgradeTag.Crit },
            2,
            new[] { "curse_hex_mark" },
            new[]
            {
                new StatModifierEntry(StatType.CritDamage, StatModType.Flat, 0.25f),
                new StatModifierEntry(StatType.CritChance, StatModType.Flat, 0.10f)
            },
            UpgradeType.Damage,
            3f,
            curseColor,
            LoadIconByIndex(iconPaths, 168)
        );

        // 3. Gắn StatusEffectController lên toàn bộ 5 Enemy Prefabs (idempotent)
        int updatedPrefabs = 0;
        for (int i = 0; i < EnemyPrefabPaths.Length; i++)
        {
            if (AttachStatusEffectControllerToPrefab(EnemyPrefabPaths[i], statusConfig))
            {
                updatedPrefabs++;
            }
        }

        // 4. Tạo/Cập nhật LightningArcVFX.prefab
        GameObject lightningArcPrefab = CreateOrUpdateLightningArcPrefab();

        // 5. Wire GameScene.unity (ObjectPoolManager, UpgradeSystem, LightningChainSystem, ElementalCombatSystem)
        WireGameSceneSystems(statusConfig, lightningArcPrefab, hexMark, doomHarvest);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log(
            $"[AlphaA4Setup] Hoàn tất Chặng A4: Đã tạo StatusEffectConfig_Alpha, 2 thẻ Curse, gắn StatusEffectController lên {updatedPrefabs} Enemy Prefabs, " +
            "tạo LightningArcVFX.prefab (prewarm 24), cấu hình LightningChainSystem & ElementalCombatSystem (phím F6). Nhấn Ctrl+S để lưu GameScene.unity."
        );
    }

    private static StatusEffectConfigSO CreateOrUpdateStatusConfig()
    {
        StatusEffectConfigSO cfg = AssetDatabase.LoadAssetAtPath<StatusEffectConfigSO>(StatusConfigPath);
        if (cfg == null)
        {
            cfg = ScriptableObject.CreateInstance<StatusEffectConfigSO>();
            AssetDatabase.CreateAsset(cfg, StatusConfigPath);
        }

        cfg.burnDuration = 3.0f;
        cfg.burnTickInterval = 0.5f;
        cfg.burnBaseTickDamage = 4f;
        cfg.burnMaxStacks = 5;
        cfg.burnTint = new Color(1f, 0.58f, 0.32f, 1f);

        cfg.freezeDuration = 2.0f;
        cfg.bossFreezeDurationMultiplier = 0.45f;
        cfg.freezeImmunityDuration = 0.5f;
        cfg.eliteBossFreezeImmunityDuration = 2.5f;
        cfg.shatterDamageThresholdRatio = 0.20f;
        cfg.shatterMinThresholdDamage = 15f;
        cfg.shatterMaxHpPercent = 0.20f;
        cfg.bossShatterMaxHpPercent = 0.06f;
        cfg.shatterAoERadius = 2.2f;
        cfg.shatterAoEDamageMultiplier = 0.50f;
        cfg.freezeTint = new Color(0.55f, 0.90f, 1f, 1f);
        cfg.shatterTextColor = new Color(0.45f, 0.92f, 1f, 1f);

        cfg.curseDelay = 0.85f;
        cfg.curseBaseDamage = 35f;
        cfg.curseWeaponDamageRatio = 1.5f;
        cfg.curseTint = new Color(0.80f, 0.48f, 1f, 1f);
        cfg.curseTextColor = new Color(0.85f, 0.42f, 1f, 1f);

        cfg.chainBaseBounces = 2;
        cfg.chainRadius = 5.5f;
        cfg.chainDamageRatio = 0.70f;
        cfg.chainArcDuration = 0.14f;
        cfg.chainArcColor = new Color(0.55f, 0.92f, 1f, 1f);

        EditorUtility.SetDirty(cfg);
        return cfg;
    }

    private static UpgradeData CreateOrUpdateUpgrade(
        string assetPath,
        string upgradeId,
        string upgradeName,
        string description,
        UpgradeTag[] tags,
        int maxRank,
        string[] requiredIds,
        StatModifierEntry[] modifiers,
        UpgradeType legacyType,
        float legacyVal,
        Color accentColor,
        Sprite icon)
    {
        UpgradeData data = AssetDatabase.LoadAssetAtPath<UpgradeData>(assetPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UpgradeData>();
            AssetDatabase.CreateAsset(data, assetPath);
        }

        data.upgradeId = upgradeId;
        data.upgradeName = upgradeName;
        data.description = description;
        data.tags = tags != null ? new List<UpgradeTag>(tags) : new List<UpgradeTag>();
        data.maxRank = Mathf.Max(1, maxRank);
        data.isSynergy = false;
        data.requiredUpgradeIds = requiredIds != null ? new List<string>(requiredIds) : new List<string>();
        data.statModifiers = modifiers != null ? new List<StatModifierEntry>(modifiers) : new List<StatModifierEntry>();
        data.upgradeType = legacyType;
        data.value = legacyVal;
        data.accentColor = accentColor;
        if (icon != null)
        {
            data.icon = icon;
        }

        EditorUtility.SetDirty(data);
        return data;
    }

    private static bool AttachStatusEffectControllerToPrefab(string prefabPath, StatusEffectConfigSO statusConfig)
    {
        if (!File.Exists(prefabPath))
        {
            Debug.LogWarning($"[AlphaA4Setup] Không tìm thấy Prefab tại '{prefabPath}', bỏ qua.");
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null)
        {
            return false;
        }

        try
        {
            StatusEffectController controller = root.GetComponent<StatusEffectController>();
            if (controller == null)
            {
                controller = root.AddComponent<StatusEffectController>();
            }

            SerializedObject ctrlSO = new SerializedObject(controller);
            ctrlSO.FindProperty("config").objectReferenceValue = statusConfig;
            ctrlSO.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static GameObject CreateOrUpdateLightningArcPrefab()
    {
        GameObject root;
        bool exists = File.Exists(LightningArcPrefabPath);
        if (exists)
        {
            root = PrefabUtility.LoadPrefabContents(LightningArcPrefabPath);
        }
        else
        {
            root = new GameObject("LightningArcVFX");
        }

        try
        {
            root.name = "LightningArcVFX";

            LineRenderer lr = root.GetComponent<LineRenderer>();
            if (lr == null) lr = root.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = false;
            lr.positionCount = 6;
            lr.startWidth = 0.10f;
            lr.endWidth = 0.07f;
            lr.sortingOrder = 15;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;

            Shader defaultShader = Shader.Find("Sprites/Default");
            if (defaultShader != null && lr.sharedMaterial == null)
            {
                lr.sharedMaterial = new Material(defaultShader);
            }

            if (root.GetComponent<LightningArcVFX>() == null)
            {
                root.AddComponent<LightningArcVFX>();
            }

            if (root.GetComponent<PooledObject>() == null)
            {
                root.AddComponent<PooledObject>();
            }

            return PrefabUtility.SaveAsPrefabAsset(root, LightningArcPrefabPath);
        }
        finally
        {
            if (exists)
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    private static void WireGameSceneSystems(
        StatusEffectConfigSO statusConfig,
        GameObject lightningArcPrefab,
        UpgradeData hexMark,
        UpgradeData doomHarvest)
    {
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        // 1. Prewarm LightningArcVFX trong ObjectPoolManager
        ObjectPoolManager poolManager = UnityEngine.Object.FindFirstObjectByType<ObjectPoolManager>();
        if (poolManager != null)
        {
            EnsureInitialPoolEntry(poolManager, lightningArcPrefab, 24);
        }

        // 2. Bổ sung 2 thẻ Curse vào UpgradeSystem.availableUpgrades (không trùng lặp)
        UpgradeSystem upgradeSystem = UnityEngine.Object.FindFirstObjectByType<UpgradeSystem>();
        if (upgradeSystem != null)
        {
            EnsureUpgradeInPool(upgradeSystem, hexMark);
            EnsureUpgradeInPool(upgradeSystem, doomHarvest);
        }

        PlayerStatsContainer statsContainer = UnityEngine.Object.FindFirstObjectByType<PlayerStatsContainer>();

        // 3. Tạo/Cập nhật LightningChainSystem
        LightningChainSystem chainSystem = UnityEngine.Object.FindFirstObjectByType<LightningChainSystem>();
        if (chainSystem == null)
        {
            GameObject chainGo = new GameObject("LightningChainSystem");
            Undo.RegisterCreatedObjectUndo(chainGo, "Create LightningChainSystem");
            chainGo.transform.SetParent(systemsRoot.transform, false);
            chainSystem = chainGo.AddComponent<LightningChainSystem>();
        }

        SerializedObject chainSO = new SerializedObject(chainSystem);
        chainSO.FindProperty("config").objectReferenceValue = statusConfig;
        chainSO.FindProperty("poolManager").objectReferenceValue = poolManager;
        chainSO.FindProperty("lightningArcPrefab").objectReferenceValue = lightningArcPrefab;
        chainSO.ApplyModifiedProperties();

        // 4. Tạo/Cập nhật ElementalCombatSystem
        ElementalCombatSystem elementalSystem = UnityEngine.Object.FindFirstObjectByType<ElementalCombatSystem>();
        if (elementalSystem == null)
        {
            GameObject elemGo = new GameObject("ElementalCombatSystem");
            Undo.RegisterCreatedObjectUndo(elemGo, "Create ElementalCombatSystem");
            elemGo.transform.SetParent(systemsRoot.transform, false);
            elementalSystem = elemGo.AddComponent<ElementalCombatSystem>();
        }

        SerializedObject elemSO = new SerializedObject(elementalSystem);
        elemSO.FindProperty("config").objectReferenceValue = statusConfig;
        elemSO.FindProperty("upgradeSystem").objectReferenceValue = upgradeSystem;
        elemSO.FindProperty("statsContainer").objectReferenceValue = statsContainer;
        elemSO.FindProperty("lightningChainSystem").objectReferenceValue = chainSystem;
        elemSO.ApplyModifiedProperties();

        Selection.activeGameObject = elementalSystem.gameObject;
    }

    private static void EnsureUpgradeInPool(UpgradeSystem upgradeSystem, UpgradeData card)
    {
        if (upgradeSystem == null || card == null) return;

        SerializedObject upgSO = new SerializedObject(upgradeSystem);
        SerializedProperty poolProp = upgSO.FindProperty("availableUpgrades");
        string targetId = card.EffectiveId;

        for (int i = 0; i < poolProp.arraySize; i++)
        {
            UpgradeData existing = poolProp.GetArrayElementAtIndex(i).objectReferenceValue as UpgradeData;
            if (existing == null) continue;

            if (existing == card || string.Equals(existing.EffectiveId, targetId, StringComparison.Ordinal))
            {
                return;
            }
        }

        int idx = poolProp.arraySize;
        poolProp.InsertArrayElementAtIndex(idx);
        poolProp.GetArrayElementAtIndex(idx).objectReferenceValue = card;
        upgSO.ApplyModifiedProperties();
    }

    private static void EnsureInitialPoolEntry(ObjectPoolManager poolManager, GameObject prefab, int initialSize)
    {
        if (poolManager == null || prefab == null) return;

        SerializedObject poolSO = new SerializedObject(poolManager);
        SerializedProperty listProp = poolSO.FindProperty("initialPools");

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            if (element.FindPropertyRelative("prefab").objectReferenceValue == prefab)
            {
                element.FindPropertyRelative("initialSize").intValue = Mathf.Max(
                    initialSize,
                    element.FindPropertyRelative("initialSize").intValue
                );
                poolSO.ApplyModifiedProperties();
                return;
            }
        }

        int index = listProp.arraySize;
        listProp.InsertArrayElementAtIndex(index);
        SerializedProperty newEl = listProp.GetArrayElementAtIndex(index);
        newEl.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        newEl.FindPropertyRelative("initialSize").intValue = initialSize;
        poolSO.ApplyModifiedProperties();
    }

    private static List<string> CollectIconPaths()
    {
        List<string> paths = new List<string>();
        if (!AssetDatabase.IsValidFolder(IconsFolder))
        {
            return paths;
        }

        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { IconsFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!string.IsNullOrEmpty(p))
            {
                paths.Add(p);
            }
        }
        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    private static Sprite LoadIconByIndex(List<string> iconPaths, int index)
    {
        if (iconPaths == null || iconPaths.Count == 0)
        {
            return null;
        }

        int safeIdx = ((index % iconPaths.Count) + iconPaths.Count) % iconPaths.Count;
        return AssetDatabase.LoadAssetAtPath<Sprite>(iconPaths[safeIdx]);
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
