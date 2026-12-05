using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public static class SaveManager
{
    public const string DefaultSaveFileName = "dark_minutes_save.json";

    private static string customSavePathOverride;
    private static PlayerSaveData currentData;

    public static event Action<PlayerSaveData> OnSaveDataChanged;

    public static string ActiveSavePath => !string.IsNullOrEmpty(customSavePathOverride)
        ? customSavePathOverride
        : Path.Combine(Application.persistentDataPath, DefaultSaveFileName);

    public static PlayerSaveData Current
    {
        get
        {
            if (currentData == null)
            {
                Load();
            }
            return currentData;
        }
    }

    public static void UseCustomPathForTesting(string customFilePath)
    {
        customSavePathOverride = customFilePath;
        currentData = null;
    }

    public static void ResetToDefaultPath()
    {
        customSavePathOverride = null;
        currentData = null;
    }

    public static PlayerSaveData Load(int maxDarkness = 15)
    {
        string path = ActiveSavePath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            currentData = PlayerSaveData.CreateDefault();
            currentData.Sanitize(maxDarkness);
            return currentData;
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning("[SaveManager] File save rỗng -> Khôi phục dữ liệu mặc định.");
                currentData = PlayerSaveData.CreateDefault();
                currentData.Sanitize(maxDarkness);
                return currentData;
            }

            PlayerSaveData loaded = JsonUtility.FromJson<PlayerSaveData>(json);
            if (loaded == null)
            {
                Debug.LogWarning("[SaveManager] Không parse được JSON save -> Khôi phục dữ liệu mặc định.");
                currentData = PlayerSaveData.CreateDefault();
                currentData.Sanitize(maxDarkness);
                return currentData;
            }

            loaded.Sanitize(maxDarkness);
            currentData = loaded;
            return currentData;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveManager] Lỗi đọc save tại '{path}': {ex.Message}. Khôi phục dữ liệu mặc định.");
            currentData = PlayerSaveData.CreateDefault();
            currentData.Sanitize(maxDarkness);
            return currentData;
        }
    }

    public static bool Save()
    {
        PlayerSaveData data = Current;
        data.Sanitize(15);

        string targetPath = ActiveSavePath;
        if (string.IsNullOrEmpty(targetPath))
        {
            return false;
        }

        string tmpPath = targetPath + ".tmp";
        try
        {
            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(tmpPath, json, Encoding.UTF8);

            if (File.Exists(targetPath))
            {
                File.Replace(tmpPath, targetPath, null);
            }
            else
            {
                File.Move(tmpPath, targetPath);
            }

            return true;
        }
        catch (Exception ex)
        {
            try
            {
                if (File.Exists(tmpPath))
                {
                    File.Copy(tmpPath, targetPath, true);
                    File.Delete(tmpPath);
                    return true;
                }
            }
            catch (Exception fallbackEx)
            {
                Debug.LogError($"[SaveManager] Ghi file save thất bại (fallback): {fallbackEx.Message}");
            }

            Debug.LogError($"[SaveManager] Ghi file save thất bại tại '{targetPath}': {ex.Message}");
            return false;
        }
    }

    public static void AddSoulShards(int amount)
    {
        if (amount <= 0) return;
        Current.soulShards += amount;
        SaveAndNotify();
    }

    public static bool TrySpendSoulShards(int amount)
    {
        if (amount < 0) return false;
        if (amount == 0) return true;
        if (Current.soulShards < amount) return false;

        Current.soulShards -= amount;
        SaveAndNotify();
        return true;
    }

    public static bool IsCharacterUnlocked(CharacterType type)
    {
        if (type == CharacterType.Male) return true;
        string key = type.ToString();
        List<string> list = Current.unlockedCharacters;
        if (list == null) return false;

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static bool TryUnlockCharacter(CharacterType type, int cost)
    {
        if (IsCharacterUnlocked(type)) return true;
        int safeCost = Mathf.Max(0, cost);
        if (Current.soulShards < safeCost) return false;

        Current.soulShards -= safeCost;
        Current.unlockedCharacters.Add(type.ToString());
        SaveAndNotify();
        return true;
    }

    public static bool IsWeaponUnlocked(WeaponType type)
    {
        if (type == WeaponType.Blade) return true;
        string key = type.ToString();
        List<string> list = Current.unlockedWeapons;
        if (list == null) return false;

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static bool TryUnlockWeapon(WeaponType type, int cost)
    {
        if (IsWeaponUnlocked(type)) return true;
        int safeCost = Mathf.Max(0, cost);
        if (Current.soulShards < safeCost) return false;

        Current.soulShards -= safeCost;
        Current.unlockedWeapons.Add(type.ToString());
        SaveAndNotify();
        return true;
    }

    public static void SetSelectedCharacter(CharacterType type)
    {
        if (!IsCharacterUnlocked(type)) return;
        if (Current.selectedCharacter == (int)type) return;
        Current.selectedCharacter = (int)type;
        SaveAndNotify();
    }

    public static void SetSelectedWeapon(WeaponType type)
    {
        if (!IsWeaponUnlocked(type)) return;
        if (Current.selectedWeapon == (int)type) return;
        Current.selectedWeapon = (int)type;
        SaveAndNotify();
    }

    public static void SetSelectedDarkness(int level, int maxDarkness = 15)
    {
        int clampedHighest = Mathf.Clamp(Current.highestUnlockedDarkness, 0, Mathf.Max(0, maxDarkness));
        int clampedLevel = Mathf.Clamp(level, 0, clampedHighest);
        if (Current.selectedDarkness == clampedLevel) return;

        Current.selectedDarkness = clampedLevel;
        SaveAndNotify();
    }

    public static int GetRuneLevel(string runeId)
    {
        if (string.IsNullOrWhiteSpace(runeId) || Current.runeLevels == null)
        {
            return 0;
        }

        for (int i = 0; i < Current.runeLevels.Count; i++)
        {
            RuneProgressEntry entry = Current.runeLevels[i];
            if (entry != null && string.Equals(entry.runeId, runeId, StringComparison.OrdinalIgnoreCase))
            {
                return Mathf.Max(0, entry.level);
            }
        }
        return 0;
    }

    public static bool TryUpgradeRune(RuneDataSO rune)
    {
        if (rune == null || string.IsNullOrWhiteSpace(rune.runeId))
        {
            return false;
        }

        int currentLevel = GetRuneLevel(rune.runeId);
        int cost = rune.GetCostForNextLevel(currentLevel);
        if (cost < 0 || Current.soulShards < cost)
        {
            return false;
        }

        Current.soulShards -= cost;
        SetRuneLevelInternal(rune.runeId, currentLevel + 1);
        SaveAndNotify();
        return true;
    }

    public static int RefundAllRunes(IList<RuneDataSO> catalogRunes)
    {
        if (Current.runeLevels == null || Current.runeLevels.Count == 0)
        {
            return 0;
        }

        int refunded = 0;
        if (catalogRunes != null)
        {
            for (int i = 0; i < catalogRunes.Count; i++)
            {
                RuneDataSO rune = catalogRunes[i];
                if (rune == null || string.IsNullOrWhiteSpace(rune.runeId)) continue;
                int lvl = GetRuneLevel(rune.runeId);
                if (lvl > 0)
                {
                    refunded += rune.GetTotalInvestedCost(lvl);
                }
            }
        }

        Current.soulShards += refunded;
        Current.runeLevels.Clear();
        SaveAndNotify();
        return refunded;
    }

    public static RunRewardSummary RecordRunResult(
        bool isVictory,
        float survivalSeconds,
        int kills,
        int levelReached,
        int darknessLevel,
        float shardRewardMultiplier,
        int maxDarkness = 15)
    {
        PlayerSaveData data = Current;
        int clampedMaxDarkness = Mathf.Max(0, maxDarkness);
        int safeDarkness = Mathf.Clamp(darknessLevel, 0, clampedMaxDarkness);
        int safeKills = Mathf.Max(0, kills);
        int safeLevel = Mathf.Max(1, levelReached);
        float safeTime = Mathf.Max(0f, survivalSeconds);

        int baseShards = Mathf.Max(
            5,
            Mathf.FloorToInt(safeTime * 0.25f) +
            safeKills * 2 +
            Mathf.Max(0, safeLevel - 1) * 8 +
            (isVictory ? 80 : 0)
        );
        int shardsEarned = Mathf.Max(1, Mathf.RoundToInt(baseShards * Mathf.Max(0.1f, shardRewardMultiplier)));

        data.soulShards += shardsEarned;
        data.totalRuns++;
        data.totalKills += safeKills;
        if (safeTime > data.bestSurvivalSeconds)
        {
            data.bestSurvivalSeconds = safeTime;
        }

        bool unlockedNewDarkness = false;
        if (isVictory)
        {
            data.totalVictories++;
            if (safeDarkness >= data.highestUnlockedDarkness && data.highestUnlockedDarkness < clampedMaxDarkness)
            {
                data.highestUnlockedDarkness++;
                unlockedNewDarkness = true;
            }
        }

        data.Sanitize(clampedMaxDarkness);
        SaveAndNotify();

        return new RunRewardSummary(
            shardsEarned,
            unlockedNewDarkness,
            data.highestUnlockedDarkness,
            safeDarkness,
            isVictory,
            data.soulShards
        );
    }

    public static void SyncSessionFromSave(int maxDarkness = 15)
    {
        PlayerSaveData data = Current;
        data.Sanitize(maxDarkness);

        CharacterType savedChar = (CharacterType)data.selectedCharacter;
        WeaponType savedWeapon = (WeaponType)data.selectedWeapon;

        GameSessionData.SelectedCharacter = IsCharacterUnlocked(savedChar) ? savedChar : CharacterType.Male;
        GameSessionData.SelectedWeapon = IsWeaponUnlocked(savedWeapon) ? savedWeapon : WeaponType.Blade;
        GameSessionData.SelectedDarkness = Mathf.Clamp(data.selectedDarkness, 0, data.highestUnlockedDarkness);
    }

    private static void SetRuneLevelInternal(string runeId, int newLevel)
    {
        for (int i = 0; i < Current.runeLevels.Count; i++)
        {
            RuneProgressEntry entry = Current.runeLevels[i];
            if (entry != null && string.Equals(entry.runeId, runeId, StringComparison.OrdinalIgnoreCase))
            {
                entry.level = newLevel;
                return;
            }
        }

        Current.runeLevels.Add(new RuneProgressEntry(runeId, newLevel));
    }

    private static void SaveAndNotify()
    {
        Save();
        OnSaveDataChanged?.Invoke(Current);
    }
}
