using System;
using System.Collections;
using UnityEngine;

// Куропатка — компаньон в лобби. Все разговоры лобби идут через неё.
// Сама начинает разговор, когда героиня появляется в лобби:
//   1) самый первый раз — Intro (пробуждение);
//   2) после первой победы над боссом — разговор про этот биом (море: аукцион выигран / проигран);
//   3) все три босса побеждены — Final (героиня идёт к брату), после него открывается дверь к брату.
// Подойти и нажать E — Talk (вопросы). После финала — After End.
// Скин: что купили у Кена (AuctionNpc.Prize) — такие кадры и показываются. Купили зелье — рядом курапатёнок.
[RequireComponent(typeof(NpcInteract))]
public class PartridgeCompanion : MonoBehaviour
{
    [Header("Разговоры")]
    [Tooltip("Первое пробуждение героини")]
    public DialogueSO introDialogue;
    [Tooltip("Если снова спросить (E) — ответы на вопросы")]
    public DialogueSO talkDialogue;
    [Tooltip("После первой победы над боссом: 0 — лес, 1 — тропики, 2 — море (аукцион выигран)")]
    public DialogueSO[] returnDialogues = new DialogueSO[3];
    [Tooltip("После моря, если аукцион проигран")]
    public DialogueSO seaLostDialogue;
    [Tooltip("Все три босса побеждены — героиня идёт к брату")]
    public DialogueSO finalDialogue;
    [Tooltip("Разговор по E после боя с братом")]
    public DialogueSO afterEndDialogue;
    [Tooltip("Через сколько секунд после появления в лобби Куропатка заговорит сама")]
    public float autoTalkDelay = 1.2f;

    [Header("Скины (кадры анимации)")]
    public SpriteFlipbook flipbook;
    [Tooltip("Обычные кадры")]
    public Sprite[] defaultFrames;
    [Tooltip("Размер обычной картинки")]
    public float defaultScale = 0.38f;
    [Tooltip("Скин с пятками (skin_feet)")]
    public Sprite[] feetFrames;
    [Tooltip("Скин в наушниках (skin_dude)")]
    public Sprite[] dudeFrames;
    [Tooltip("Новогодний скин (skin_winter)")]
    public Sprite[] winterFrames;
    [Tooltip("Размер картинки скина (на скинах нарисована ветка)")]
    public float skinScale = 0.6f;
    [Tooltip("Сдвиг картинки скина, чтобы нарисованная ветка легла на гнездо")]
    public Vector3 skinOffset;

    [Header("Зелье")]
    [Tooltip("Курапатёнок в гнезде: появляется, если у Кена купили зелье")]
    public GameObject chick;
    [Tooltip("Имя приза-зелья (ShopItem → Item Id)")]
    public string potionId = "potion";

    NpcInteract npc;
    Vector3 basePos;
    Action afterTalk;
    bool waiting;

    public string CurrentSkin { get; private set; } = "";

    void Awake()
    {
        npc = GetComponent<NpcInteract>();
        if (!flipbook) flipbook = GetComponent<SpriteFlipbook>();
        basePos = transform.position;
    }

    void OnEnable()
    {
        DialogueUI.OnDialogueEnded += DialogueEnded;
        AuctionNpc.OnPrizeBought += PrizeBought;
        StoryProgress.OnChanged += UpdateTalk;
    }

    void OnDisable()
    {
        DialogueUI.OnDialogueEnded -= DialogueEnded;
        AuctionNpc.OnPrizeBought -= PrizeBought;
        StoryProgress.OnChanged -= UpdateTalk;
    }

    void Start()
    {
        ApplySkin();
        UpdateTalk();
        StartCoroutine(AutoTalk());
    }

    // ---------- Разговоры ----------

    IEnumerator AutoTalk()
    {
        yield return StoryDirector.WaitFree(autoTalkDelay);
        if (!StoryProgress.IntroDone && introDialogue)
        {
            Say(introDialogue, () => { StoryProgress.IntroDone = true; CheckReturn(); });
            yield break;
        }
        CheckReturn();
    }

    // разговор про только что пройденный биом, потом — проверка финала
    void CheckReturn()
    {
        int b = StoryProgress.PendingReturn;
        DialogueSO d = null;
        if (b >= 0 && b < returnDialogues.Length)
            d = b == 2 && !AuctionNpc.Bought && seaLostDialogue ? seaLostDialogue : returnDialogues[b];
        if (b >= 0) StoryProgress.ClearPending();
        if (d) Say(d, CheckFinal);
        else CheckFinal();
    }

    void CheckFinal()
    {
        if (StoryProgress.AllBossesBeaten && !StoryProgress.FinalUnlocked && finalDialogue)
            Say(finalDialogue, () => StoryProgress.FinalUnlocked = true);
        UpdateTalk();
    }

    void Say(DialogueSO d, Action done)
    {
        if (!DialogueUI.I) { done?.Invoke(); return; }
        afterTalk = done;
        waiting = true;
        NpcInteract.LastTalked = npc;
        DialogueUI.I.Play(d);
    }

    void DialogueEnded(DialogueSO last)
    {
        if (!waiting) return;
        waiting = false;
        var a = afterTalk; afterTalk = null;
        // следующий разговор — через кадр, когда окно уже закрылось
        if (a != null) StartCoroutine(NextFrame(a));
    }

    IEnumerator NextFrame(Action a)
    {
        yield return null;
        yield return null;
        a();
    }

    // что Куропатка скажет по E
    void UpdateTalk()
    {
        var d = StoryProgress.FinalDone && afterEndDialogue ? afterEndDialogue : talkDialogue;
        if (d && npc) npc.dialogue = d;
    }

    // ---------- Скины ----------

    void PrizeBought(string prize) => ApplySkin();

    public void ApplySkin()
    {
        if (chick) chick.SetActive(AuctionNpc.Prize == potionId);
        string id = AuctionNpc.Prize;
        Sprite[] frames = id == "skin_feet" ? feetFrames : id == "skin_dude" ? dudeFrames : id == "skin_winter" ? winterFrames : null;
        bool skin = frames != null && frames.Length > 0;
        if (!skin) frames = defaultFrames;
        CurrentSkin = skin ? id : "";
        if (flipbook && frames != null && frames.Length > 0)
        {
            flipbook.frames = frames;
            if (flipbook.sr) flipbook.sr.sprite = frames[0];
        }
        transform.localScale = Vector3.one * (skin ? skinScale : defaultScale);
        transform.position = basePos + (skin ? skinOffset : Vector3.zero);
    }
}
