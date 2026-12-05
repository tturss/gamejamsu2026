using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Книга баффов. После каждой обычной комнаты: слева три иконки на выбор —
// общий бафф, бафф для оружия класса и прибавка к характеристике. Клик по иконке — справа
// большая картинка, название и описание. «Взять» (или Enter, или второй клик по той же иконке) — бафф твой.
// Ниже слева — уже взятые баффы, по ним тоже можно кликнуть и прочитать описание.
// Если включить объект просто так (пункт «Баффы» в меню паузы) — книга показывает все открытые баффы
// (хоть раз взятые в любом забеге), со счётчиком стаков текущего забега.
public class BuffScreen : MonoBehaviour
{
    [Header("Баффы")]
    [Tooltip("Общие баффы (один из них предлагается каждый раз)")]
    public BuffSO[] generalBuffs;
    public BuffSO[] glovesBuffs;
    public BuffSO[] staffBuffs;
    public BuffSO[] swordBuffs;
    [Tooltip("Прибавки к характеристикам (+2 HP / ATK / SPD)")]
    public BuffSO[] statBuffs;
    [Tooltip("Оружие каждого класса по порядку меню выбора класса: воин, варвар, волшебник")]
    public BuffGroup[] classWeapon = { BuffGroup.Sword, BuffGroup.Gloves, BuffGroup.Staff };

    [Header("Левая страница")]
    [Tooltip("Три кнопки-иконки на выбор (картинка кнопки = иконка баффа)")]
    public Button[] offerButtons = new Button[3];
    [Tooltip("Надпись над иконками на выбор")]
    public TMP_Text offerHeader;
    [Tooltip("Надпись над взятыми баффами")]
    public TMP_Text ownedHeader;
    [Tooltip("Сюда раскладываются взятые баффы")]
    public RectTransform ownedRoot;
    [Tooltip("Образец иконки взятого баффа (с надписью-счётчиком внутри). Сам скрыт")]
    public Button ownedTemplate;
    [Tooltip("Размер клетки взятых баффов и сколько в ряд")]
    public float ownedCell = 110f;
    public int ownedPerRow = 5;
    [Tooltip("В меню паузы (без выбора) список открытых баффов поднимается на столько пикселей выше")]
    public float viewLift = 330f;

    [Header("Правая страница")]
    public Image bigIcon;
    public TMP_Text titleText;
    public TMP_Text descriptionText;
    public Button takeButton;
    [Tooltip("Кнопка «Назад»: видна, только когда книгу открыли из меню паузы")]
    public Button backButton;

    [Header("Вид")]
    [Tooltip("Насколько крупнее выбранная иконка")]
    public float selectedScale = 1.12f;
    [Tooltip("Цвет невыбранных иконок")]
    public Color dimColor = new Color(0.72f, 0.72f, 0.72f, 1f);
    [Tooltip("Небольшой случайный наклон иконок, градусы (чтобы не стояли по линейке)")]
    public float iconTilt = 4f;
    [Tooltip("Не предлагать на том же месте тот же бафф, что в прошлый раз (если есть другие)")]
    public bool avoidRepeats = true;

    // взяли бафф (для звука, подсказок и т.п.)
    public event Action<BuffSO> OnBuffTaken;

    [Header("Звук")]
    [Tooltip("Звук, когда книга открывается (перелистывание)")]
    public AudioClip openSound;
    [Range(0f, 1f)] public float openVolume = 0.7f;

    readonly List<BuffSO> offers = new List<BuffSO>();
    readonly List<BuffSO> lastOffers = new List<BuffSO>();   // что предлагали в прошлый раз
    readonly List<Button> ownedButtons = new List<Button>();
    readonly List<BuffSO> ownedBuffs = new List<BuffSO>();
    Action onDone;
    bool choosing;
    int selectedOffer = -1;
    BuffSO viewing;
    Vector2 ownedRootPos, ownedHeaderPos;
    bool basePosSaved;

    void Awake()
    {
        if (ownedTemplate) ownedTemplate.gameObject.SetActive(false);
        for (int i = 0; i < offerButtons.Length; i++)
        {
            int k = i;
            if (offerButtons[i]) offerButtons[i].onClick.AddListener(() => ClickOffer(k));
        }
        if (takeButton) takeButton.onClick.AddListener(Take);
        if (backButton) backButton.onClick.AddListener(Close);
    }

