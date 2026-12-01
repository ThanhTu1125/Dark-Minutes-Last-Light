#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TV2Stage6Setup
{
    [MenuItem("Dark Minutes/TV2 Setup/Stage 6 - Wire GameManager References (GameOver & Restart)")]
    public static void SetupStage6InScene()
    {
        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        if (gm == null)
        {
            Debug.LogError("[TV2Stage6Setup] Không tìm thấy GameManager! Hãy chạy Stage 1 Setup trước.");
            return;
        }

        PlayerStatus playerStatus = Object.FindFirstObjectByType<PlayerStatus>();
        XPSystem xpSystem = Object.FindFirstObjectByType<XPSystem>();
        UpgradeSystem upgradeSystem = Object.FindFirstObjectByType<UpgradeSystem>();
        EnemySpawner enemySpawner = Object.FindFirstObjectByType<EnemySpawner>();
        GameTimer gameTimer = Object.FindFirstObjectByType<GameTimer>();
        ObjectPoolManager poolManager = Object.FindFirstObjectByType<ObjectPoolManager>();
        HUDController hudController = Object.FindFirstObjectByType<HUDController>();

        SerializedObject gmSO = new SerializedObject(gm);
        gmSO.FindProperty("playerStatus").objectReferenceValue = playerStatus;
        gmSO.FindProperty("xpSystem").objectReferenceValue = xpSystem;
        gmSO.FindProperty("upgradeSystem").objectReferenceValue = upgradeSystem;
        gmSO.FindProperty("enemySpawner").objectReferenceValue = enemySpawner;
        gmSO.FindProperty("gameTimer").objectReferenceValue = gameTimer;
        gmSO.FindProperty("objectPoolManager").objectReferenceValue = poolManager;
        gmSO.FindProperty("hudController").objectReferenceValue = hudController;
        gmSO.FindProperty("reloadSceneOnRestart").boolValue = true;
        gmSO.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = gm.gameObject;

        Debug.Log(
            $"[TV2Stage6Setup] Đã liên kết GameManager: PlayerStatus={playerStatus != null}, XP={xpSystem != null}, Upgrade={upgradeSystem != null}, Spawner={enemySpawner != null}, Timer={gameTimer != null}, Pool={poolManager != null}, HUD={hudController != null}. Nhấn Ctrl+S để lưu Scene.",
            gm.gameObject
        );
    }
}
#endif
