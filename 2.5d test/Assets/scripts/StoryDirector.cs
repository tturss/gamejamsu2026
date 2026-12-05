using System.Collections;
using UnityEngine;

// Сюжет в биомах. Висит в GameSystems (Managers), есть в каждой сцене.
//   Первый вход в любой биом — героиня говорит First Biome Dialogue (один раз за всю игру).
//   Победа над боссом биома — отмечается в StoryProgress, Куропатка скажет об этом в лобби.
public class StoryDirector : MonoBehaviour
{
    [Tooltip("Что героиня говорит, когда впервые заходит в биом")]
    public DialogueSO firstBiomeDialogue;
    [Tooltip("Через сколько секунд после входа (после кубиков) начинается фраза")]
    public float delay = 0.8f;

    void OnEnable() => EncounterRoom.OnRoomCleared += RoomCleared;
    void OnDisable() => EncounterRoom.OnRoomCleared -= RoomCleared;

    void Start()
    {
        bool inBiome = RunManager.I && RunManager.I.startBranch >= 0;
        if (inBiome && !StoryProgress.BiomeEntered && firstBiomeDialogue) StartCoroutine(FirstBiome());
    }

    IEnumerator FirstBiome()
    {
        yield return WaitFree(delay);
        StoryProgress.BiomeEntered = true;
        if (DialogueUI.I) DialogueUI.I.Play(firstBiomeDialogue);
    }

    void RoomCleared(EncounterRoom room)
    {
        if (!room || !room.isBoss || !RunManager.I) return;
        StoryProgress.MarkBossBeaten(RunManager.I.CurrentBranch);
    }

    // ждать, пока не открыт ни один экран (кубики, книга баффов, другой разговор, пауза)
    public static IEnumerator WaitFree(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        while (true)
        {
            bool statRoll = RunManager.I && RunManager.I.statRoll && RunManager.I.statRoll.gameObject.activeInHierarchy;
            if (!statRoll && !DialogueUI.IsOpen && Time.timeScale > 0f && DialogueUI.I) break;
            yield return null;
        }
    }
}