    // Открыть выбор. done — что делать после выбора
    public void Show(Action done)
    {
        onDone = done;
        RollOffers();
        if (offers.Count == 0) { done?.Invoke(); return; }   // нечего предложить
        choosing = true;
        gameObject.SetActive(true);
        Time.timeScale = 0f;
        Refresh();
        SelectOffer(0);
    }

    // Включили объект без выбора (из меню паузы) — только посмотреть взятые баффы
    void OnEnable()
    {
        UISound.Play2D(openSound, openVolume);
        if (choosing) return;
        offers.Clear();
        Refresh();
        if (ownedBuffs.Count > 0) View(ownedBuffs[0]);
        else ShowEmpty();
    }

    void OnDisable()
    {
        // закрыли посреди выбора (не должно случаться) — время не оставляем остановленным
        if (choosing) { choosing = false; Time.timeScale = 1f; }
    }

    // один общий, один для оружия класса, одна прибавка к характеристике
    // Каждый раз новый случайный набор. Если в списке есть из чего выбрать,
    // бафф из прошлого предложения не повторяется
    void RollOffers()
    {
        offers.Clear();
        AddRandom(generalBuffs);
        AddRandom(WeaponBuffs());
        AddRandom(statBuffs);
        // запомнить, что предложили сейчас — в следующий раз будет что-то другое
        lastOffers.Clear();
        lastOffers.AddRange(offers);
    }

    BuffSO[] WeaponBuffs()
    {
        int cls = ClassSelectMenu.SelectedClass;
        // оружие в руках важнее выбранного класса: баффы только для него
        var pc = PlayerCombat.I;
        if (pc && pc.Weapon && pc.classWeapons != null)
        {
            int i = System.Array.IndexOf(pc.classWeapons, pc.Weapon);
            if (i >= 0) cls = i;
        }
        var g = cls >= 0 && cls < classWeapon.Length ? classWeapon[cls] : BuffGroup.Sword;
        return g == BuffGroup.Gloves ? glovesBuffs : g == BuffGroup.Staff ? staffBuffs : swordBuffs;
    }

    void AddRandom(BuffSO[] pool)
    {
        if (pool == null) return;
        var ok = new List<BuffSO>();
        foreach (var b in pool) if (b) ok.Add(b);
        if (ok.Count == 0) return;
        // не повторять прошлое предложение, если есть другие варианты
        if (avoidRepeats)
        {
            var fresh = ok.FindAll(b => !lastOffers.Contains(b));
            if (fresh.Count > 0) ok = fresh;
        }
        offers.Add(ok[UnityEngine.Random.Range(0, ok.Count)]);
    }

