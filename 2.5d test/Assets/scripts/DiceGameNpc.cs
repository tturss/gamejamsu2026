using System;
using System.Collections;
using UnityEngine;

// Игра в кубик с НПС. Висит рядом с NpcInteract на том же объекте.
// Когда заканчивается разговор Start After Dialogue — бросается d20 точно так же,
// как кубики при входе в комнату (то же окно StatRollUI, только один кубик).
// Выпало больше Win Above — победа и разговор Win Dialogue, иначе — Lose Dialogue.
// Играть можно один раз: потом НПС говорит Done Dialogue (если задан).
// Победа — подарок: после разговора открывается книга баффов (выбор из трёх, как после комнаты).
public class DiceGameNpc : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    // кто играл, победа ли, что выпало (сюда потом можно повесить награду)
    public static event Action<DiceGameNpc, bool, int> OnFinished;

    [Header("Разговоры")]
    [Tooltip("После какого куска разговора начинается игра")]
    public DialogueSO startAfterDialogue;
    [Tooltip("Разговор после победы")]
    public DialogueSO winDialogue;
    [Tooltip("Разговор после проигрыша")]
    public DialogueSO loseDialogue;
    [Tooltip("Что НПС говорит, если подойти к нему после игры (пусто — разговор не меняется)")]
    public DialogueSO doneDialogue;

    [Header("Правила")]
    [Tooltip("Победа, если выпало БОЛЬШЕ этого числа (кубик d20)")]
    public int winAbove = 10;
    [Tooltip("Сколько секунд показывать выпавшее число")]
    public float holdTime = 1.2f;

    [Header("Подарок")]
    [Tooltip("После победы (когда закончится разговор) открывается выбор баффа")]
    public bool giftOnWin = true;
    [Tooltip("Бафф даже за проигрыш")]
    public bool giftOnLose = false;

    public bool Played { get; private set; }

    bool lockedByUs, giftPending;

    void OnEnable() => DialogueUI.OnDialogueEnded += DialogueEnded;
    void OnDisable()
    {
        DialogueUI.OnDialogueEnded -= DialogueEnded;
        Unlock();
    }

    void DialogueEnded(DialogueSO last)
    {
        // разговор после броска закончился — дарим бафф
        if (giftPending) { giftPending = false; StartCoroutine(GiveGift()); return; }
        if (!startAfterDialogue || last != startAfterDialogue || IsOpen || !NpcInteract.IsMine(gameObject)) return;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        // ждём пару кадров: окно диалога ещё снимает блокировку героини
        yield return null;
        yield return null;
        IsOpen = true;
        if (PlayerCombat.I && !PlayerCombat.I.Locked) { PlayerCombat.I.Locked = true; lockedByUs = true; }

        int roll = 0;
        var roller = RunManager.I && RunManager.I.statRoll ? RunManager.I.statRoll
                   : FindAnyObjectByType<StatRollUI>(FindObjectsInactive.Include);
        if (roller)
        {
            bool finished = false;
            roller.RollOnce(v => { roll = v; finished = true; }, holdTime);
            while (!finished) yield return null;
        }
        else roll = UnityEngine.Random.Range(1, 21);   // окна кубиков в сцене нет — просто число

        bool won = roll > winAbove;
        Unlock();
        Played = true;
        if (doneDialogue && TryGetComponent(out NpcInteract npc)) npc.dialogue = doneDialogue;
        if (PlayerStats.I && PlayerStats.I.TryGetComponent(out PlayerController pc)) pc.RelockCursor();
        OnFinished?.Invoke(this, won, roll);
        bool gift = won ? giftOnWin : giftOnLose;
        var d = won ? winDialogue : loseDialogue;
        if (d && DialogueUI.I) { giftPending = gift; DialogueUI.I.Play(d); }
        else if (gift) StartCoroutine(GiveGift());
    }

    // книга баффов: выбор из трёх; бафф из лобби переживёт вход в биом
    IEnumerator GiveGift()
    {
        yield return null;
        yield return null;
        var screen = RunManager.I && RunManager.I.buffScreen ? RunManager.I.buffScreen
                   : FindAnyObjectByType<BuffScreen>(FindObjectsInactive.Include);
        if (!screen) yield break;
        int before = RunState.I ? RunState.I.buffs.Count : 0;
        screen.Show(() =>
        {
            if (RunState.I && RunState.I.buffs.Count > before) RunState.I.MarkGift(RunState.I.buffs[RunState.I.buffs.Count - 1]);
            if (PlayerStats.I && PlayerStats.I.TryGetComponent(out PlayerController pc)) pc.RelockCursor();
        });
    }

    void Unlock()
    {
        if (lockedByUs && PlayerCombat.I) PlayerCombat.I.Locked = false;
        lockedByUs = false;
        IsOpen = false;
    }
}
