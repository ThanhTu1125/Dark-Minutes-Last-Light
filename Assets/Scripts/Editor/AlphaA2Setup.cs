#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AlphaA2Setup
{
    private const string UpgradesRoot = "Assets/ScriptableObjects/Upgrades";
    private const string AlphaFolder = "Assets/ScriptableObjects/Upgrades/Alpha";
    private const string SynergiesFolder = "Assets/ScriptableObjects/Upgrades/Synergies";
    private const string IconsFolder = "Assets/Free - Raven Fantasy Icons/Free - Raven Fantasy Icons/Separated Files/64x64";

    [MenuItem("Dark Minutes/Alpha Setup/Stage A2 - Generate Alpha Upgrades & Synergies")]
    public static void RunStageA2Setup()
    {
        EnsureFolderExists(UpgradesRoot);
        EnsureFolderExists(AlphaFolder);
        EnsureFolderExists(SynergiesFolder);

        List<string> iconPaths = CollectIconPaths();
        int iconCursor = 0;

        // 1. Cập nhật 3 thẻ MVP hiện có lên chuẩn Alpha v2 (giữ icon hiện có nếu đã gán)
        UpgradeData mvpDamage = UpdateOrCreateUpgrade(
            $"{UpgradesRoot}/Upgrade_Damage.asset",
            "core_power_shot",
            "Power Shot",
            "Tăng +2 sát thương cơ bản cho mỗi viên đạn.",
            new[] { UpgradeTag.Projectile },
            5,
            false,
            null,
            new[] { new StatModifierEntry(StatType.Damage, StatModType.Flat, 2f) },
            UpgradeType.Damage,
            2f,
            new Color(1f, 0.35f, 0.2f, 1f),
            LoadIconByIndex(iconPaths, iconCursor++),
            preserveExistingIcon: true
        );

        UpgradeData mvpSpeed = UpdateOrCreateUpgrade(
            $"{UpgradesRoot}/Upgrade_MoveSpeed.asset",
            "core_quick_step",
            "Quick Step",
            "Tăng +0.8 tốc độ di chuyển và +10% tốc độ nạp đạn.",
            new[] { UpgradeTag.Mobility, UpgradeTag.Reload },
            4,
            false,
            null,
            new[]
            {
                new StatModifierEntry(StatType.MoveSpeed, StatModType.Flat, 0.8f),
                new StatModifierEntry(StatType.ReloadSpeed, StatModType.PercentAdd, 0.10f)
            },
            UpgradeType.MoveSpeed,
            0.8f,
            new Color(0.35f, 1f, 0.55f, 1f),
            LoadIconByIndex(iconPaths, iconCursor++),
            preserveExistingIcon: true
        );

        UpgradeData mvpHealth = UpdateOrCreateUpgrade(
            $"{UpgradesRoot}/Upgrade_MaxHealth.asset",
            "core_iron_skin",
            "Iron Skin",
            "Tăng +1 Tim tối đa và hồi ngay 1 Tim.",
            new[] { UpgradeTag.Survival },
            3,
            false,
            null,
            new[] { new StatModifierEntry(StatType.MaxHP, StatModType.Flat, 1f) },
            UpgradeType.MaxHealth,
            1f,
            new Color(1f, 0.28f, 0.45f, 1f),
            LoadIconByIndex(iconPaths, iconCursor++),
            preserveExistingIcon: true
        );

        // 2. Tạo 9 thẻ nhánh Nguyên tố (Hỏa / Lôi / Băng)
        Color fireColor = new Color(1f, 0.38f, 0.15f, 1f);
        Color lightningColor = new Color(0.35f, 0.85f, 1f, 1f);
        Color frostColor = new Color(0.45f, 0.72f, 1f, 1f);

        // Nhánh Hỏa
        UpgradeData fireEmber = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Fire_EmberRounds.asset",
            "fire_ember_rounds",
            "Đạn Tro Tàn",
            "Tăng +15% sát thương vũ khí. Mở khóa nhánh Hỏa.",
            new[] { UpgradeTag.Fire },
            3,
            false,
            null,
            new[] { new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.15f) },
            UpgradeType.Damage,
            2f,
            fireColor,
            LoadIconByIndex(iconPaths, 12)
        );

        UpgradeData fireWildfire = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Fire_WildfireSurge.asset",
            "fire_wildfire_surge",
            "Bùng Cháy",
            "Tăng +12% tốc độ bắn và +10% tốc độ bay của đạn.",
            new[] { UpgradeTag.Fire },
            3,
            false,
            null,
            new[]
            {
                new StatModifierEntry(StatType.FireRate, StatModType.PercentAdd, 0.12f),
                new StatModifierEntry(StatType.ProjectileSpeed, StatModType.PercentAdd, 0.10f)
            },
            UpgradeType.AttackSpeed,
            0.12f,
            fireColor,
            LoadIconByIndex(iconPaths, 24)
        );

        UpgradeData firePyro = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Fire_Pyromancer.asset",
            "fire_pyromancer",
            "Hỏa Thuật Sư",
            "(Cần: Đạn Tro Tàn) Tăng +25% sát thương và +1 xuyên mục tiêu.",
            new[] { UpgradeTag.Fire, UpgradeTag.Projectile },
            2,
            false,
            new[] { "fire_ember_rounds" },
            new[]
            {
                new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.25f),
                new StatModifierEntry(StatType.Pierce, StatModType.Flat, 1f)
            },
            UpgradeType.Damage,
            4f,
            fireColor,
            LoadIconByIndex(iconPaths, 36)
        );

        // Nhánh Lôi
        UpgradeData lightningCoil = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Lightning_SparkCoil.asset",
            "lightning_spark_coil",
            "Cuộn Tia Chớp",
            "Tăng +15% tốc độ bắn. Mở khóa nhánh Lôi.",
            new[] { UpgradeTag.Lightning },
            3,
            false,
            null,
            new[] { new StatModifierEntry(StatType.FireRate, StatModType.PercentAdd, 0.15f) },
            UpgradeType.AttackSpeed,
            0.15f,
            lightningColor,
            LoadIconByIndex(iconPaths, 48)
        );

        UpgradeData lightningOvercharge = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Lightning_Overcharge.asset",
            "lightning_overcharge",
            "Quá Tải Điện",
            "Tăng +10% tỷ lệ chí mạng và +15% tốc độ đạn.",
            new[] { UpgradeTag.Lightning, UpgradeTag.Crit },
            3,
            false,
            null,
            new[]
            {
                new StatModifierEntry(StatType.CritChance, StatModType.Flat, 0.10f),
                new StatModifierEntry(StatType.ProjectileSpeed, StatModType.PercentAdd, 0.15f)
            },
            UpgradeType.ProjectileSpeed,
            2f,
            lightningColor,
            LoadIconByIndex(iconPaths, 60)
        );

        UpgradeData lightningStorm = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Lightning_StormConduit.asset",
            "lightning_storm_conduit",
            "Dẫn Truyền Sấm",
            "(Cần: Cuộn Tia Chớp) Bắn thêm +1 viên đạn và tăng +10% tốc độ bắn.",
            new[] { UpgradeTag.Lightning, UpgradeTag.Projectile },
            2,
            false,
            new[] { "lightning_spark_coil" },
            new[]
            {
                new StatModifierEntry(StatType.ProjectileCount, StatModType.Flat, 1f),
                new StatModifierEntry(StatType.FireRate, StatModType.PercentAdd, 0.10f)
            },
            UpgradeType.AttackSpeed,
            0.10f,
            lightningColor,
            LoadIconByIndex(iconPaths, 72)
        );

        // Nhánh Băng
        UpgradeData frostEdge = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Frost_ChillingEdge.asset",
            "frost_chilling_edge",
            "Mũi Băng Giá",
            "Tăng +1 xuyên mục tiêu và +10% sát thương. Mở khóa nhánh Băng.",
            new[] { UpgradeTag.Frost, UpgradeTag.Projectile },
            3,
            false,
            null,
            new[]
            {
                new StatModifierEntry(StatType.Pierce, StatModType.Flat, 1f),
                new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.10f)
            },
            UpgradeType.Pierce,
            1f,
            frostColor,
            LoadIconByIndex(iconPaths, 84)
        );

        UpgradeData frostPace = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Frost_GlacialPace.asset",
            "frost_glacial_pace",
            "Nhịp Băng Hàn",
            "Tăng +15% tốc độ nạp đạn và +0.8 tầm hút Essence.",
            new[] { UpgradeTag.Frost, UpgradeTag.Reload },
            3,
            false,
            null,
            new[]
            {
                new StatModifierEntry(StatType.ReloadSpeed, StatModType.PercentAdd, 0.15f),
                new StatModifierEntry(StatType.PickupRadius, StatModType.Flat, 0.8f)
            },
            UpgradeType.MoveSpeed,
            0.5f,
            frostColor,
            LoadIconByIndex(iconPaths, 96)
        );

        UpgradeData frostShatter = UpdateOrCreateUpgrade(
            $"{AlphaFolder}/Upgrade_Frost_ShatterCore.asset",
            "frost_shatter_core",
            "Lõi Vỡ Băng",
            "(Cần: Mũi Băng Giá) Tăng +35% sát thương chí mạng và +10% tỷ lệ chí mạng.",
            new[] { UpgradeTag.Frost, UpgradeTag.Crit },
            2,
            false,
            new[] { "frost_chilling_edge" },
            new[]
            {
                new StatModifierEntry(StatType.CritDamage, StatModType.Flat, 0.35f),
                new StatModifierEntry(StatType.CritChance, StatModType.Flat, 0.10f)
            },
            UpgradeType.Damage,
            3f,
            frostColor,
            LoadIconByIndex(iconPaths, 108)
        );

        // 3. Tạo 3 thẻ Cộng hưởng & 3 SynergyRuleSO
        Color synergyColor = new Color(1f, 0.84f, 0.18f, 1f);

        UpgradeData synPlasmaCard = UpdateOrCreateUpgrade(
            $"{SynergiesFolder}/Upgrade_Synergy_PlasmaOverload.asset",
            "syn_plasma_overload",
            "Quá Tải Plasma",
            "Cộng hưởng Hỏa + Lôi: +35% sát thương, +25% tốc độ bắn, +1 đạn.",
            new[] { UpgradeTag.Synergy, UpgradeTag.Fire, UpgradeTag.Lightning },
            1,
            true,
            null,
            new[]
            {
                new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.35f),
                new StatModifierEntry(StatType.FireRate, StatModType.PercentAdd, 0.25f),
                new StatModifierEntry(StatType.ProjectileCount, StatModType.Flat, 1f)
            },
            UpgradeType.Damage,
            5f,
            synergyColor,
            LoadIconByIndex(iconPaths, 120)
        );

        SynergyRuleSO rulePlasma = UpdateOrCreateSynergyRule(
            $"{SynergiesFolder}/SynergyRule_PlasmaOverload.asset",
            "rule_plasma_overload",
            "Quá Tải Plasma",
            new[] { new UpgradeTagRequirement(UpgradeTag.Fire, 1), new UpgradeTagRequirement(UpgradeTag.Lightning, 1) },
            synPlasmaCard
        );

        UpgradeData synThermalCard = UpdateOrCreateUpgrade(
            $"{SynergiesFolder}/Upgrade_Synergy_ThermalShock.asset",
            "syn_thermal_shock",
            "Sốc Nhiệt",
            "Cộng hưởng Hỏa + Băng: +25% sát thương, +50% sát thương chí mạng, +2 xuyên.",
            new[] { UpgradeTag.Synergy, UpgradeTag.Fire, UpgradeTag.Frost },
            1,
            true,
            null,
            new[]
            {
                new StatModifierEntry(StatType.Damage, StatModType.PercentAdd, 0.25f),
                new StatModifierEntry(StatType.CritDamage, StatModType.Flat, 0.50f),
                new StatModifierEntry(StatType.Pierce, StatModType.Flat, 2f)
            },
            UpgradeType.Damage,
            5f,
            synergyColor,
            LoadIconByIndex(iconPaths, 132)
        );

        SynergyRuleSO ruleThermal = UpdateOrCreateSynergyRule(
            $"{SynergiesFolder}/SynergyRule_ThermalShock.asset",
            "rule_thermal_shock",
            "Sốc Nhiệt",
            new[] { new UpgradeTagRequirement(UpgradeTag.Fire, 1), new UpgradeTagRequirement(UpgradeTag.Frost, 1) },
            synThermalCard
        );

        UpgradeData synThunderCard = UpdateOrCreateUpgrade(
            $"{SynergiesFolder}/Upgrade_Synergy_ThunderBlizzard.asset",
            "syn_thunder_blizzard",
            "Bão Tuyết Lôi",
            "Cộng hưởng Lôi + Băng: +25% tốc bắn, +20% chí mạng, +20% nạp đạn, +2 tầm hút.",
            new[] { UpgradeTag.Synergy, UpgradeTag.Lightning, UpgradeTag.Frost },
            1,
            true,
            null,
            new[]
            {
                new StatModifierEntry(StatType.FireRate, StatModType.PercentAdd, 0.25f),
                new StatModifierEntry(StatType.CritChance, StatModType.Flat, 0.20f),
                new StatModifierEntry(StatType.ReloadSpeed, StatModType.PercentAdd, 0.20f),
                new StatModifierEntry(StatType.PickupRadius, StatModType.Flat, 2.0f)
            },
            UpgradeType.AttackSpeed,
            0.25f,
            synergyColor,
            LoadIconByIndex(iconPaths, 144)
        );

        SynergyRuleSO ruleThunder = UpdateOrCreateSynergyRule(
            $"{SynergiesFolder}/SynergyRule_ThunderBlizzard.asset",
            "rule_thunder_blizzard",
            "Bão Tuyết Lôi",
            new[] { new UpgradeTagRequirement(UpgradeTag.Lightning, 1), new UpgradeTagRequirement(UpgradeTag.Frost, 1) },
            synThunderCard
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 4. Liên kết toàn bộ 12 thẻ thường & 3 SynergyRuleSO vào UpgradeSystem trong Scene
        UpgradeSystem upgradeSystem = UnityEngine.Object.FindFirstObjectByType<UpgradeSystem>();
        if (upgradeSystem == null)
        {
            Debug.LogWarning("[AlphaA2Setup] Đã tạo xong 15 thẻ Alpha & 3 SynergyRuleSO, nhưng chưa tìm thấy UpgradeSystem trong Scene để tự động gán.");
            return;
        }

        UpgradeData[] regularPool =
        {
            mvpDamage, mvpSpeed, mvpHealth,
            fireEmber, fireWildfire, firePyro,
            lightningCoil, lightningOvercharge, lightningStorm,
            frostEdge, frostPace, frostShatter
        };

        SynergyRuleSO[] rules = { rulePlasma, ruleThermal, ruleThunder };

        SerializedObject upSO = new SerializedObject(upgradeSystem);

        SerializedProperty poolProp = upSO.FindProperty("availableUpgrades");
        poolProp.ClearArray();
        for (int i = 0; i < regularPool.Length; i++)
        {
            poolProp.InsertArrayElementAtIndex(i);
            poolProp.GetArrayElementAtIndex(i).objectReferenceValue = regularPool[i];
        }

        SerializedProperty rulesProp = upSO.FindProperty("synergyRules");
        rulesProp.ClearArray();
        for (int i = 0; i < rules.Length; i++)
        {
            rulesProp.InsertArrayElementAtIndex(i);
            rulesProp.GetArrayElementAtIndex(i).objectReferenceValue = rules[i];
        }

        upSO.FindProperty("prioritizeEligibleSynergy").boolValue = true;
        upSO.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = upgradeSystem.gameObject;

        Debug.Log(
            $"[AlphaA2Setup] Hoàn tất Chặng A2: Đã cấu hình {regularPool.Length} thẻ thường + {rules.Length} thẻ/quy tắc Synergy và liên kết vào UpgradeSystem. Nhấn Ctrl+S để lưu Scene.",
            upgradeSystem.gameObject
        );
    }

    private static UpgradeData UpdateOrCreateUpgrade(
        string assetPath,
        string id,
        string displayName,
        string desc,
        UpgradeTag[] tagArray,
        int maxRank,
        bool isSynergy,
        string[] prereqs,
        StatModifierEntry[] modEntries,
        UpgradeType fallbackType,
        float fallbackValue,
        Color accentColor,
        Sprite fallbackIcon,
        bool preserveExistingIcon = false)
    {
        UpgradeData asset = AssetDatabase.LoadAssetAtPath<UpgradeData>(assetPath);
        bool isNew = asset == null;
        if (isNew)
        {
            asset = ScriptableObject.CreateInstance<UpgradeData>();
        }

        asset.upgradeId = id;
        asset.upgradeName = displayName;
        asset.description = desc;
        asset.maxRank = maxRank;
        asset.isSynergy = isSynergy;
        asset.accentColor = accentColor;
        asset.upgradeType = fallbackType;
        asset.value = fallbackValue;

        if (!preserveExistingIcon || asset.icon == null)
        {
            if (fallbackIcon != null)
            {
                asset.icon = fallbackIcon;
            }
        }

        asset.tags = tagArray != null ? new List<UpgradeTag>(tagArray) : new List<UpgradeTag>();
        asset.requiredUpgradeIds = prereqs != null ? new List<string>(prereqs) : new List<string>();
        asset.statModifiers = modEntries != null ? new List<StatModifierEntry>(modEntries) : new List<StatModifierEntry>();

        if (isNew)
        {
            AssetDatabase.CreateAsset(asset, assetPath);
        }
        else
        {
            EditorUtility.SetDirty(asset);
        }

        return asset;
    }

    private static SynergyRuleSO UpdateOrCreateSynergyRule(
        string assetPath,
        string synergyId,
        string displayName,
        UpgradeTagRequirement[] tagReqs,
        UpgradeData unlockedCard)
    {
        SynergyRuleSO rule = AssetDatabase.LoadAssetAtPath<SynergyRuleSO>(assetPath);
        bool isNew = rule == null;
        if (isNew)
        {
            rule = ScriptableObject.CreateInstance<SynergyRuleSO>();
        }

        rule.synergyId = synergyId;
        rule.displayName = displayName;
        rule.requiredUpgradeIds = new List<string>();
        rule.requiredTagRanks = tagReqs != null ? new List<UpgradeTagRequirement>(tagReqs) : new List<UpgradeTagRequirement>();
        rule.unlockedSynergyUpgrade = unlockedCard;

        if (isNew)
        {
            AssetDatabase.CreateAsset(rule, assetPath);
        }
        else
        {
            EditorUtility.SetDirty(rule);
        }

        return rule;
    }

    private static List<string> CollectIconPaths()
    {
        List<string> paths = new List<string>();
        if (!Directory.Exists(IconsFolder))
        {
            Debug.LogWarning($"[AlphaA2Setup] Không tìm thấy thư mục icon: {IconsFolder}");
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

    private static void EnsureFolderExists(string folderPath)
    {
        if (Directory.Exists(folderPath)) return;
        Directory.CreateDirectory(folderPath);
        AssetDatabase.Refresh();
    }
}
#endif
