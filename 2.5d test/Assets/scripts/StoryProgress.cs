using System;
using UnityEngine;

// Сюжет: что уже произошло. Хранится в PlayerPrefs (ключи story_...), переживает выход из игры.
//   IntroDone — Куропатка уже разбудила героиню (первый разговор в лобби);
//   BiomeEntered — героиня уже сказала свою фразу при первом входе в биом;
//   BossBeaten(0/1/2) — побеждён босс леса / тропиков / моря;
//   PendingReturn — какой босс побеждён только что (Куропатка скажет про него в лобби), -1 — никакой;
//   FinalUnlocked — открыта дверь к брату; FinalDone — бой с братом пройден, брат в лобби.
// Сбросить всё — F9 (DebugKeys) или StoryProgress.ResetAll(). Открыть дверь к брату сразу — F12.
public static class StoryProgress
{
    const string P = "story_";

    // что-то изменилось (двери и НПС, которые зависят от сюжета, обновляются)
    public static event Action OnChanged;

    static bool Get(string k) => PlayerPrefs.GetInt(P + k, 0) == 1;

    static void Set(string k, bool v)
    {
        PlayerPrefs.SetInt(P + k, v ? 1 : 0);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    public static bool IntroDone { get => Get("intro"); set => Set("intro", value); }
    public static bool BiomeEntered { get => Get("biome_entered"); set => Set("biome_entered", value); }
    public static bool FinalUnlocked { get => Get("final_unlocked"); set => Set("final_unlocked", value); }
    public static bool FinalDone { get => Get("final_done"); set => Set("final_done", value); }

    public static bool BossBeaten(int branch) => Get("boss" + branch);
    public static bool AllBossesBeaten => BossBeaten(0) && BossBeaten(1) && BossBeaten(2);
    public static int PendingReturn => PlayerPrefs.GetInt(P + "pending", -1);

    // босс ветки побеждён. Разговор в лобби — только после первой победы над этим боссом
    public static void MarkBossBeaten(int branch)
    {
        if (branch < 0 || branch > 2) return;
        if (!BossBeaten(branch)) PlayerPrefs.SetInt(P + "pending", branch);
        PlayerPrefs.SetInt(P + "boss" + branch, 1);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    public static void ClearPending()
    {
        PlayerPrefs.SetInt(P + "pending", -1);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    // отладка (F12): все три босса побеждены, дверь к брату открыта
    public static void DebugUnlockFinal()
    {
        for (int b = 0; b < 3; b++) PlayerPrefs.SetInt(P + "boss" + b, 1);
        PlayerPrefs.SetInt(P + "intro", 1);
        PlayerPrefs.SetInt(P + "final_unlocked", 1);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    public static void ResetAll()
    {
        foreach (var k in new[] { "intro", "biome_entered", "final_unlocked", "final_done", "boss0", "boss1", "boss2" })
            PlayerPrefs.DeleteKey(P + k);
        PlayerPrefs.SetInt(P + "pending", -1);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }
}
