using System;
using System.Collections;
using UnityEngine;

// Аукцион чайки Кена (пляж). Висит рядом с NpcInteract (и DiceGameNpc) на том же объекте.
// Разговор Auction Dialogue («Последняя ставка…») заканчивается — дальше смотрим копилку (CoinBank):
//   монеток хватает (Price) — разговор Buy Dialogue: героиня перебивает ставку, в конце выбор приза (варианты ответа);
//   не хватает — разговор Sold Dialogue: лот уходит Ларперу Лэрри.
// Оба разговора дальше идут в общий (поле Next у них), там же начинается игра в кубик (DiceGameNpc).
// Купить можно один раз за всё время: что выбрали, хранится в PlayerPrefs (ключ auction_prize).
public class AuctionNpc : MonoBehaviour
{
    [Header("Разговоры")]
    [Tooltip("Начало: Кен зазывает на аукцион (это же поле Dialogue у NpcInteract)")]
    public DialogueSO auctionDialogue;
    [Tooltip("Монеток хватает: героиня перебивает ставку. Варианты ответа в конце — выбор приза")]
    public DialogueSO buyDialogue;
    [Tooltip("Монеток не хватает: лот продан другому")]
    public DialogueSO soldDialogue;
    [Tooltip("С чего начинается разговор, если приз уже куплен в прошлый раз (аукциона больше нет)")]
    public DialogueSO afterPurchaseDialogue;

    [Header("Покупка")]
    [Tooltip("Сколько монеток стоит лот")]
    public int price = CoinBank.Total;
    [Tooltip("Имена призов по порядку вариантов ответа в Buy Dialogue (0 — первый вариант, 1 — второй)")]
    public string[] prizeIds = { "egg", "skins" };

    const string PrizeKey = "auction_prize";

    // что купили (пусто — ещё ничего): egg, skins…
    public static string Prize => PlayerPrefs.GetString(PrizeKey, "");
    public static bool Bought => !string.IsNullOrEmpty(Prize);
    // приз куплен (сюда потом можно повесить доставку в логово)
    public static event Action<string> OnPrizeBought;

    // запомнить купленную вещь (аукцион или скатерть с вещами, ShopItem)
    public static void SetPrize(string prize)
    {
        PlayerPrefs.SetString(PrizeKey, prize);
        PlayerPrefs.Save();
        OnPrizeBought?.Invoke(prize);
    }

    void Awake()
    {
        // приз уже забрали в прошлом забеге — аукцион не повторяется
        if (Bought && afterPurchaseDialogue && TryGetComponent(out NpcInteract npc)) npc.dialogue = afterPurchaseDialogue;
    }

    void OnEnable()
    {
        DialogueUI.OnDialogueEnded += DialogueEnded;
        DialogueUI.OnChoiceMade += ChoiceMade;
    }

    void OnDisable()
    {
        DialogueUI.OnDialogueEnded -= DialogueEnded;
        DialogueUI.OnChoiceMade -= ChoiceMade;
    }

    void DialogueEnded(DialogueSO last)
    {
        if (!auctionDialogue || last != auctionDialogue || !NpcInteract.IsMine(gameObject)) return;
        StartCoroutine(Continue(!Bought && CoinBank.Count >= price ? buyDialogue : soldDialogue));
    }

    IEnumerator Continue(DialogueSO next)
    {
        // ждём пару кадров: окно диалога ещё снимает блокировку героини после прошлого куска
        yield return null;
        yield return null;
        // в Buy Dialogue нет вариантов ответа — выбирать нечего: лот покупается сразу (первый приз из списка),
        // иначе Кен скажет «ПРОДАНО», а монетки и приз не засчитаются
        if (next && next == buyDialogue && (buyDialogue.choices == null || buyDialogue.choices.Length == 0))
            Buy(0);
        if (next && DialogueUI.I) DialogueUI.I.Play(next);
        // аукцион прошёл — второй раз Кен его не устраивает
        if (TryGetComponent(out NpcInteract npc) && afterPurchaseDialogue) npc.dialogue = afterPurchaseDialogue;
    }

    // выбор приза: вариант ответа из Buy Dialogue
    void ChoiceMade(DialogueChoice choice)
    {
        if (!buyDialogue || buyDialogue.choices == null || Bought) return;
        int i = Array.IndexOf(buyDialogue.choices, choice);
        if (i < 0) return;
        Buy(i);
    }

    // купить лот: i — номер приза в Prize Ids
    void Buy(int i)
    {
        if (Bought || !CoinBank.Spend(price)) return;
        SetPrize(i < prizeIds.Length ? prizeIds[i] : "prize_" + i);
        if (DungeonMaster.I) DungeonMaster.I.Say("Продано! Доставка в логово — чайкой, бесплатно.");
    }
}
