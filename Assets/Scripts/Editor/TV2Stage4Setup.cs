#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TV2Stage4Setup
{
    private const string ShadowBeastPath = "Assets/Prefab/Enemy_ShadowBeast.prefab";
    private const string ForestGhoulPath = "Assets/Prefab/Enemy_ForestGhoul.prefab";
    private const string DarkWraithPath = "Assets/Prefab/Enemy_DarkWraith.prefab";

    [MenuItem("Dark Minutes/TV2 Setup/Stage 4 - Link EnemySpawner & Prewarm Enemy Pools")]
    public static void SetupStage4InScene()
    {
        ObjectPoolManager poolManager = Object.FindFirstObjectByType<ObjectPoolManager>();
        if (poolManager == null)
        {
            Debug.LogError("[TV2Stage4Setup] Không tìm thấy ObjectPoolManager! Hãy chạy Stage 2 Setup trước.");
            return;
        }

        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();
        if (spawner == null)
        {
            GameObject systemsRoot = GameObject.Find("GameSystems");
            GameObject spawnerObj = new GameObject("EnemySpawner");
            Undo.RegisterCreatedObjectUndo(spawnerObj, "Create EnemySpawner");
            if (systemsRoot != null)
            {
                spawnerObj.transform.SetParent(systemsRoot.transform, false);
            }
            spawner = spawnerObj.AddComponent<EnemySpawner>();
        }

        GameObject shadowBeast = AssetDatabase.LoadAssetAtPath<GameObject>(ShadowBeastPath);
        GameObject forestGhoul = AssetDatabase.LoadAssetAtPath<GameObject>(ForestGhoulPath);
        GameObject darkWraith = AssetDatabase.LoadAssetAtPath<GameObject>(DarkWraithPath);

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Transform playerTransform = playerObj != null ? playerObj.transform : null;

        SerializedObject spawnerSO = new SerializedObject(spawner);

        if (playerTransform != null)
        {
            spawnerSO.FindProperty("player").objectReferenceValue = playerTransform;
        }

        spawnerSO.FindProperty("poolManager").objectReferenceValue = poolManager;

        if (spawnerSO.FindProperty("shadowBeastPrefab").objectReferenceValue == null && shadowBeast != null)
        {
            spawnerSO.FindProperty("shadowBeastPrefab").objectReferenceValue = shadowBeast;
        }

        if (spawnerSO.FindProperty("forestGhoulPrefab").objectReferenceValue == null && forestGhoul != null)
        {
            spawnerSO.FindProperty("forestGhoulPrefab").objectReferenceValue = forestGhoul;
        }

        if (spawnerSO.FindProperty("darkWraithPrefab").objectReferenceValue == null && darkWraith != null)
        {
            spawnerSO.FindProperty("darkWraithPrefab").objectReferenceValue = darkWraith;
        }

        spawnerSO.FindProperty("enableLogs").boolValue = true;
        spawnerSO.ApplyModifiedProperties();

        // Prewarm 3 loại Enemy vào ObjectPoolManager
        EnsurePoolEntry(poolManager, shadowBeast, 25);
        EnsurePoolEntry(poolManager, forestGhoul, 15);
        EnsurePoolEntry(poolManager, darkWraith, 10);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = spawner.gameObject;

        Debug.Log("[TV2Stage4Setup] Đã liên kết EnemySpawner với Player/ObjectPoolManager và prewarm 3 Enemy Prefab. Nhấn Ctrl+S để lưu Scene.", spawner.gameObject);
    }

    private static void EnsurePoolEntry(ObjectPoolManager poolManager, GameObject prefab, int initialSize)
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
}
#endif
