using UnityEngine;

// Вещь на скатерти Кена (пляж): скин для помощника или яйцо.
// Висит рядом с NpcInteract: подходишь, жмёшь E — разговор зависит от копилки (CoinBank):
//   монеток хватает — Offer Dialogue, первый вариант ответа = купить;
//   не хватает — Not Enough Dialogue;
//   уже что-то купили (можно только одну вещь за всё время) — Sold Out Dialogue.
// Купленная вещь пропадает со скатерти («доставят в логово»). Что купили — AuctionNpc.Prize.
[RequireComponent(typeof(NpcInteract))]
public class ShopItem : MonoBehaviour
{
    [Tooltip("Имя вещи для сохранения: egg, skin_winter, skin_dude…")]
    public string itemId = "PLACEHOLDER";
    [Tooltip("Сколько монеток стоит")]
    public int price = CoinBank.Total;

    [Header("Разговоры")]
    [Tooltip("Монеток хватает. Первый вариант ответа — «купить», остальные — отказ")]
    public DialogueSO offerDialogue;
    [Tooltip("Монеток не хватает")]
    public DialogueSO notEnoughDialogue;
    [Tooltip("Уже купили другую вещь")]
    public DialogueSO soldOutDialogue;

    [Header("Вид")]
    [Tooltip("Что прячется после покупки (картинка/модель вещи). Пусто — весь объект")]
    public GameObject visual;
    [Tooltip("Что крутится (например, яйцо). Пусто — ничего")]
    public Transform spin;
    [Tooltip("Скорость вращения, градусов в секунду")]
    public float spinSpeed = 90f;
    [Tooltip("Насколько вещь качается вверх-вниз, метры")]
    public float bobHeight = 0.08f;

    NpcInteract npc;
    Vector3 spinStart;

    void Awake()
    {
        npc = GetComponent<NpcInteract>();
        if (spin) spinStart = spin.localPosition;
    }

    void Start()
    {
        // эту вещь уже купили в прошлый раз — на скатерти её нет
        if (AuctionNpc.Prize == itemId) Hide();
    }

    void OnEnable() => DialogueUI.OnChoiceMade += ChoiceMade;
    void OnDisable() => DialogueUI.OnChoiceMade -= ChoiceMade;

    void Update()
    {
        if (spin)
        {
            spin.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            spin.localPosition = spinStart + Vector3.up * Mathf.Sin(Time.time * 2f) * bobHeight;
        }
        // какой разговор начнётся по E — по состоянию копилки
        if (DialogueUI.IsOpen) return;
        var want = AuctionNpc.Bought ? soldOutDialogue
                 : CoinBank.Count >= price ? offerDialogue
                 : notEnoughDialogue;
        if (want) npc.dialogue = want;
    }

    void ChoiceMade(DialogueChoice choice)
    {
        if (!offerDialogue || offerDialogue.choices == null || offerDialogue.choices.Length == 0) return;
        if (choice != offerDialogue.choices[0] || NpcInteract.LastTalked != npc) return;
        if (AuctionNpc.Bought || !CoinBank.Spend(price)) return;
        AuctionNpc.SetPrize(itemId);
        if (DungeonMaster.I) DungeonMaster.I.Say("Покупка улетела в логово. Кен подмигивает ^_~");
        Hide();
    }

    void Hide()
    {
        if (visual) visual.SetActive(false);
        else gameObject.SetActive(false);
        npc.enabled = false;
    }
}
