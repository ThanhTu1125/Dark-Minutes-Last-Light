#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TV2Stage3Setup
{
    private const string UpgradesFolder = "Assets/ScriptableObjects/Upgrades";

    [MenuItem("Dark Minutes/TV2 Setup/Stage 3 - Create Upgrade Assets & Setup UpgradeSystem")]
    public static void SetupStage3InScene()
    {
        EnsureFolderExists(UpgradesFolder);

        // 1. Tạo 3 ScriptableObject MVP theo tài liệu TV2
        UpgradeData dmgAsset = CreateOrLoadUpgradeAsset(
            $"{UpgradesFolder}/Upgrade_Damage.asset",
            "Power Shot",
            "Tăng sát thương vũ khí thêm +2.",
            UpgradeType.Damage,
            2f,
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/items_outdated/item_outdated14.png"),
            new Color(1f, 0.35f, 0.2f, 1f)
        );

        UpgradeData speedAsset = CreateOrLoadUpgradeAsset(
            $"{UpgradesFolder}/Upgrade_MoveSpeed.asset",
            "Quick Step",
            "Tăng tốc độ di chuyển thêm +0.5.",
            UpgradeType.MoveSpeed,
            0.5f,
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/items_outdated/item_outdated3.png"),
            new Color(0.35f, 1f, 0.55f, 1f)
        );

        Sprite hpIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Heart_Full.png")
            ?? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/items_outdated/item_outdated15.png");

        UpgradeData hpAsset = CreateOrLoadUpgradeAsset(
            $"{UpgradesFolder}/Upgrade_MaxHealth.asset",
            "Iron Skin",
            "Tăng máu tối đa thêm +20 và hồi lượng máu tương ứng.",
            UpgradeType.MaxHealth,
            20f,
            hpIcon,
            new Color(1f, 0.28f, 0.45f, 1f)
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 2. Tạo hoặc tìm GameSystems/UpgradeSystem trong Scene
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        UpgradeSystem upgradeSystem = Object.FindFirstObjectByType<UpgradeSystem>();
        if (upgradeSystem == null)
        {
            GameObject upObj = new GameObject("UpgradeSystem");
            Undo.RegisterCreatedObjectUndo(upObj, "Create UpgradeSystem");
            upObj.transform.SetParent(systemsRoot.transform, false);
            upgradeSystem = upObj.AddComponent<UpgradeSystem>();
        }

        XPSystem xpSystem = Object.FindFirstObjectByType<XPSystem>();
        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();
        WeaponController weaponController = Object.FindFirstObjectByType<WeaponController>();

        SerializedObject upSO = new SerializedObject(upgradeSystem);
        upSO.FindProperty("xpSystem").objectReferenceValue = xpSystem;
        upSO.FindProperty("playerStatus").objectReferenceValue = playerStatus;
        upSO.FindProperty("weaponController").objectReferenceValue = weaponController;

        SerializedProperty listProp = upSO.FindProperty("availableUpgrades");
        listProp.ClearArray();
        UpgradeData[] mvpUpgrades = { dmgAsset, speedAsset, hpAsset };
        for (int i = 0; i < mvpUpgrades.Length; i++)
        {
            listProp.InsertArrayElementAtIndex(i);
            listProp.GetArrayElementAtIndex(i).objectReferenceValue = mvpUpgrades[i];
        }
        upSO.ApplyModifiedProperties();

        // 3. Gắn UpgradeSystem vào UpgradeUIController của TV3 nếu đang có trong Scene
        UpgradeUIController uiCtrl = Object.FindFirstObjectByType<UpgradeUIController>();
        if (uiCtrl != null)
        {
            SerializedObject uiSO = new SerializedObject(uiCtrl);
            SerializedProperty uiRefProp = uiSO.FindProperty("upgradeSystem");
            if (uiRefProp != null)
            {
                uiRefProp.objectReferenceValue = upgradeSystem;
                uiSO.ApplyModifiedProperties();
            }
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = upgradeSystem.gameObject;

        Debug.Log("[TV2Stage3Setup] Đã tạo 3 ScriptableObject trong Assets/ScriptableObjects/Upgrades/, dựng GameSystems/UpgradeSystem và liên kết UpgradeUIController. Nhấn Ctrl+S để lưu Scene.", upgradeSystem.gameObject);
    }

    private static UpgradeData CreateOrLoadUpgradeAsset(
        string assetPath,
        string displayName,
        string desc,
        UpgradeType type,
        float value,
        Sprite icon,
        Color accentColor)
    {
        UpgradeData existing = AssetDatabase.LoadAssetAtPath<UpgradeData>(assetPath);
        if (existing != null)
        {
            return existing;
        }

        UpgradeData asset = ScriptableObject.CreateInstance<UpgradeData>();
        asset.upgradeName = displayName;
        asset.description = desc;
        asset.upgradeType = type;
        asset.value = value;
        asset.icon = icon;
        asset.accentColor = accentColor;

        AssetDatabase.CreateAsset(asset, assetPath);
        return asset;
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (Directory.Exists(folderPath))
        {
            return;
        }

        Directory.CreateDirectory(folderPath);
        AssetDatabase.Refresh();
    }
}
#endif