    // разложить иконки на выбор и взятые баффы
    void Refresh()
    {
        for (int i = 0; i < offerButtons.Length; i++)
        {
            var b = offerButtons[i];
            if (!b) continue;
            bool on = choosing && i < offers.Count;
            b.gameObject.SetActive(on);
            if (!on) continue;
            b.image.sprite = offers[i].icon;
            b.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-iconTilt, iconTilt));
        }
        if (offerHeader) offerHeader.gameObject.SetActive(choosing);
        if (takeButton) takeButton.gameObject.SetActive(choosing);
        if (backButton) backButton.gameObject.SetActive(!choosing);
        BuildOwned();
    }

    void BuildOwned()
    {
        foreach (var b in ownedButtons) if (b) Destroy(b.gameObject);
        ownedButtons.Clear();
        ownedBuffs.Clear();
        var r = RunState.I;
        // запоминаем, где список стоит в сцене, один раз (до первого сдвига)
        if (!basePosSaved)
        {
            if (ownedRoot) ownedRootPos = ownedRoot.anchoredPosition;
            if (ownedHeader) ownedHeaderPos = ownedHeader.rectTransform.anchoredPosition;
            basePosSaved = true;
        }
        Vector2 lift = choosing ? Vector2.zero : new Vector2(0f, viewLift);
        if (choosing)
        {
            // выбор после комнаты: что уже взято в этом забеге
            if (r) foreach (var b in r.buffs) if (b && !ownedBuffs.Contains(b)) ownedBuffs.Add(b);
            if (ownedHeader) ownedHeader.text = "";
        }
        else
        {
            // меню паузы: все баффы, которые хоть раз брали
            var all = AllBuffs();
            foreach (var b in all) if (RunState.IsUnlocked(b)) ownedBuffs.Add(b);
            if (ownedHeader) ownedHeader.text = ownedBuffs.Count + " / " + all.Count;
        }
        if (ownedHeader)
        {
            ownedHeader.gameObject.SetActive(ownedBuffs.Count > 0 || !choosing);
            ownedHeader.rectTransform.anchoredPosition = ownedHeaderPos + lift;
        }
        if (!ownedTemplate || !ownedRoot) return;
        ownedRoot.anchoredPosition = ownedRootPos + lift;

        for (int i = 0; i < ownedBuffs.Count; i++)
        {
            var buff = ownedBuffs[i];
            var btn = Instantiate(ownedTemplate, ownedRoot);
            btn.gameObject.SetActive(true);
            btn.name = "Owned_" + buff.name;
            btn.image.sprite = buff.icon;
            var rt = (RectTransform)btn.transform;
            rt.anchoredPosition = new Vector2(i % ownedPerRow * ownedCell, -(i / ownedPerRow) * ownedCell);
            rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-iconTilt, iconTilt));
            int n = r ? r.Stacks(buff) : 0;
            var count = btn.GetComponentInChildren<TMP_Text>(true);
            if (count) count.text = n > 1 ? "x" + n : "";
            btn.onClick.AddListener(() => { selectedOffer = -1; View(buff); Highlight(); });
            ownedButtons.Add(btn);
        }
    }

    // все баффы из всех списков, без повторов
    List<BuffSO> AllBuffs()
    {
        var all = new List<BuffSO>();
        foreach (var pool in new[] { generalBuffs, glovesBuffs, staffBuffs, swordBuffs, statBuffs })
            if (pool != null) foreach (var b in pool) if (b && !all.Contains(b)) all.Add(b);
        return all;
    }

    void Update()
    {
        if (!choosing || offers.Count == 0) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
            SelectOffer(selectedOffer <= 0 ? offers.Count - 1 : selectedOffer - 1);
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
            SelectOffer(selectedOffer < 0 || selectedOffer >= offers.Count - 1 ? 0 : selectedOffer + 1);
        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Take();
    }

    // клик по иконке: первый — показать описание, второй по той же — взять
    void ClickOffer(int i)
    {
        if (!choosing || i >= offers.Count) return;
        if (i == selectedOffer && viewing == offers[i]) { Take(); return; }
        SelectOffer(i);
    }

    void SelectOffer(int i)
    {
        selectedOffer = Mathf.Clamp(i, 0, offers.Count - 1);
        View(offers[selectedOffer]);
        Highlight();
    }

    // выбранная иконка крупнее и ярче, остальные чуть темнее
    void Highlight()
    {
        for (int i = 0; i < offerButtons.Length; i++)
        {
            var b = offerButtons[i];
            if (!b) continue;
            bool sel = i == selectedOffer;
            b.transform.localScale = Vector3.one * (sel ? selectedScale : 1f);
            b.image.color = sel || selectedOffer < 0 ? Color.white : dimColor;
        }
        if (takeButton) takeButton.interactable = choosing && selectedOffer >= 0;
    }

    // правая страница: картинка, название, описание
    void View(BuffSO b)
    {
        viewing = b;
        if (bigIcon) { bigIcon.enabled = b && b.icon; bigIcon.sprite = b ? b.icon : null; }
        if (titleText) titleText.text = b ? TextStub.Clean(b.title) : "";
        if (descriptionText)
        {
            int n = RunState.I && b ? RunState.I.Stacks(b) : 0;
            descriptionText.text = b ? TextStub.Clean(b.description) + (n > 1 ? "\n\nx" + n : "") : "";
        }
    }

    // «Назад» в режиме просмотра: закрыть книгу и вернуться в меню паузы
    public void Close()
    {
        if (choosing) return;
        gameObject.SetActive(false);
    }

    void ShowEmpty()
    {
        viewing = null;
        if (bigIcon) bigIcon.enabled = false;
        if (titleText) titleText.text = "";
        if (descriptionText) descriptionText.text = "";
    }

    void Take()
    {
        if (!choosing || selectedOffer < 0 || selectedOffer >= offers.Count) return;
        var b = offers[selectedOffer];
        if (RunState.I) RunState.I.AddBuff(b);
        OnBuffTaken?.Invoke(b);
        choosing = false;
        gameObject.SetActive(false);
        Time.timeScale = 1f;
        var d = onDone; onDone = null;
        d?.Invoke();
    }
}
