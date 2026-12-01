#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TV2Stage5Setup
{
    [MenuItem("Dark Minutes/TV2 Setup/Stage 5 - Setup GameTimer & Link HUD/Victory")]
    public static void SetupStage5InScene()
    {
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        // 1. Tạo hoặc tìm GameSystems/GameTimer
        GameTimer gameTimer = Object.FindFirstObjectByType<GameTimer>();
        if (gameTimer == null)
        {
            GameObject timerObj = new GameObject("GameTimer");
            Undo.RegisterCreatedObjectUndo(timerObj, "Create GameTimer");
            timerObj.transform.SetParent(systemsRoot.transform, false);
            gameTimer = timerObj.AddComponent<GameTimer>();
        }

        // 2. Liên kết GameTimer vào HUDController
        HUDController hud = Object.FindFirstObjectByType<HUDController>();
        if (hud != null)
        {
            SerializedObject hudSO = new SerializedObject(hud);
            SerializedProperty timerProp = hudSO.FindProperty("gameTimer");
            if (timerProp != null)
            {
                timerProp.objectReferenceValue = gameTimer;
                hudSO.ApplyModifiedProperties();
            }
        }

        // 3. Liên kết GameTimer vào GameOverUIController
        GameOverUIController gameOverUI = Object.FindFirstObjectByType<GameOverUIController>();
        if (gameOverUI != null)
        {
            SerializedObject goSO = new SerializedObject(gameOverUI);
            SerializedProperty timerProp = goSO.FindProperty("gameTimer");
            if (timerProp != null)
            {
                timerProp.objectReferenceValue = gameTimer;
                goSO.ApplyModifiedProperties();
            }
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = gameTimer.gameObject;

        Debug.Log("[TV2Stage5Setup] Đã dựng GameSystems/GameTimer (SurvivalDuration = 300s MVP) và liên kết với HUDController + GameOverUIController. Nhấn Ctrl+S để lưu Scene.", gameTimer.gameObject);
    }
}
#endif
