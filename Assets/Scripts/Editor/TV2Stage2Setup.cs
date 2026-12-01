#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TV2Stage2Setup
{
    private const string PrefabFolder = "Assets/Prefab";
    private const string EssencePrefabPath = "Assets/Prefab/EssenceOrb.prefab";

    [MenuItem("Dark Minutes/TV2 Setup/Stage 2 - Setup ObjectPool, EssenceOrb & XP Systems")]
    public static void SetupStage2InScene()
    {
        GameObject essencePrefab = GetOrCreateEssenceOrbPrefab();

        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        // 1. ObjectPoolManager
        ObjectPoolManager poolManager = Object.FindFirstObjectByType<ObjectPoolManager>();
        if (poolManager == null)
        {
            GameObject poolObj = new GameObject("ObjectPoolManager");
            Undo.RegisterCreatedObjectUndo(poolObj, "Create ObjectPoolManager");
            poolObj.transform.SetParent(systemsRoot.transform, false);
            poolManager = poolObj.AddComponent<ObjectPoolManager>();
        }

        EnsureInitialPoolEntry(poolManager, essencePrefab, 50);

        // 2. XPSystem
        XPSystem xpSystem = Object.FindFirstObjectByType<XPSystem>();
        if (xpSystem == null)
        {
            GameObject xpObj = new GameObject("XPSystem");
            Undo.RegisterCreatedObjectUndo(xpObj, "Create XPSystem");
            xpObj.transform.SetParent(systemsRoot.transform, false);
            xpSystem = xpObj.AddComponent<XPSystem>();
        }

        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();
        if (playerStatus != null)
        {
            SerializedObject xpSO = new SerializedObject(xpSystem);
            xpSO.FindProperty("playerStatus").objectReferenceValue = playerStatus;
            xpSO.ApplyModifiedProperties();
        }

        // 3. XPRewardHandler
        XPRewardHandler rewardHandler = Object.FindFirstObjectByType<XPRewardHandler>();
        if (rewardHandler == null)
        {
            GameObject rewardObj = new GameObject("XPRewardHandler");
            Undo.RegisterCreatedObjectUndo(rewardObj, "Create XPRewardHandler");
            rewardObj.transform.SetParent(systemsRoot.transform, false);
            rewardHandler = rewardObj.AddComponent<XPRewardHandler>();
        }

        SerializedObject handlerSO = new SerializedObject(rewardHandler);
        handlerSO.FindProperty("xpSystem").objectReferenceValue = xpSystem;
        handlerSO.FindProperty("poolManager").objectReferenceValue = poolManager;
        handlerSO.FindProperty("essenceOrbPrefab").objectReferenceValue = essencePrefab;
        handlerSO.FindProperty("dropEssenceOrb").boolValue = true;
        handlerSO.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = rewardHandler.gameObject;

        Debug.Log("[TV2Stage2Setup] Đã tạo EssenceOrb.prefab và cấu hình ObjectPoolManager, XPSystem, XPRewardHandler trong GameSystems. Nhấn Ctrl+S để lưu Scene.", rewardHandler.gameObject);
    }

    private static GameObject GetOrCreateEssenceOrbPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(EssencePrefabPath);
        if (existing != null)
        {
            return existing;
        }

        if (!Directory.Exists(PrefabFolder))
        {
            Directory.CreateDirectory(PrefabFolder);
        }

        GameObject tempObj = new GameObject("EssenceOrb");
        SpriteRenderer sr = tempObj.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 5;

        // Tận dụng sprite của Test_ExpPickup trong Scene nếu là asset có sẵn
        Sprite chosenSprite = null;
        GameObject testPickup = GameObject.Find("Test_ExpPickup");
        if (testPickup != null)
        {
            SpriteRenderer testSr = testPickup.GetComponent<SpriteRenderer>();
            if (testSr != null && testSr.sprite != null && AssetDatabase.Contains(testSr.sprite))
            {
                chosenSprite = testSr.sprite;
                sr.color = testSr.color;
                tempObj.transform.localScale = testPickup.transform.localScale;
            }
        }

        if (chosenSprite == null)
        {
            chosenSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            sr.color = new Color(0.25f, 1f, 0.8f, 1f);
            tempObj.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
        }

        sr.sprite = chosenSprite;

        CircleCollider2D col = tempObj.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        tempObj.AddComponent<EssenceOrb>();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempObj, EssencePrefabPath);
        Object.DestroyImmediate(tempObj);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return savedPrefab;
    }

    private static void EnsureInitialPoolEntry(ObjectPoolManager poolManager, GameObject prefab, int initialSize)
    {
        if (poolManager == null || prefab == null)
        {
            return;
        }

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

        int newIndex = listProp.arraySize;
        listProp.InsertArrayElementAtIndex(newIndex);
        SerializedProperty newElement = listProp.GetArrayElementAtIndex(newIndex);
        newElement.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        newElement.FindPropertyRelative("initialSize").intValue = initialSize;
        poolSO.ApplyModifiedProperties();
    }
}
#endif
