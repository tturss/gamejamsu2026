using UnityEngine;

// Включает объекты, когда в сюжете что-то произошло (StoryProgress), и выключает до этого.
// Например: дверь к брату — Show When = FinalUnlocked; брат в лобби — Show When = FinalDone.
// Сам объект со StoryGate должен оставаться включённым (повесь на LobbyLogic), прячутся только Targets.
public class StoryGate : MonoBehaviour
{
    [Tooltip("Когда показывать объекты")]
    public StoryFlag showWhen = StoryFlag.FinalUnlocked;
    [Tooltip("Наоборот: показывать, пока условие НЕ выполнено")]
    public bool invert;
    [Tooltip("Что включать и выключать")]
    public GameObject[] targets;

    void OnEnable()
    {
        StoryProgress.OnChanged += Refresh;
        Refresh();
    }

    void OnDisable() => StoryProgress.OnChanged -= Refresh;

    bool Check()
    {
        switch (showWhen)
        {
            case StoryFlag.IntroDone: return StoryProgress.IntroDone;
            case StoryFlag.AllBossesBeaten: return StoryProgress.AllBossesBeaten;
            case StoryFlag.FinalUnlocked: return StoryProgress.FinalUnlocked;
            case StoryFlag.FinalDone: return StoryProgress.FinalDone;
        }
        return false;
    }

    void Refresh()
    {
        bool on = Check() != invert;
        if (targets == null) return;
        foreach (var t in targets) if (t && t.activeSelf != on) t.SetActive(on);
    }
}
