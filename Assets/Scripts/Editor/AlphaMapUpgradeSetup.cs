#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class AlphaMapUpgradeSetup
{
    private const string GroundPrefabPath = "Assets/Prefab/Ground.prefab";
    private const string GroundTilePath = "Assets/Art/Sprites/texture_16px 1_0.asset";
    private const string PineSheetPath = "Assets/Seasonal Tilesets/Seasonal Tilesets/1 - Grassland/Grassland_entities (16 x 16).png";
    private const string PineSpriteName = "Grassland_entities (16 x 16)_1";

    private static readonly Vector2 TrunkColliderSize = new Vector2(0.12f, 0.13f);
    private static readonly Vector2 TrunkColliderOffset = new Vector2(0f, -0.155f);
    private const float BalancedPlayerSpeed = 3.8f;

    [MenuItem("Dark Minutes/Alpha Setup/Map Upgrade - Infinite 3x3 & Small Pine Trees")]
    public static void RunMapUpgradeSetup()
    {
        Sprite pineSprite = LoadSubSprite(PineSheetPath, PineSpriteName);
        if (pineSprite == null)
        {
            Debug.LogError($"[AlphaMapUpgradeSetup] Không tìm thấy Sprite '{PineSpriteName}' trong '{PineSheetPath}'!");
            return;
        }

        // 1. Chuẩn hóa Assets/Prefab/Ground.prefab (24x24 đối xứng + ChunkDecorator 1 loại cây thông nhỏ)
        ConfigureGroundPrefab(pineSprite);

        // 2. Dọn sạch GameScene.unity & Kích hoạt Infinite Map
        int cleanedCount = CleanOldMapAndTreesInScene();

        GameObject groundPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GroundPrefabPath);
        MapController mapCtrl = UnityEngine.Object.FindFirstObjectByType<MapController>();
        if (mapCtrl != null)
        {
            SerializedObject mapSO = new SerializedObject(mapCtrl);
            mapSO.FindProperty("isInfiniteMap").boolValue = true;
            mapSO.FindProperty("chunkSize").floatValue = 24f;
            mapSO.FindProperty("chunkPrefab").objectReferenceValue = groundPrefab;
            mapSO.ApplyModifiedProperties();
        }
        else
        {
            Debug.LogWarning("[AlphaMapUpgradeSetup] Không tìm thấy MapController trong Scene!");
        }

        PlayerController playerCtrl = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (playerCtrl != null)
        {
            SerializedObject pSO = new SerializedObject(playerCtrl);
            pSO.FindProperty("clampToArena").boolValue = false;
            pSO.ApplyModifiedProperties();
        }

        ApplyBalancedPlayerSpeedInScene();

        EnemySpawner spawner = UnityEngine.Object.FindFirstObjectByType<EnemySpawner>();
        if (spawner != null)
        {
            SerializedObject spSO = new SerializedObject(spawner);
            spSO.FindProperty("useArenaBounds").boolValue = false;
            spSO.FindProperty("spawnDistanceMin").floatValue = 11f;
            spSO.FindProperty("spawnDistanceMax").floatValue = 14.5f;
            spSO.ApplyModifiedProperties();
        }

        CameraFollow camFollow = UnityEngine.Object.FindFirstObjectByType<CameraFollow>();
        if (camFollow != null)
        {
            SerializedObject camSO = new SerializedObject(camFollow);
            camSO.FindProperty("clampToBounds").boolValue = false;
            camSO.ApplyModifiedProperties();
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        if (mapCtrl != null)
        {
            Selection.activeGameObject = mapCtrl.gameObject;
        }

        Debug.Log(
            $"[AlphaMapUpgradeSetup] Hoàn tất nâng cấp Map Vô Tận 3x3: Chunk 24x24 đối xứng, Sprite='{pineSprite.name}', BoxCollider2D(size={TrunkColliderSize}, offset={TrunkColliderOffset}), PlayerSpeed={BalancedPlayerSpeed} (ShadowBeast=3.2, DarkWraith=2.8, ForestGhoul=2.2), đã dọn {cleanedCount} object cũ. Nhấn Ctrl+S để lưu Scene."
        );
    }

    [MenuItem("Dark Minutes/Alpha Setup/Map Polish - Fix Pine BoxCollider & Player Speed")]
    public static void RunMapPolishSetup()
    {
        Sprite pineSprite = LoadSubSprite(PineSheetPath, PineSpriteName);
        if (pineSprite == null)
        {
            Debug.LogError($"[AlphaMapUpgradeSetup] Không tìm thấy Sprite '{PineSpriteName}' trong '{PineSheetPath}'!");
            return;
        }

        ConfigureGroundPrefab(pineSprite);
        bool updatedPlayer = ApplyBalancedPlayerSpeedInScene();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log(
            $"[AlphaMapUpgradeSetup] Map Polish hoàn tất: Ground.prefab BoxCollider2D(size={TrunkColliderSize}, offset={TrunkColliderOffset}), PlayerStatus.speed={(updatedPlayer ? BalancedPlayerSpeed.ToString("0.0") : "NOT FOUND")} (ShadowBeast=3.2, Elite=3.5, DarkWraith=2.8, ForestGhoul=2.2). Nhấn Ctrl+S để lưu Scene."
        );
    }

    private static bool ApplyBalancedPlayerSpeedInScene()
    {
        PlayerStatus playerStatus = UnityEngine.Object.FindFirstObjectByType<PlayerStatus>();
        if (playerStatus == null)
        {
            Debug.LogWarning("[AlphaMapUpgradeSetup] Không tìm thấy PlayerStatus trong Scene!");
            return false;
        }

        SerializedObject statusSO = new SerializedObject(playerStatus);
        statusSO.FindProperty("speed").floatValue = BalancedPlayerSpeed;
        statusSO.ApplyModifiedProperties();
        return true;
    }

    private static void ConfigureGroundPrefab(Sprite pineSprite)
    {
        TileBase groundTile = AssetDatabase.LoadAssetAtPath<TileBase>(GroundTilePath);
        if (groundTile == null)
        {
            Debug.LogWarning($"[AlphaMapUpgradeSetup] Không tìm thấy Tile '{GroundTilePath}'.");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(GroundPrefabPath);
        if (root == null)
        {
            Debug.LogError($"[AlphaMapUpgradeSetup] Không thể mở '{GroundPrefabPath}'.");
            return;
        }

        try
        {
            Tilemap tilemap = root.GetComponentInChildren<Tilemap>(true);
            if (tilemap != null)
            {
                tilemap.ClearAllTiles();
                if (groundTile != null)
                {
                    for (int x = -12; x < 12; x++)
                    {
                        for (int y = -12; y < 12; y++)
                        {
                            tilemap.SetTile(new Vector3Int(x, y, 0), groundTile);
                        }
                    }
                }
                tilemap.CompressBounds();
                tilemap.color = new Color(0.32f, 0.36f, 0.46f, 1f);

                TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
                if (renderer != null)
                {
                    renderer.sortingOrder = -10;
                }
            }

            ChunkDecorator decorator = root.GetComponent<ChunkDecorator>();
            if (decorator == null)
            {
                decorator = root.AddComponent<ChunkDecorator>();
            }

            SerializedObject decSO = new SerializedObject(decorator);
            decSO.FindProperty("useSinglePineTreeMode").boolValue = true;
            decSO.FindProperty("pineTreeSprite").objectReferenceValue = pineSprite;
            decSO.FindProperty("chunkSize").floatValue = 24f;
            decSO.FindProperty("gridColumns").intValue = 4;
            decSO.FindProperty("gridRows").intValue = 3;
            decSO.FindProperty("cellJitterRatio").floatValue = 0.28f;
            decSO.FindProperty("treeScaleMin").floatValue = 2.2f;
            decSO.FindProperty("treeScaleMax").floatValue = 2.6f;
            decSO.FindProperty("treeTint").colorValue = new Color(0.75f, 0.82f, 0.88f, 1f);
            decSO.FindProperty("treeSortingOrder").intValue = 1;
            decSO.FindProperty("spawnClearRadius").floatValue = 2.6f;
            decSO.FindProperty("addTrunkCollider").boolValue = true;
            decSO.FindProperty("trunkColliderSize").vector2Value = TrunkColliderSize;
            decSO.FindProperty("trunkColliderOffset").vector2Value = TrunkColliderOffset;

            decSO.FindProperty("treePrefabs").ClearArray();
            decSO.FindProperty("rockSprites").ClearArray();
            decSO.FindProperty("bushSprites").ClearArray();
            decSO.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(root, GroundPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static int CleanOldMapAndTreesInScene()
    {
        List<GameObject> toDestroy = new List<GameObject>();
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();

        for (int i = 0; i < roots.Length; i++)
        {
            GameObject go = roots[i];
            if (go == null) continue;

            if (go.name == "Grid" || go.name == "MapChunk" || go.name.StartsWith("tree_medium_s_", StringComparison.OrdinalIgnoreCase))
            {
                toDestroy.Add(go);
            }
        }

        MapController mapCtrl = UnityEngine.Object.FindFirstObjectByType<MapController>();
        if (mapCtrl != null)
        {
            Transform arenaDecor = mapCtrl.transform.Find("Arena_Decorations");
            if (arenaDecor != null) toDestroy.Add(arenaDecor.gameObject);

            Transform mapBounds = mapCtrl.transform.Find("MapBoundaries");
            if (mapBounds != null) toDestroy.Add(mapBounds.gameObject);
        }

        int count = 0;
        for (int i = 0; i < toDestroy.Count; i++)
        {
            if (toDestroy[i] != null)
            {
                Undo.DestroyObjectImmediate(toDestroy[i]);
                count++;
            }
        }

        return count;
    }

    private static Sprite LoadSubSprite(string sheetPath, string subSpriteName)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(sheetPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite sprite && sprite.name == subSpriteName)
            {
                return sprite;
            }
        }
        return null;
    }
}
#endif
