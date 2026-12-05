using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class RuneProgressEntry
{
    public string runeId;
    public int level;

    public RuneProgressEntry() { }

    public RuneProgressEntry(string id, int lvl)
    {
        runeId = id;
        level = lvl;
    }
}

[Serializable]
public class PlayerSaveData
{
    public int schemaVersion = 1;
    public int soulShards = 100;
    public int selectedCharacter = 0;
    public int selectedWeapon = 0;
    public int selectedDarkness = 0;
    public int highestUnlockedDarkness = 0;

    public List<string> unlockedCharacters = new List<string> { "Male" };
    public List<string> unlockedWeapons = new List<string> { "Blade" };
    public List<RuneProgressEntry> runeLevels = new List<RuneProgressEntry>();

    public int totalRuns = 0;
    public int totalVictories = 0;
    public int totalKills = 0;
    public float bestSurvivalSeconds = 0f;

    public static PlayerSaveData CreateDefault()
    {
        PlayerSaveData data = new PlayerSaveData();
        data.Sanitize(15);
        return data;
    }

    public void Sanitize(int maxDarkness = 15)
    {
        int clampedMaxDarkness = Mathf.Max(0, maxDarkness);
        schemaVersion = Mathf.Max(1, schemaVersion);
        soulShards = Mathf.Max(0, soulShards);

        selectedCharacter = Enum.IsDefined(typeof(CharacterType), selectedCharacter) ? selectedCharacter : 0;
        selectedWeapon = Enum.IsDefined(typeof(WeaponType), selectedWeapon) ? selectedWeapon : 0;

        highestUnlockedDarkness = Mathf.Clamp(highestUnlockedDarkness, 0, clampedMaxDarkness);
        selectedDarkness = Mathf.Clamp(selectedDarkness, 0, highestUnlockedDarkness);

        if (unlockedCharacters == null)
        {
            unlockedCharacters = new List<string>();
        }
        EnsureUniqueKey(unlockedCharacters, CharacterType.Male.ToString());

        if (unlockedWeapons == null)
        {
            unlockedWeapons = new List<string>();
        }
        EnsureUniqueKey(unlockedWeapons, WeaponType.Blade.ToString());

        if (runeLevels == null)
        {
            runeLevels = new List<RuneProgressEntry>();
        }
        else
        {
            Dictionary<string, int> dedup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < runeLevels.Count; i++)
            {
                RuneProgressEntry entry = runeLevels[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.runeId) || entry.level <= 0)
                {
                    continue;
                }

                if (dedup.TryGetValue(entry.runeId, out int existing))
                {
                    dedup[entry.runeId] = Mathf.Max(existing, entry.level);
                }
                else
                {
                    dedup[entry.runeId] = entry.level;
                }
            }

            runeLevels.Clear();
            foreach (KeyValuePair<string, int> kvp in dedup)
            {
                runeLevels.Add(new RuneProgressEntry(kvp.Key, kvp.Value));
            }
        }

        totalRuns = Mathf.Max(0, totalRuns);
        totalVictories = Mathf.Clamp(totalVictories, 0, totalRuns);
        totalKills = Mathf.Max(0, totalKills);
        bestSurvivalSeconds = Mathf.Max(0f, bestSurvivalSeconds);
    }

    private static void EnsureUniqueKey(List<string> list, string requiredKey)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], requiredKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }
        list.Add(requiredKey);
    }
}

public readonly struct RunRewardSummary
{
    public readonly int ShardsEarned;
    public readonly bool UnlockedNewDarkness;
    public readonly int NewHighestDarkness;
    public readonly int DarknessCleared;
    public readonly bool IsVictory;
    public readonly int TotalShardsAfter;

    public RunRewardSummary(
        int shardsEarned,
        bool unlockedNewDarkness,
        int newHighestDarkness,
        int darknessCleared,
        bool isVictory,
        int totalShardsAfter)
    {
        ShardsEarned = shardsEarned;
        UnlockedNewDarkness = unlockedNewDarkness;
        NewHighestDarkness = newHighestDarkness;
        DarknessCleared = darknessCleared;
        IsVictory = isVictory;
        TotalShardsAfter = totalShardsAfter;
    }
}
