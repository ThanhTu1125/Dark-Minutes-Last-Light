#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TV2Stage1Setup
{
    [MenuItem("Dark Minutes/TV2 Setup/Stage 1 - Create GameManager in Active Scene")]
    public static void SetupGameManagerInScene()
    {
        GameManager existing = Object.FindFirstObjectByType<GameManager>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            Debug.Log("[TV2Stage1Setup] GameManager đã tồn tại trong Scene hiện tại.", existing.gameObject);
            return;
        }

        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        GameObject gmObject = new GameObject("GameManager");
        Undo.RegisterCreatedObjectUndo(gmObject, "Create GameManager");
        gmObject.transform.SetParent(systemsRoot.transform, false);
        gmObject.AddComponent<GameManager>();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = gmObject;
        Debug.Log("[TV2Stage1Setup] Đã tạo GameSystems/GameManager thành công. Nhấn Ctrl+S để lưu Scene.", gmObject);
    }
}
#endif
