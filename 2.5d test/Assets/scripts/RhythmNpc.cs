using System.Collections;
using UnityEngine;

// НПС-бард для ритм-игры. Висит рядом с NpcInteract на том же объекте.
// Когда заканчивается разговор Start After Dialogue — начинается ритм-игра (RhythmGame).
// После игры — разговор Win Dialogue или Lose Dialogue (можно оставить пустыми).
public class RhythmNpc : MonoBehaviour
{
    [Tooltip("После какого куска разговора начинается игра (обычно последний кусок, где бард предлагает сыграть)")]
    public DialogueSO startAfterDialogue;
    [Tooltip("Разговор после победы (можно пусто)")]
    public DialogueSO winDialogue;
    [Tooltip("Разговор после проигрыша (можно пусто)")]
    public DialogueSO loseDialogue;

    void OnEnable()
    {
        DialogueUI.OnDialogueEnded += DialogueEnded;
        RhythmGame.OnFinished += Finished;
    }

    void OnDisable()
    {
        DialogueUI.OnDialogueEnded -= DialogueEnded;
        RhythmGame.OnFinished -= Finished;
    }

    void DialogueEnded(DialogueSO last)
    {
        if (!startAfterDialogue || last != startAfterDialogue || !NpcInteract.IsMine(gameObject)) return;
        StartCoroutine(StartGameSoon());
    }

    IEnumerator StartGameSoon()
    {
        // ждём пару кадров: окно диалога ещё снимает блокировку героини
        yield return null;
        yield return null;
        if (!RhythmGame.I)
        {
            Debug.LogWarning("RhythmNpc: в сцене нет RhythmGame (объект с компонентом RhythmGame).");
            yield break;
        }
        RhythmGame.I.Begin(this);
    }

    void Finished(RhythmNpc npc, bool won, float accuracy)
    {
        if (npc != this) return;
        var d = won ? winDialogue : loseDialogue;
        if (d && DialogueUI.I) DialogueUI.I.Play(d);
    }
}
