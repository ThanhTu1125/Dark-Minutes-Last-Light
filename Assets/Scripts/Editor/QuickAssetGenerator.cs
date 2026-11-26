using UnityEditor;
using UnityEngine;
using System.IO;

public static class QuickAssetGenerator
{
    [MenuItem("DarkMinutes/Generate Default Assets")]
    public static void GenerateDefaultAssets()
    {
        string weaponDir = "Assets/ScriptableObjects/Weapons";
        string enemyDir = "Assets/ScriptableObjects/Enemies";

        if (!Directory.Exists(weaponDir)) Directory.CreateDirectory(weaponDir);
        if (!Directory.Exists(enemyDir)) Directory.CreateDirectory(enemyDir);

        // 1. TẠO 3 VŨ KHÍ GDD
        CreateOrUpdateWeapon(weaponDir + "/Pistol.asset", WeaponType.Pistol, "Pistol", 10f, 0.35f, 16f, 14f, 4f, 1, 1, 0f);
        CreateOrUpdateWeapon(weaponDir + "/Shotgun.asset", WeaponType.Shotgun, "Shotgun", 8f, 0.7f, 13f, 8f, 6f, 1, 5, 28f);
        CreateOrUpdateWeapon(weaponDir + "/ArcRifle.asset", WeaponType.ArcRifle, "Arc Rifle", 20f, 0.55f, 18f, 20f, 5f, 3, 1, 0f);

        // 2. TẠO 4 QUÁI VẬT GDD
        CreateOrUpdateEnemy(enemyDir + "/ShadowBeast.asset", EnemyType.ShadowBeast, "Shadow Beast", 25f, 3.2f, 1, 0.5f, 15, false);
        CreateOrUpdateEnemy(enemyDir + "/Crawler.asset", EnemyType.Crawler, "Crawler", 18f, 5.0f, 1, 0.4f, 20, false);
        CreateOrUpdateEnemy(enemyDir + "/Brute.asset", EnemyType.Brute, "Brute", 90f, 2.0f, 2, 0.7f, 40, false);
        CreateOrUpdateEnemy(enemyDir + "/Phantom.asset", EnemyType.Phantom, "Phantom", 45f, 4.2f, 2, 0.45f, 35, false);

        // Quái Elite
        CreateOrUpdateEnemy(enemyDir + "/Elite_ShadowBeast.asset", EnemyType.ShadowBeast, "Elite Shadow Beast", 120f, 3.5f, 2, 0.4f, 80, true);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("Đã tạo tự động đầy đủ 3 Vũ Khí và 5 Loại Quái Vật chuẩn GDD vào Assets/ScriptableObjects/!");
    }

    private static void CreateOrUpdateWeapon(
        string path,
        WeaponType type,
        string name,
        float dmg,
        float rate,
        float spd,
        float rng,
        float kb,
        int pierce,
        int count,
        float spread)
    {
        WeaponDataSO weapon = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(path);
        if (weapon == null)
        {
            weapon = ScriptableObject.CreateInstance<WeaponDataSO>();
            AssetDatabase.CreateAsset(weapon, path);
        }

        weapon.weaponType = type;
        weapon.weaponName = name;
        weapon.damage = dmg;
        weapon.fireRate = rate;
        weapon.bulletSpeed = spd;
        weapon.range = rng;
        weapon.knockback = kb;
        weapon.pierceCount = pierce;
        weapon.projectileCount = count;
        weapon.spreadAngle = spread;

        EditorUtility.SetDirty(weapon);
    }

    private static void CreateOrUpdateEnemy(
        string path,
        EnemyType type,
        string name,
        float hp,
        float spd,
        int dmg,
        float cd,
        int exp,
        bool elite)
    {
        EnemyDataSO enemy = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(path);
        if (enemy == null)
        {
            enemy = ScriptableObject.CreateInstance<EnemyDataSO>();
            AssetDatabase.CreateAsset(enemy, path);
        }

        enemy.enemyType = type;
        enemy.enemyName = name;
        enemy.maxHealth = hp;
        enemy.moveSpeed = spd;
        enemy.touchDamage = dmg;
        enemy.damageCooldown = cd;
        enemy.expReward = exp;
        enemy.isElite = elite;

        EditorUtility.SetDirty(enemy);
    }
}
