#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AlphaA3Setup
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string PrefabFolder = "Assets/Prefab";
    private const string EnemiesSOFolder = "Assets/ScriptableObjects/Enemies";
    private const string WavesSOFolder = "Assets/ScriptableObjects/Waves";

    private const string BlueGolemSheetDir = "Assets/Golems_Free_Version/Golems_Free_Version/Golem_1/Blue/White_Swoosh_VFX";
    private const string OrangeGolemSheetDir = "Assets/Golems_Free_Version/Golems_Free_Version/Golem_1/Orange/White_Swoosh_VFX";

    private const string ShadowBeastPrefabPath = "Assets/Prefab/Enemy_ShadowBeast.prefab";
    private const string ForestGhoulPrefabPath = "Assets/Prefab/Enemy_ForestGhoul.prefab";
    private const string DarkWraithPrefabPath = "Assets/Prefab/Enemy_DarkWraith.prefab";
    private const string EliteGolemPrefabPath = "Assets/Prefab/Enemy_EliteGolem.prefab";
    private const string BossGolemPrefabPath = "Assets/Prefab/Boss_OrangeGolem.prefab";

    private const string EliteGolemDataPath = "Assets/ScriptableObjects/Enemies/Elite_BlueGolem.asset";
    private const string BossGolemDataPath = "Assets/ScriptableObjects/Enemies/Boss_OrangeGolem.asset";
    private const string WaveDataPath = "Assets/ScriptableObjects/Waves/WaveData_Alpha.asset";

    private const int GolemCellWidth = 90;
    private const int GolemCellHeight = 64;
    private static readonly Vector2 GolemPivot = new Vector2(0.5f, 0.12f);
    private static readonly Vector2 GolemColliderOffset = new Vector2(0f, 0.10f);
    private const float GolemColliderRadius = 0.14f;

    [MenuItem("Dark Minutes/Alpha Setup/Stage A3 - WaveData, Golem Boss & Arena Lock")]
    public static void RunStageA3Setup()
    {
        EnsureFolderExists(PrefabFolder);
        EnsureFolderExists(EnemiesSOFolder);
        EnsureFolderExists(WavesSOFolder);

        // 0. Đảm bảo đang mở GameScene để tránh ghi nhầm sang Scene khác
        if (SceneManager.GetActiveScene().path != GameScenePath && File.Exists(GameScenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }
            else
            {
                Debug.LogWarning("[AlphaA3Setup] Đã hủy thiết lập vì Scene hiện tại chưa được lưu.");
                return;
            }
        }

        // 1. Cắt lại chuẩn lưới 90x64 (PPU = 100) cho toàn bộ 10 sheet Golem_1
        GolemSheetSet blueSheets = SliceAndLoadGolemSet(BlueGolemSheetDir);
        GolemSheetSet orangeSheets = SliceAndLoadGolemSet(OrangeGolemSheetDir);

        // 2. Tạo/Cập nhật EnemyDataSO cho Blue Elite & Orange Final Boss
        EnemyDataSO eliteData = CreateOrUpdateEnemyData(
            EliteGolemDataPath,
            EnemyType.EliteGolem,
            "Stone Golem (Elite)",
            isElite: true,
            isBoss: false,
            maxHp: 320f,
            speed: 2.5f,
            touchDamage: 1,
            damageCooldown: 0.6f,
            expReward: 120,
            healthDropChance: 0.35f,
            knockbackResistance: 0.75f,
            deathDelay: 1.1f,
            ignoreObstacles: false,
            defaultSprite: FirstSpriteOrNull(blueSheets.idle),
            scale: new Vector3(4.2f, 4.2f, 1f)
        );

        EnemyDataSO bossData = CreateOrUpdateEnemyData(
            BossGolemDataPath,
            EnemyType.BossGolem,
            "Solar Golem",
            isElite: true,
            isBoss: true,
            maxHp: 1600f,
            speed: 2.4f,
            touchDamage: 1,
            damageCooldown: 0.6f,
            expReward: 500,
            healthDropChance: 0f,
            knockbackResistance: 1.0f,
            deathDelay: 1.25f,
            ignoreObstacles: true,
            defaultSprite: FirstSpriteOrNull(orangeSheets.idle),
            scale: new Vector3(5.5f, 5.5f, 1f)
        );

        // 3. Tạo/Cập nhật Prefab Elite_BlueGolem & Boss_OrangeGolem
        Material sharedSpriteMat = ResolveEnemySpriteMaterial();
        GameObject elitePrefab = CreateOrUpdateGolemPrefab(
            EliteGolemPrefabPath,
            "Enemy_EliteGolem",
            eliteData,
            blueSheets,
            sharedSpriteMat,
            isFinalBoss: false,
            sortingOrder: 9
        );

        GameObject bossPrefab = CreateOrUpdateGolemPrefab(
            BossGolemPrefabPath,
            "Boss_OrangeGolem",
            bossData,
            orangeSheets,
            sharedSpriteMat,
            isFinalBoss: true,
            sortingOrder: 11
        );

        // 4. Tạo/Cập nhật WaveData_Alpha.asset
        WaveDataSO waveData = CreateOrUpdateWaveData(elitePrefab, bossPrefab);

        // 5. Cấu hình GameScene.unity (Pool, Spawner, Timer, BossArena, BossPhaseManager, BossHP UI, GameManager)
        WireGameSceneSystems(elitePrefab, bossPrefab, waveData);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log(
            "[AlphaA3Setup] Hoàn tất Chặng A3: Đã cắt lại 10 sheet Golem (90x64, PPU=100), tạo Elite_BlueGolem & Boss_OrangeGolem, " +
            "tạo WaveData_Alpha, cấu hình Off-screen Ring Spawn, BossArenaController (LineRenderer), BossPhaseManager (phím F7), " +
            "BossHealthBar_Panel và AlphaA3SmokeTester (phím F10). Nhấn Ctrl+S để lưu GameScene.unity."
        );
    }

    [MenuItem("Dark Minutes/Alpha Setup/Stage A3 - Attach Auto Smoke Tester")]
    public static void AttachAutoSmokeTesterMenu()
    {
        if (SceneManager.GetActiveScene().path != GameScenePath && File.Exists(GameScenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            }
            else
            {
                Debug.LogWarning("[AlphaA3Setup] Đã hủy gắn AlphaA3SmokeTester vì Scene hiện tại chưa được lưu.");
                return;
            }
        }

        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        AlphaA3SmokeTester tester = EnsureSmokeTesterAttached(systemsRoot);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = tester.gameObject;
        Debug.Log("[AlphaA3Setup] Đã gắn GameSystems/AlphaA3SmokeTester (autoRunOnPlay = false). Nhấn Ctrl+S để lưu GameScene.unity.");
    }

    private struct GolemSheetSet
    {
        public Sprite[] idle;
        public Sprite[] walk;
        public Sprite[] attack;
        public Sprite[] hurt;
        public Sprite[] die;
    }

    private static GolemSheetSet SliceAndLoadGolemSet(string dir)
    {
        return new GolemSheetSet
        {
            idle = SliceAndLoadSheet($"{dir}/Golem_1_idle.png"),
            walk = SliceAndLoadSheet($"{dir}/Golem_1_walk.png"),
            attack = SliceAndLoadSheet($"{dir}/Golem_1_attack.png"),
            hurt = SliceAndLoadSheet($"{dir}/Golem_1_hurt.png"),
            die = SliceAndLoadSheet($"{dir}/Golem_1_die.png")
        };
    }

    private static Sprite[] SliceAndLoadSheet(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[AlphaA3Setup] Không tìm thấy TextureImporter tại '{assetPath}'");
            return Array.Empty<Sprite>();
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsToUnits = 100f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();

        importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            return Array.Empty<Sprite>();
        }

        importer.GetSourceTextureWidthAndHeight(out int texWidth, out int texHeight);
        int frameCount = Mathf.Max(1, texWidth / GolemCellWidth);
        int cellHeight = Mathf.Min(GolemCellHeight, Mathf.Max(1, texHeight));
        string baseName = Path.GetFileNameWithoutExtension(assetPath);

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider != null)
        {
            dataProvider.InitSpriteEditorDataProvider();

            SpriteRect[] rects = new SpriteRect[frameCount];
            SpriteNameFileIdPair[] namePairs = new SpriteNameFileIdPair[frameCount];

            for (int i = 0; i < frameCount; i++)
            {
                GUID spriteGuid = GUID.Generate();
                string frameName = $"{baseName}_{i}";

                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i * GolemCellWidth, 0, GolemCellWidth, cellHeight),
                    alignment = SpriteAlignment.Custom,
                    pivot = GolemPivot,
                    border = Vector4.zero,
                    spriteID = spriteGuid
                };

                namePairs[i] = new SpriteNameFileIdPair(frameName, spriteGuid);
            }

            dataProvider.SetSpriteRects(rects);
            ISpriteNameFileIdDataProvider nameProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameProvider != null)
            {
                nameProvider.SetNameFileIdPairs(namePairs);
            }

            dataProvider.Apply();
            importer.SaveAndReimport();
        }
        else
        {
            Debug.LogWarning($"[AlphaA3Setup] Không khởi tạo được ISpriteEditorDataProvider cho '{assetPath}'.");
        }

        UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        List<Sprite> sprites = new List<Sprite>(frameCount);
        for (int i = 0; i < allAssets.Length; i++)
        {
            if (allAssets[i] is Sprite sp)
            {
                sprites.Add(sp);
            }
        }

        sprites.Sort((a, b) => CompareSpriteSuffix(a.name, b.name));
        return sprites.ToArray();
    }

    private static int CompareSpriteSuffix(string a, string b)
    {
        int idxA = ExtractTrailingInt(a);
        int idxB = ExtractTrailingInt(b);
        return idxA != idxB ? idxA.CompareTo(idxB) : string.CompareOrdinal(a, b);
    }

    private static int ExtractTrailingInt(string name)
    {
        if (string.IsNullOrEmpty(name)) return 0;
        int underscore = name.LastIndexOf('_');
        if (underscore >= 0 && underscore < name.Length - 1)
        {
            if (int.TryParse(name.Substring(underscore + 1), out int parsed))
            {
                return parsed;
            }
        }
        return 0;
    }

    private static Sprite FirstSpriteOrNull(Sprite[] list)
    {
        return (list != null && list.Length > 0) ? list[0] : null;
    }

    private static EnemyDataSO CreateOrUpdateEnemyData(
        string assetPath,
        EnemyType enemyType,
        string displayName,
        bool isElite,
        bool isBoss,
        float maxHp,
        float speed,
        int touchDamage,
        float damageCooldown,
        int expReward,
        float healthDropChance,
        float knockbackResistance,
        float deathDelay,
        bool ignoreObstacles,
        Sprite defaultSprite,
        Vector3 scale)
    {
        EnemyDataSO data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(assetPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<EnemyDataSO>();
            AssetDatabase.CreateAsset(data, assetPath);
        }

        data.enemyType = enemyType;
        data.enemyName = displayName;
        data.isElite = isElite;
        data.isBoss = isBoss;
        data.maxHealth = maxHp;
        data.moveSpeed = speed;
        data.touchDamage = touchDamage;
        data.damageCooldown = damageCooldown;
        data.expReward = expReward;
        data.healthDropChance = healthDropChance;
        data.knockbackResistance = knockbackResistance;
        data.deathDelay = deathDelay;
        data.ignoreObstacles = ignoreObstacles;
        data.defaultSprite = defaultSprite;
        data.tintColor = Color.white;
        data.scale = scale;

        EditorUtility.SetDirty(data);
        return data;
    }

    private static Material ResolveEnemySpriteMaterial()
    {
        GameObject refPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShadowBeastPrefabPath);
        if (refPrefab != null)
        {
            SpriteRenderer sr = refPrefab.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sharedMaterial != null)
            {
                return sr.sharedMaterial;
            }
        }
        return null;
    }

    private static GameObject CreateOrUpdateGolemPrefab(
        string prefabPath,
        string goName,
        EnemyDataSO data,
        GolemSheetSet sheets,
        Material spriteMat,
        bool isFinalBoss,
        int sortingOrder)
    {
        GameObject root;
        bool exists = File.Exists(prefabPath);
        if (exists)
        {
            root = PrefabUtility.LoadPrefabContents(prefabPath);
        }
        else
        {
            root = new GameObject(goName);
        }

        try
        {
            root.name = goName;
            root.tag = "Enemy";
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            root.layer = enemyLayer != -1 ? enemyLayer : 9;
            root.transform.localScale = data.scale;

            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = FirstSpriteOrNull(sheets.idle);
            sr.color = Color.white;
            sr.sortingOrder = sortingOrder;
            if (spriteMat != null)
            {
                sr.sharedMaterial = spriteMat;
            }

            // Gỡ Collider2D cũ nếu khác loại CircleCollider2D
            Collider2D[] allCols = root.GetComponents<Collider2D>();
            for (int i = 0; i < allCols.Length; i++)
            {
                if (!(allCols[i] is CircleCollider2D))
                {
                    UnityEngine.Object.DestroyImmediate(allCols[i]);
                }
            }

            CircleCollider2D col = root.GetComponent<CircleCollider2D>();
            if (col == null) col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = GolemColliderRadius;
            col.offset = GolemColliderOffset;

            Rigidbody2D rb = root.GetComponent<Rigidbody2D>();
            if (rb == null) rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            EnemyController ec = root.GetComponent<EnemyController>();
            if (ec == null) ec = root.AddComponent<EnemyController>();

            SerializedObject ecSO = new SerializedObject(ec);
            ecSO.FindProperty("enemyData").objectReferenceValue = data;
            ecSO.FindProperty("maxHealth").floatValue = data.maxHealth;
            ecSO.FindProperty("moveSpeed").floatValue = data.moveSpeed;
            ecSO.FindProperty("touchDamage").intValue = data.touchDamage;
            ecSO.FindProperty("damageCooldown").floatValue = data.damageCooldown;
            ecSO.FindProperty("expReward").intValue = data.expReward;
            ecSO.FindProperty("healthDropChance").floatValue = data.healthDropChance;
            ecSO.FindProperty("isElite").boolValue = data.isElite;
            ecSO.FindProperty("isBoss").boolValue = data.isBoss;
            ecSO.FindProperty("knockbackResistance").floatValue = data.knockbackResistance;
            ecSO.FindProperty("deathDelay").floatValue = data.deathDelay;
            ecSO.FindProperty("ignoreObstacles").boolValue = data.ignoreObstacles;
            ecSO.FindProperty("enemyName").stringValue = data.enemyName;
            ecSO.FindProperty("clampToArena").boolValue = false;
            ecSO.ApplyModifiedProperties();

            GolemSpriteAnimator anim = root.GetComponent<GolemSpriteAnimator>();
            if (anim == null) anim = root.AddComponent<GolemSpriteAnimator>();
            SerializedObject animSO = new SerializedObject(anim);
            AssignSpriteArray(animSO.FindProperty("idleFrames"), sheets.idle);
            AssignSpriteArray(animSO.FindProperty("walkFrames"), sheets.walk);
            AssignSpriteArray(animSO.FindProperty("attackFrames"), sheets.attack);
            AssignSpriteArray(animSO.FindProperty("hurtFrames"), sheets.hurt);
            AssignSpriteArray(animSO.FindProperty("dieFrames"), sheets.die);
            animSO.ApplyModifiedProperties();

            Transform ringTf = root.transform.Find("SlamTelegraphRing");
            GameObject ringGo;
            if (ringTf == null)
            {
                ringGo = new GameObject("SlamTelegraphRing");
                ringGo.transform.SetParent(root.transform, false);
            }
            else
            {
                ringGo = ringTf.gameObject;
            }

            LineRenderer ringLr = ringGo.GetComponent<LineRenderer>();
            if (ringLr == null) ringLr = ringGo.AddComponent<LineRenderer>();
            ringLr.enabled = false;
            ringLr.loop = true;
            ringLr.useWorldSpace = true;
            ringLr.sortingOrder = 4;
            Shader defaultShader = Shader.Find("Sprites/Default");
            if (defaultShader != null && ringLr.sharedMaterial == null)
            {
                ringLr.sharedMaterial = new Material(defaultShader);
            }

            GolemBossBehavior behavior = root.GetComponent<GolemBossBehavior>();
            if (behavior == null) behavior = root.AddComponent<GolemBossBehavior>();
            SerializedObject behSO = new SerializedObject(behavior);
            behSO.FindProperty("isFinalBoss").boolValue = isFinalBoss;
            behSO.FindProperty("slamTriggerRange").floatValue = isFinalBoss ? 2.9f : 2.3f;
            behSO.FindProperty("slamRadius").floatValue = isFinalBoss ? 3.2f : 2.4f;
            behSO.FindProperty("slamTelegraphDuration").floatValue = isFinalBoss ? 0.72f : 0.78f;
            behSO.FindProperty("slamRecoveryDuration").floatValue = isFinalBoss ? 0.40f : 0.45f;
            behSO.FindProperty("slamCooldown").floatValue = isFinalBoss ? 3.8f : 4.5f;
            behSO.FindProperty("slamDamage").intValue = 1;
            behSO.FindProperty("telegraphRing").objectReferenceValue = ringLr;
            behSO.ApplyModifiedProperties();

            YSortOrder ySort = root.GetComponent<YSortOrder>();
            if (ySort == null) ySort = root.AddComponent<YSortOrder>();
            ySort.IsStatic = false;
            ySort.YOffset = 0f;

            if (root.GetComponent<PooledObject>() == null)
            {
                root.AddComponent<PooledObject>();
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return saved;
        }
        finally
        {
            if (exists)
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    private static void AssignSpriteArray(SerializedProperty arrayProp, Sprite[] sprites)
    {
        if (arrayProp == null) return;
        int count = sprites != null ? sprites.Length : 0;
        arrayProp.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }

    private static WaveDataSO CreateOrUpdateWaveData(GameObject elitePrefab, GameObject bossPrefab)
    {
        GameObject shadowBeast = AssetDatabase.LoadAssetAtPath<GameObject>(ShadowBeastPrefabPath);
        GameObject forestGhoul = AssetDatabase.LoadAssetAtPath<GameObject>(ForestGhoulPrefabPath);
        GameObject darkWraith = AssetDatabase.LoadAssetAtPath<GameObject>(DarkWraithPrefabPath);

        WaveDataSO waveData = AssetDatabase.LoadAssetAtPath<WaveDataSO>(WaveDataPath);
        if (waveData == null)
        {
            waveData = ScriptableObject.CreateInstance<WaveDataSO>();
            AssetDatabase.CreateAsset(waveData, WaveDataPath);
        }

        waveData.stages = new List<WaveDataSO.WaveStage>
        {
            new WaveDataSO.WaveStage
            {
                stageName = "Stage 1 (00:00 - 01:00) - Khởi Đầu",
                startTimeSeconds = 0f,
                spawnInterval = 2.4f,
                batchSize = 1,
                maxAliveOverride = 35,
                enemyPool = new List<WaveDataSO.WeightedEnemyEntry>
                {
                    new WaveDataSO.WeightedEnemyEntry { prefab = shadowBeast, weight = 1f, hpMultiplier = 1f, speedMultiplier = 1f }
                }
            },
            new WaveDataSO.WaveStage
            {
                stageName = "Stage 2 (01:00 - 02:00) - Rừng Sâu",
                startTimeSeconds = 60f,
                spawnInterval = 1.7f,
                batchSize = 2,
                maxAliveOverride = 50,
                enemyPool = new List<WaveDataSO.WeightedEnemyEntry>
                {
                    new WaveDataSO.WeightedEnemyEntry { prefab = shadowBeast, weight = 0.7f, hpMultiplier = 1.1f, speedMultiplier = 1f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = forestGhoul, weight = 0.3f, hpMultiplier = 1f, speedMultiplier = 1f }
                }
            },
            new WaveDataSO.WaveStage
            {
                stageName = "Stage 3 (02:00 - 03:00) - Áp Lực",
                startTimeSeconds = 120f,
                spawnInterval = 1.25f,
                batchSize = 2,
                maxAliveOverride = 65,
                enemyPool = new List<WaveDataSO.WeightedEnemyEntry>
                {
                    new WaveDataSO.WeightedEnemyEntry { prefab = shadowBeast, weight = 0.55f, hpMultiplier = 1.25f, speedMultiplier = 1.05f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = forestGhoul, weight = 0.35f, hpMultiplier = 1.15f, speedMultiplier = 1.05f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = darkWraith, weight = 0.1f, hpMultiplier = 1f, speedMultiplier = 1f }
                }
            },
            new WaveDataSO.WaveStage
            {
                stageName = "Stage 4 (03:00 - 04:30) - Bóng Tối Tràn Về",
                startTimeSeconds = 180f,
                spawnInterval = 0.95f,
                batchSize = 2,
                maxAliveOverride = 80,
                enemyPool = new List<WaveDataSO.WeightedEnemyEntry>
                {
                    new WaveDataSO.WeightedEnemyEntry { prefab = shadowBeast, weight = 0.4f, hpMultiplier = 1.4f, speedMultiplier = 1.08f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = forestGhoul, weight = 0.35f, hpMultiplier = 1.3f, speedMultiplier = 1.08f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = darkWraith, weight = 0.25f, hpMultiplier = 1.15f, speedMultiplier = 1.05f }
                }
            },
            new WaveDataSO.WaveStage
            {
                stageName = "Stage 5 (04:30 - 05:00) - Final Wave",
                startTimeSeconds = 270f,
                spawnInterval = 0.65f,
                batchSize = 3,
                maxAliveOverride = 95,
                enemyPool = new List<WaveDataSO.WeightedEnemyEntry>
                {
                    new WaveDataSO.WeightedEnemyEntry { prefab = shadowBeast, weight = 0.3f, hpMultiplier = 1.6f, speedMultiplier = 1.12f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = forestGhoul, weight = 0.35f, hpMultiplier = 1.5f, speedMultiplier = 1.12f },
                    new WaveDataSO.WeightedEnemyEntry { prefab = darkWraith, weight = 0.35f, hpMultiplier = 1.3f, speedMultiplier = 1.1f }
                }
            }
        };

        waveData.eliteEvents = new List<WaveDataSO.EliteSpawnEvent>
        {
            new WaveDataSO.EliteSpawnEvent
            {
                eventName = "Elite 1 - Stone Golem (01:30)",
                triggerTimeSeconds = 90f,
                elitePrefab = elitePrefab,
                count = 1,
                hpMultiplier = 1f,
                speedMultiplier = 1f,
                warningMessage = "⚠ ELITE STONE GOLEM ĐANG TIẾN ĐẾN! ⚠"
            },
            new WaveDataSO.EliteSpawnEvent
            {
                eventName = "Elite 2 - Twin Stone Golems (03:30)",
                triggerTimeSeconds = 210f,
                elitePrefab = elitePrefab,
                count = 2,
                hpMultiplier = 1.25f,
                speedMultiplier = 1.05f,
                warningMessage = "⚠ CẢNH BÁO: 2 ELITE STONE GOLEM XUẤT HIỆN! ⚠"
            }
        };

        waveData.bossEncounter = new WaveDataSO.BossEncounterConfig
        {
            bossPrefab = bossPrefab,
            bossDisplayName = "SOLAR GOLEM — ECLIPSE WARDEN",
            arenaRadius = 9.5f,
            minSpawnDistanceFromPlayer = 6.0f,
            maxSpawnDistanceFromPlayer = 7.5f,
            bossHpMultiplier = 1f,
            bossSpeedMultiplier = 1f,
            allowMinionSpawnsDuringBoss = true,
            bossPhaseMinionInterval = 4.5f,
            bossPhaseMaxMinions = 10,
            clearOutsideBuffer = 4.0f
        };

        EditorUtility.SetDirty(waveData);
        return waveData;
    }

    private static void WireGameSceneSystems(GameObject elitePrefab, GameObject bossPrefab, WaveDataSO waveData)
    {
        GameObject systemsRoot = GameObject.Find("GameSystems");
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject("GameSystems");
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Create GameSystems");
        }

        // 1. ObjectPoolManager: prewarm Elite (4) & Boss (1)
        ObjectPoolManager poolManager = UnityEngine.Object.FindFirstObjectByType<ObjectPoolManager>();
        if (poolManager != null)
        {
            EnsureInitialPoolEntry(poolManager, elitePrefab, 4);
            EnsureInitialPoolEntry(poolManager, bossPrefab, 1);
        }

        // 2. EnemySpawner: gắn WaveData_Alpha & bật Off-screen Ring Spawn
        EnemySpawner spawner = UnityEngine.Object.FindFirstObjectByType<EnemySpawner>();
        if (spawner != null)
        {
            SerializedObject spSO = new SerializedObject(spawner);
            spSO.FindProperty("waveData").objectReferenceValue = waveData;
            spSO.FindProperty("useCameraOffscreenRing").boolValue = true;
            spSO.FindProperty("useArenaBounds").boolValue = false;
            spSO.ApplyModifiedProperties();
        }

        // 3. GameTimer: bật triggerBossPhaseAtEnd = true
        GameTimer gameTimer = UnityEngine.Object.FindFirstObjectByType<GameTimer>();
        if (gameTimer != null)
        {
            SerializedObject timerSO = new SerializedObject(gameTimer);
            timerSO.FindProperty("triggerBossPhaseAtEnd").boolValue = true;
            timerSO.ApplyModifiedProperties();
        }

        // 4. BossArenaController
        PlayerController playerCtrl = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        BossArenaController arenaCtrl = UnityEngine.Object.FindFirstObjectByType<BossArenaController>();
        if (arenaCtrl == null)
        {
            GameObject arenaGo = new GameObject("BossArenaController");
            Undo.RegisterCreatedObjectUndo(arenaGo, "Create BossArenaController");
            arenaGo.transform.SetParent(systemsRoot.transform, false);
            arenaCtrl = arenaGo.AddComponent<BossArenaController>();
        }

        SerializedObject arenaSO = new SerializedObject(arenaCtrl);
        arenaSO.FindProperty("playerController").objectReferenceValue = playerCtrl;
        arenaSO.ApplyModifiedProperties();

        // 5. BossHealthBarUI & BossHealthBar_Panel trên InGameHUD_Canvas
        BossHealthBarUI bossBarUI = SetupBossHealthBarUI();

        // 6. BossPhaseManager
        HUDController hudController = UnityEngine.Object.FindFirstObjectByType<HUDController>();
        BossPhaseManager phaseManager = UnityEngine.Object.FindFirstObjectByType<BossPhaseManager>();
        if (phaseManager == null)
        {
            GameObject pmGo = new GameObject("BossPhaseManager");
            Undo.RegisterCreatedObjectUndo(pmGo, "Create BossPhaseManager");
            pmGo.transform.SetParent(systemsRoot.transform, false);
            phaseManager = pmGo.AddComponent<BossPhaseManager>();
        }

        SerializedObject pmSO = new SerializedObject(phaseManager);
        pmSO.FindProperty("enemySpawner").objectReferenceValue = spawner;
        pmSO.FindProperty("arenaController").objectReferenceValue = arenaCtrl;
        pmSO.FindProperty("bossHealthBarUI").objectReferenceValue = bossBarUI;
        pmSO.FindProperty("hudController").objectReferenceValue = hudController;
        pmSO.FindProperty("poolManager").objectReferenceValue = poolManager;
        pmSO.FindProperty("playerTransform").objectReferenceValue = playerCtrl != null ? playerCtrl.transform : null;
        pmSO.FindProperty("fallbackBossPrefab").objectReferenceValue = bossPrefab;
        pmSO.ApplyModifiedProperties();

        // 7. GameManager: wire các hệ thống A3
        GameManager gm = UnityEngine.Object.FindFirstObjectByType<GameManager>();
        if (gm != null)
        {
            SerializedObject gmSO = new SerializedObject(gm);
            gmSO.FindProperty("bossPhaseManager").objectReferenceValue = phaseManager;
            gmSO.FindProperty("bossArenaController").objectReferenceValue = arenaCtrl;
            gmSO.FindProperty("bossHealthBarUI").objectReferenceValue = bossBarUI;
            gmSO.FindProperty("playerController").objectReferenceValue = playerCtrl;
            gmSO.ApplyModifiedProperties();
            Selection.activeGameObject = phaseManager.gameObject;
        }

        // 8. AlphaA3SmokeTester (F10 Auto Smoke-Test)
        EnsureSmokeTesterAttached(systemsRoot);
    }

    private static AlphaA3SmokeTester EnsureSmokeTesterAttached(GameObject systemsRoot)
    {
        AlphaA3SmokeTester tester = UnityEngine.Object.FindFirstObjectByType<AlphaA3SmokeTester>();
        if (tester == null)
        {
            Transform existingTf = systemsRoot != null ? systemsRoot.transform.Find("AlphaA3SmokeTester") : null;
            GameObject testerGo = existingTf != null ? existingTf.gameObject : new GameObject("AlphaA3SmokeTester");
            if (existingTf == null)
            {
                Undo.RegisterCreatedObjectUndo(testerGo, "Create AlphaA3SmokeTester");
                if (systemsRoot != null)
                {
                    testerGo.transform.SetParent(systemsRoot.transform, false);
                }
            }
            tester = testerGo.GetComponent<AlphaA3SmokeTester>();
            if (tester == null)
            {
                tester = Undo.AddComponent<AlphaA3SmokeTester>(testerGo);
            }
        }

        SerializedObject testerSO = new SerializedObject(tester);
        SerializedProperty autoRunProp = testerSO.FindProperty("autoRunOnPlay");
        if (autoRunProp != null)
        {
            autoRunProp.boolValue = false;
        }
        testerSO.ApplyModifiedProperties();
        return tester;
    }

    private static BossHealthBarUI SetupBossHealthBarUI()
    {
        GameObject canvasGo = GameObject.Find("InGameHUD_Canvas");
        if (canvasGo == null)
        {
            Canvas anyCanvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (anyCanvas != null) canvasGo = anyCanvas.gameObject;
        }

        if (canvasGo == null)
        {
            Debug.LogWarning("[AlphaA3Setup] Không tìm thấy InGameHUD_Canvas để dựng BossHealthBar_Panel!");
            return UnityEngine.Object.FindFirstObjectByType<BossHealthBarUI>();
        }

        TMP_FontAsset sharedFont = TMP_Settings.defaultFontAsset;
        TextMeshProUGUI existingTmp = canvasGo.GetComponentInChildren<TextMeshProUGUI>(true);
        if (existingTmp != null && existingTmp.font != null)
        {
            sharedFont = existingTmp.font;
        }

        // Đẩy WaveWarningText xuống dưới BossHealthBar_Panel để không bị che khuất
        Transform warningTf = canvasGo.transform.Find("WaveWarningText");
        if (warningTf != null)
        {
            RectTransform wrt = warningTf.GetComponent<RectTransform>();
            if (wrt != null)
            {
                wrt.anchorMin = new Vector2(0.5f, 1f);
                wrt.anchorMax = new Vector2(0.5f, 1f);
                wrt.pivot = new Vector2(0.5f, 0.5f);
                wrt.anchoredPosition = new Vector2(0f, -165f);
            }
        }

        Transform oldPanel = canvasGo.transform.Find("BossHealthBar_Panel");
        if (oldPanel != null)
        {
            Undo.DestroyObjectImmediate(oldPanel.gameObject);
        }

        GameObject panelGo = new GameObject("BossHealthBar_Panel");
        Undo.RegisterCreatedObjectUndo(panelGo, "Create BossHealthBar_Panel");
        panelGo.transform.SetParent(canvasGo.transform, false);

        RectTransform panelRt = panelGo.AddComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 1f);
        panelRt.anchorMax = new Vector2(0.5f, 1f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.anchoredPosition = new Vector2(0f, -108f);
        panelRt.sizeDelta = new Vector2(640f, 52f);

        Image bgImg = panelGo.AddComponent<Image>();
        bgImg.color = new Color(0.06f, 0.05f, 0.08f, 0.92f);

        // Thanh máu nền + delayed + fill
        GameObject barTrack = new GameObject("HP_Track");
        barTrack.transform.SetParent(panelGo.transform, false);
        RectTransform trackRt = barTrack.AddComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 0f);
        trackRt.anchorMax = new Vector2(1f, 0f);
        trackRt.pivot = new Vector2(0.5f, 0f);
        trackRt.anchoredPosition = new Vector2(0f, 6f);
        trackRt.sizeDelta = new Vector2(-24f, 22f);
        Image trackImg = barTrack.AddComponent<Image>();
        trackImg.color = new Color(0.18f, 0.14f, 0.16f, 1f);

        Sprite whiteSprite = CreateSolidWhiteSprite();

        GameObject delayedGo = new GameObject("HP_DelayedFill");
        delayedGo.transform.SetParent(barTrack.transform, false);
        RectTransform delayedRt = delayedGo.AddComponent<RectTransform>();
        StretchRect(delayedRt);
        Image delayedImg = delayedGo.AddComponent<Image>();
        delayedImg.sprite = whiteSprite;
        delayedImg.color = new Color(1f, 0.72f, 0.25f, 0.9f);
        delayedImg.type = Image.Type.Filled;
        delayedImg.fillMethod = Image.FillMethod.Horizontal;
        delayedImg.fillAmount = 1f;

        GameObject fillGo = new GameObject("HP_Fill");
        fillGo.transform.SetParent(barTrack.transform, false);
        RectTransform fillRt = fillGo.AddComponent<RectTransform>();
        StretchRect(fillRt);
        Image fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = whiteSprite;
        fillImg.color = new Color(0.92f, 0.2f, 0.16f, 1f);
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillAmount = 1f;

        // Tên Boss góc trái trên
        GameObject nameGo = new GameObject("BossNameText");
        nameGo.transform.SetParent(panelGo.transform, false);
        RectTransform nameRt = nameGo.AddComponent<RectTransform>();
        nameRt.anchorMin = new Vector2(0f, 1f);
        nameRt.anchorMax = new Vector2(0.75f, 1f);
        nameRt.pivot = new Vector2(0f, 1f);
        nameRt.anchoredPosition = new Vector2(12f, -3f);
        nameRt.sizeDelta = new Vector2(0f, 22f);
        TextMeshProUGUI nameTmp = nameGo.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null) nameTmp.font = sharedFont;
        nameTmp.text = "SOLAR GOLEM — ECLIPSE WARDEN";
        nameTmp.fontSize = 16f;
        nameTmp.fontStyle = FontStyles.Bold;
        nameTmp.color = new Color(1f, 0.85f, 0.35f, 1f);
        nameTmp.alignment = TextAlignmentOptions.MidlineLeft;

        // HP Text góc phải trên
        GameObject hpTextGo = new GameObject("BossHpText");
        hpTextGo.transform.SetParent(panelGo.transform, false);
        RectTransform hpRt = hpTextGo.AddComponent<RectTransform>();
        hpRt.anchorMin = new Vector2(0.75f, 1f);
        hpRt.anchorMax = new Vector2(1f, 1f);
        hpRt.pivot = new Vector2(1f, 1f);
        hpRt.anchoredPosition = new Vector2(-12f, -3f);
        hpRt.sizeDelta = new Vector2(0f, 22f);
        TextMeshProUGUI hpTmp = hpTextGo.AddComponent<TextMeshProUGUI>();
        if (sharedFont != null) hpTmp.font = sharedFont;
        hpTmp.text = "1600 / 1600";
        hpTmp.fontSize = 15f;
        hpTmp.fontStyle = FontStyles.Bold;
        hpTmp.color = Color.white;
        hpTmp.alignment = TextAlignmentOptions.MidlineRight;

        BossHealthBarUI bossBarUI = canvasGo.GetComponent<BossHealthBarUI>();
        if (bossBarUI == null) bossBarUI = canvasGo.AddComponent<BossHealthBarUI>();
        bossBarUI.SetComponents(panelGo, nameTmp, hpTmp, fillImg, delayedImg);

        panelGo.SetActive(false);
        return bossBarUI;
    }

    private static Sprite CreateSolidWhiteSprite()
    {
        return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
    }

    private static void StretchRect(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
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
                element.FindPropertyRelative("initialSize").intValue = Mathf.Max(
                    initialSize,
                    element.FindPropertyRelative("initialSize").intValue
                );
                poolSO.ApplyModifiedProperties();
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

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath))
        {
            return;
        }

        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
#endif
