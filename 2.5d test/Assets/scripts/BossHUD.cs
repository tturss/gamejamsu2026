using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Полоска босса вверху справа: портрет, имя, здоровье полоской (без чисел), характеристики (ATK и SPD) —
// как у героини слева. Видна только во время боя с боссом.
// Боссы комнат появляются сами (EncounterRoom: имя, портрет, ATK и SPD для показа).
// Другие боссы (брат) вызывают ShowBoss и Hide сами.
public class BossHUD : MonoBehaviour
{
    public static BossHUD I;

    [Tooltip("Весь блок босса (прячется вне боя)")]
    public GameObject root;
    public HealthBarUI bar;
    public TMP_Text nameText;
    [Tooltip("Текст «HP : 100» — больше не показывается (прячется сам), можно оставить пустым")]
    public TMP_Text hpText;
    [Tooltip("«ATK : 2     SPD : 5» под полоской (можно оставить пустым)")]
    public TMP_Text statsText;
    public Image portrait;

    Health boss;
    Func<string> stats;

    void Awake()
    {
        I = this;
        if (root) root.SetActive(false);
    }

    void OnEnable()
    {
        EncounterRoom.OnBossSpawned += Show;
        EncounterRoom.OnRoomCleared += Cleared;
    }

    void OnDisable()
    {
        EncounterRoom.OnBossSpawned -= Show;
        EncounterRoom.OnRoomCleared -= Cleared;
    }

    void Show(EncounterRoom room, Health h)
    {
        float atk = room.bossAttack, spd = room.bossSpeed;
        ShowBoss(h, room.bossName, room.bossPortrait, () => Stats(atk, spd));
    }

    // Показать полоску любого босса. statsSource — строка характеристик (может быть null)
    public void ShowBoss(Health h, string bossName, Sprite bossPortrait, Func<string> statsSource)
    {
        boss = h;
        stats = statsSource;
        if (nameText) nameText.text = TextStub.Clean(bossName);
        if (portrait)
        {
            portrait.sprite = bossPortrait;
            portrait.enabled = bossPortrait;
        }
        if (bar) bar.SetTarget(h);
        if (root) root.SetActive(true);
    }

    public void Hide()
    {
        boss = null;
        stats = null;
        if (root) root.SetActive(false);
    }

    void Cleared(EncounterRoom room)
    {
        if (room.isBoss) Hide();
    }

    // «ATK : 2     SPD : 5» — как у героини. Ноль — не показывать
    public static string Stats(float atk, float spd)
    {
        string s = "";
        if (atk > 0f) s += "ATK : " + atk.ToString("0.#");
        if (spd > 0f) s += (s.Length > 0 ? "     " : "") + "SPD : " + spd.ToString("0.#");
        return s;
    }

    void Update()
    {
        // здоровье босса — только полоской, без чисел
        if (hpText && hpText.gameObject.activeSelf) hpText.gameObject.SetActive(false);
        if (statsText) statsText.text = boss && stats != null ? stats() : "";
    }
}
