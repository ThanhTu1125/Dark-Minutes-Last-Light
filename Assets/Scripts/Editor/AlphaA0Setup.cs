#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class AlphaA0Setup
{
    private const string PrefabFolder = "Assets/Prefab";
    private const string DamageTextPrefabPath = "Assets/Prefab/FloatingDamageText.prefab";
    private const string BulletPrefabPath = "Assets/Prefab/PlayerBullet.prefab";
    private const string EssencePrefabPath = "Assets/Prefab/EssenceOrb.prefab";

    [MenuItem("Dark Minutes/Alpha Setup/Stage A0 - Pooling, DamageText, Layers & Darken Scene")]
    public static void RunStageA0Setup()
    {
        // 1. Tạo FloatingDamageText.prefab
        GameObject damageTextPrefab = GetOrCreateDamageTextPrefab();
        GameObject bulletPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);

        // 2. Prewarm PlayerBullet (60) và FloatingDamageText (40) trong ObjectPoolManager
        ObjectPoolManager poolManager = Object.FindFirstObjectByType<ObjectPoolManager>();
        if (poolManager != null)
        {
            EnsureInitialPoolEntry(poolManager, bulletPrefab, 60);
            EnsureInitialPoolEntry(poolManager, damageTextPrefab, 40);
        }
        else
        {
            Debug.LogWarning("[AlphaA0Setup] Không tìm thấy ObjectPoolManager trong Scene!");
        }

        // 3. Tạo hoặc cập nhật GameSystems/DamageTextManager
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        DamageTextManager dmgManager = Object.FindFirstObjectByType<DamageTextManager>();
        if (dmgManager == null)
        {
            GameObject dmgObj = new GameObject("DamageTextManager");
            Undo.RegisterCreatedObjectUndo(dmgObj, "Create DamageTextManager");
            dmgObj.transform.SetParent(systemsRoot.transform, false);
            dmgManager = dmgObj.AddComponent<DamageTextManager>();
        }

        SerializedObject dmgSO = new SerializedObject(dmgManager);
        dmgSO.FindProperty("poolManager").objectReferenceValue = poolManager;
        dmgSO.FindProperty("damageTextPrefab").objectReferenceValue = damageTextPrefab;
        dmgSO.ApplyModifiedProperties();

        // 4. Chuẩn hóa Layer cho Prefab & Collision Matrix an toàn
        AssignPrefabLayerIfDefault(BulletPrefabPath, "PlayerBullet");
        AssignPrefabLayerIfDefault(EssencePrefabPath, "Pickup");
        AssignPrefabLayerIfDefault("Assets/Prefab/Enemy_ShadowBeast.prefab", "Enemy");
        AssignPrefabLayerIfDefault("Assets/Prefab/Enemy_ForestGhoul.prefab", "Enemy");
        AssignPrefabLayerIfDefault("Assets/Prefab/Enemy_DarkWraith.prefab", "Enemy");
        ConfigureSafeCollisionMatrix();

        // 5. Dọn dẹp vật thể test & hạ tông nền GameScene cho rõ đạn/quái/số sát thương
        int hiddenTests = HideTestObjects();
        int tintedTilemaps = DarkenEnvironmentVisuals();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = dmgManager.gameObject;

        Debug.Log(
            $"[AlphaA0Setup] Hoàn tất A0: Prewarm PlayerBullet/FloatingDamageText, cấu hình DamageTextManager & Collision Matrix, ẩn {hiddenTests} test object, hạ tông {tintedTilemaps} tilemap/cây. Nhấn Ctrl+S để lưu Scene.",
            dmgManager.gameObject
        );
    }

    private static GameObject GetOrCreateDamageTextPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(DamageTextPrefabPath);
        if (existing != null)
        {
            return existing;
        }

        if (!Directory.Exists(PrefabFolder))
        {
            Directory.CreateDirectory(PrefabFolder);
        }

        TMP_FontAsset sharedFont = null;
        TextMeshProUGUI existingTmp = Object.FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        if (existingTmp != null)
        {
            sharedFont = existingTmp.font;
        }

        GameObject tempObj = new GameObject("FloatingDamageText");
        TextMeshPro tmp = tempObj.AddComponent<TextMeshPro>();
        if (sharedFont != null)
        {
            tmp.font = sharedFont;
        }

        tmp.text = "10";
        tmp.fontSize = 4.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = Color.white;

        RectTransform rt = tempObj.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.sizeDelta = new Vector2(3f, 1f);
        }

        MeshRenderer mr = tempObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingOrder = 50;
        }

        tempObj.AddComponent<FloatingDamageText>();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempObj, DamageTextPrefabPath);
        Object.DestroyImmediate(tempObj);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return savedPrefab;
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

    private static void AssignPrefabLayerIfDefault(string prefabPath, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0 || !File.Exists(prefabPath)) return;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return;

        try
        {
            if (root.layer == 0)
            {
                root.layer = layer;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ConfigureSafeCollisionMatrix()
    {
        int playerLayer = LayerMask.NameToLayer("Player");
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        int bulletLayer = LayerMask.NameToLayer("PlayerBullet");
        int pickupLayer = LayerMask.NameToLayer("Pickup");
        int obstacleLayer = LayerMask.NameToLayer("Obstacle");

        if (bulletLayer >= 0)
        {
            if (playerLayer >= 0) Physics2D.IgnoreLayerCollision(bulletLayer, playerLayer, true);
            Physics2D.IgnoreLayerCollision(bulletLayer, bulletLayer, true);
            if (pickupLayer >= 0) Physics2D.IgnoreLayerCollision(bulletLayer, pickupLayer, true);
        }

        if (pickupLayer >= 0)
        {
            Physics2D.IgnoreLayerCollision(pickupLayer, pickupLayer, true);
            if (enemyLayer >= 0) Physics2D.IgnoreLayerCollision(pickupLayer, enemyLayer, true);
            if (obstacleLayer >= 0) Physics2D.IgnoreLayerCollision(pickupLayer, obstacleLayer, true);
        }

        Object[] physicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset");
        if (physicsAssets != null && physicsAssets.Length > 0)
        {
            EditorUtility.SetDirty(physicsAssets[0]);
        }
    }

    private static int HideTestObjects()
    {
        string[] testNames = { "Test_HealthPickup", "Test_ExpPickup", "Test_TrainingDummy" };
        int count = 0;

        for (int i = 0; i < testNames.Length; i++)
        {
            GameObject go = GameObject.Find(testNames[i]);
            if (go != null && go.activeSelf)
            {
                Undo.RecordObject(go, $"Hide {testNames[i]}");
                go.SetActive(false);
                count++;
            }
        }

        return count;
    }

    private static int DarkenEnvironmentVisuals()
    {
        int modifiedCount = 0;
        Color groundDarkTint = new Color(0.32f, 0.36f, 0.46f, 1f);
        Color propDarkTint = new Color(0.50f, 0.54f, 0.64f, 1f);

        // 1. Hạ độ chói toàn bộ Tilemap mặt đất / cảnh quan trong Scene
        Tilemap[] tilemaps = Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
        for (int i = 0; i < tilemaps.Length; i++)
        {
            if (tilemaps[i] == null) continue;
            Undo.RecordObject(tilemaps[i], "Darken Tilemap");
            tilemaps[i].color = groundDarkTint;
            modifiedCount++;
        }

        // 2. Hạ tông màu các cây/prop nằm trong Grid hoặc MapChunk (tránh đụng Player/Enemy/Pickup)
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            string rootName = roots[i].name;
            if (!rootName.StartsWith("Grid") && rootName != "MapChunk")
            {
                continue;
            }

            SpriteRenderer[] renderers = roots[i].GetComponentsInChildren<SpriteRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                SpriteRenderer sr = renderers[r];
                if (sr == null) continue;
                Undo.RecordObject(sr, "Darken Environment Sprite");
                sr.color = propDarkTint;
                modifiedCount++;
            }
        }

        // 3. Đặt màu nền Camera tối trầm đồng bộ
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            Undo.RecordObject(mainCam, "Darken Camera Background");
            mainCam.backgroundColor = new Color(0.06f, 0.07f, 0.11f, 1f);
        }

        return modifiedCount;
    }
}
#endif
