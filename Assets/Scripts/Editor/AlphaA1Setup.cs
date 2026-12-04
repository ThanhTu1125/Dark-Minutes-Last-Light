#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AlphaA1Setup
{
    [MenuItem("Dark Minutes/Alpha Setup/Stage A1 - Attach PlayerStatsContainer & EventMonitor")]
    public static void RunStageA1Setup()
    {
        // 1. Gắn PlayerStatsContainer lên Player
        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();
        if (playerStatus == null)
        {
            Debug.LogError("[AlphaA1Setup] Không tìm thấy PlayerStatus trong Scene hiện tại!");
            return;
        }

        PlayerStatsContainer statsContainer = playerStatus.GetComponent<PlayerStatsContainer>();
        if (statsContainer == null)
        {
            statsContainer = Undo.AddComponent<PlayerStatsContainer>(playerStatus.gameObject);
        }

        WeaponController weaponController = playerStatus.GetComponent<WeaponController>();
        SerializedObject statsSO = new SerializedObject(statsContainer);
        statsSO.FindProperty("playerStatus").objectReferenceValue = playerStatus;
        statsSO.FindProperty("weaponController").objectReferenceValue = weaponController;
        statsSO.ApplyModifiedProperties();

        // 2. Tạo hoặc cập nhật GameSystems/CombatEventDebugMonitor
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        CombatEventDebugMonitor monitor = Object.FindFirstObjectByType<CombatEventDebugMonitor>();
        if (monitor == null)
        {
            GameObject monObj = new GameObject("CombatEventDebugMonitor");
            Undo.RegisterCreatedObjectUndo(monObj, "Create CombatEventDebugMonitor");
            monObj.transform.SetParent(systemsRoot.transform, false);
            monitor = monObj.AddComponent<CombatEventDebugMonitor>();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = playerStatus.gameObject;

        Debug.Log("[AlphaA1Setup] Đã gắn PlayerStatsContainer lên Player và tạo GameSystems/CombatEventDebugMonitor. Nhấn Ctrl+S để lưu Scene.", playerStatus.gameObject);
    }
}
#endif
