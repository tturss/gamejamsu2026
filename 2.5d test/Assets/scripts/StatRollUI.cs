using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Бросок трёх d20 при входе в комнату — с эффектом:
// время плавно замедляется, экран темнеет, кубы трясутся и мелькают числами,
// потом останавливаются по одному с «ударом» и цветом. Затем игра стоит,
// и игрок расставляет числа: клик по кубу -> клик по HP / ATK / SPD -> OK.
// RollOnce — тот же эффект с одним кубиком посередине (игра в кубик с НПС).
public class StatRollUI : MonoBehaviour
{
    public GameObject panel;
    public Button[] dieButtons = new Button[3];
    public TMP_Text[] dieLabels = new TMP_Text[3];
    public Button[] statButtons = new Button[3];      // порядок как в StatKind: Hp, Attack, Speed
    public TMP_Text[] statLabels = new TMP_Text[3];
    public Button confirmButton;
    [Tooltip("Крутящиеся модели кубиков. Пусто — по-старому мелькают цифры")]
    public DiceSpinView diceView;

    [Header("Эффект")]
    public float slowTimeScale = 0.1f;     // насколько замедляется мир, пока крутятся кубы
    public float rampTime = 0.35f;         // за сколько секунд время замедляется / возвращается
    public float spinTime = 0.9f;          // сколько крутится первый куб
    public float stopInterval = 0.35f;     // пауза между остановками кубов
    [Tooltip("Насколько темнеет экран за кубиками (0 — не темнеет, 1 — чёрный)")]
    [Range(0f, 1f)] public float panelAlpha = 0.75f;

    [Header("Цвета")]
    public Color normal = Color.white;
    public Color selectedColor = new Color(1f, 0.85f, 0.3f);
    public Color usedColor = new Color(0.45f, 0.45f, 0.45f);
    public Color natTwenty = new Color(1f, 0.8f, 0.1f);
    public Color high = new Color(0.3f, 0.9f, 0.4f);
    public Color low = new Color(1f, 0.35f, 0.35f);
    public Color mid = new Color(0.12f, 0.12f, 0.12f);
    [Tooltip("Толщина обводки числа на кубике (0 — без обводки)")]
    [Range(0f, 0.5f)] public float labelOutline = 0.25f;
    public Color labelOutlineColor = Color.black;

    [Header("Один кубик (игра в кубик с НПС)")]
    [Tooltip("Во сколько раз кубик больше, чем при броске трёх")]
    public float onceScale = 1.9f;
    [Tooltip("Где стоит кубик (0,0 — центр окна)")]
    public Vector2 oncePosition = new Vector2(0f, 40f);

    static readonly string[] statNames = { "HP", "ATK", "SPD" };

    readonly int[] dice = new int[3];
    readonly bool[] landed = new bool[3];
    readonly bool[] shown = new bool[3];      // число уже видно (кубик лёг гранью к экрану)
    readonly int[] assign = { -1, -1, -1 };   // assign[стат] = индекс кубика
    int selected = -1;
    bool busy;
    Action<int, int, int> done;
    Image panelImage;
    readonly System.Collections.Generic.List<GameObject> hiddenForOnce = new System.Collections.Generic.List<GameObject>();
    // средний кубик на время броска одного кубика увеличен и сдвинут — запоминаем, где он стоял
    bool onceMoved;
    Vector2 savedPos;
    Vector3 savedScale = Vector3.one;

    public bool IsOpen => panel && panel.activeSelf;

    void Awake()
    {
        panelImage = panel ? panel.GetComponent<Image>() : null;
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            dieButtons[i].onClick.AddListener(() => ClickDie(k));
            statButtons[i].onClick.AddListener(() => ClickStat(k));
        }
        if (diceView)
        {
            diceView.Landed += Reveal;
            // обводка, чтобы число читалось на цветной грани
            foreach (var l in dieLabels)
                if (l && labelOutline > 0f) { l.outlineWidth = labelOutline; l.outlineColor = labelOutlineColor; }
        }
        confirmButton.onClick.AddListener(Confirm);
        if (panel) panel.SetActive(false);
    }

    void OnDestroy()
    {
        if (diceView) diceView.Landed -= Reveal;
    }

    // onDone(hp, attack, speed)
    public void Show(Action<int, int, int> onDone)
    {
        // если прошлый бросок или закрытие ещё идут — обрываем их, иначе закрытие выключит новую панель
        StopAllCoroutines();
        RestoreHidden();
        done = onDone;
        selected = -1;
        for (int i = 0; i < 3; i++)
        {
            assign[i] = -1; landed[i] = false; shown[i] = false;
            dieLabels[i].text = "";
            dieLabels[i].transform.localScale = Vector3.one;
        }
        panel.SetActive(true);
        StartCoroutine(RollAll());
    }

    IEnumerator RollAll()
    {
        busy = true;
        Refresh();
        // время плавно замедляется, фон темнеет
        float startScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        for (float t = 0; t < rampTime; t += Time.unscaledDeltaTime)
        {
            float k = t / rampTime;
            Time.timeScale = Mathf.Lerp(startScale, slowTimeScale, k * k);
            SetPanelAlpha(panelAlpha * k);
            Spin(-1);
            yield return null;
        }
        Time.timeScale = slowTimeScale;
        SetPanelAlpha(panelAlpha);

        // кубы крутятся и останавливаются по одному
        float elapsed = 0f;
        int next = 0;
        while (next < 3)
        {
            Spin(-1);
            if (elapsed >= spinTime + next * stopInterval)
            {
                Land(next, UnityEngine.Random.Range(1, 21));
                next++;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return WaitShown(-1);
        yield return new WaitForSecondsRealtime(0.25f);
        Time.timeScale = 0f;                     // выбор без спешки: мир стоит
        busy = false;
        Refresh();
    }

    // Один d20 посередине: замедление, затемнение, кубик крутится и ложится с «ударом».
    // Расстановки нет — через holdTime секунд окно само закрывается и отдаёт число в onDone.
    public void RollOnce(Action<int> onDone, float holdTime = 1.2f)
    {
        StopAllCoroutines();
        RestoreHidden();
        done = null;
        selected = -1;
        for (int i = 0; i < 3; i++)
        {
            assign[i] = -1; landed[i] = i != 1; shown[i] = i != 1;   // крайние кубики не участвуют
            dieLabels[i].text = "";
            dieLabels[i].transform.localScale = Vector3.one;
        }
        panel.SetActive(true);
        // прячем всё, кроме среднего кубика и фона
        foreach (Transform child in panel.transform)
        {
            if (!child.gameObject.activeSelf) continue;
            if (child == dieButtons[1].transform || child.GetComponent<Graphic>() is Image img && img.sprite && !child.GetComponent<Button>()) continue;
            child.gameObject.SetActive(false);
            hiddenForOnce.Add(child.gameObject);
        }
        // кубик крупнее и по центру свитка
        var rt = (RectTransform)dieButtons[1].transform;
        savedPos = rt.anchoredPosition;
        savedScale = rt.localScale;
        onceMoved = true;
        rt.anchoredPosition = oncePosition;
        rt.localScale = Vector3.one * onceScale;
        StartCoroutine(RollSingle(onDone, holdTime));
    }

    IEnumerator RollSingle(Action<int> onDone, float holdTime)
    {
        busy = true;
        if (diceView) { diceView.SetSelected(1, false); diceView.Tint(1, normal); }
        dieButtons[1].image.color = diceView ? new Color(1f, 1f, 1f, 0f) : normal;
        float startScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        for (float t = 0; t < rampTime; t += Time.unscaledDeltaTime)
        {
            float k = t / rampTime;
            Time.timeScale = Mathf.Lerp(startScale, slowTimeScale, k * k);
            SetPanelAlpha(panelAlpha * k);
            Spin(1);
            yield return null;
        }
        Time.timeScale = slowTimeScale;
        SetPanelAlpha(panelAlpha);
        for (float t = 0; t < spinTime; t += Time.unscaledDeltaTime) { Spin(1); yield return null; }
        int value = UnityEngine.Random.Range(1, 21);
        Land(1, value);
        yield return WaitShown(1);
        yield return new WaitForSecondsRealtime(holdTime);
        // время возвращается, панель гаснет (как в Close, но выключаем панель в самом конце:
        // скрипт висит на панели, и её выключение обрывает корутину)
        bool pausedByOther = false;
        for (float t = 0; t < rampTime; t += Time.unscaledDeltaTime)
        {
            if (Time.timeScale == 0f) pausedByOther = true;   // время остановил другой экран — не трогаем
            float k = t / rampTime;
            if (!pausedByOther) Time.timeScale = Mathf.Lerp(slowTimeScale, 1f, k * k);
            SetPanelAlpha(panelAlpha * (1f - k));
            yield return null;
        }
        if (!pausedByOther && Time.timeScale > 0f) Time.timeScale = 1f;
        busy = false;
        RestoreHidden();
        int result = dice[1];
        panel.SetActive(false);
        onDone?.Invoke(result);
    }

    void RestoreHidden()
    {
        foreach (var g in hiddenForOnce) if (g) g.SetActive(true);
        hiddenForOnce.Clear();
        if (onceMoved)
        {
            var rt = (RectTransform)dieButtons[1].transform;
            rt.anchoredPosition = savedPos;
            rt.localScale = savedScale;
            onceMoved = false;
        }
    }

    // крутящиеся кубы: случайные числа, тряска и покачивание
    void Spin(int only)
    {
        for (int i = 0; i < 3; i++)
        {
            if (landed[i] || (only >= 0 && i != only)) continue;
            if (diceView)
            {
                // кубик кувыркается сам, число появится, когда он остановится
                dieLabels[i].text = "";
                diceView.Spin(i);
                continue;
            }
            dieLabels[i].text = UnityEngine.Random.Range(1, 21).ToString();
            dieLabels[i].color = mid;
            var tr = dieButtons[i].transform;
            tr.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(-12f, 12f));
            tr.localScale = Vector3.one * BaseScale(i) * UnityEngine.Random.Range(0.92f, 1.08f);
        }
    }

    void Land(int i, int value)
    {
        dice[i] = value;
        landed[i] = true;
        if (diceView)
        {
            // число покажет Reveal, когда кубик долетит и ляжет
            dieLabels[i].text = "";
            diceView.Land(i);
            return;
        }
        shown[i] = true;
        dieLabels[i].text = value.ToString();
        dieLabels[i].color = ValueColor(value);
        var tr = dieButtons[i].transform;
        tr.localRotation = Quaternion.identity;
        StartCoroutine(Punch(tr, value == 20 ? 1.7f : value == 1 ? 1.5f : 1.35f, BaseScale(i)));
    }

    // обычный размер кубика (средний при броске одного кубика увеличен)
    float BaseScale(int i) => onceMoved && i == 1 ? onceScale : 1f;

    // кубик лёг: показываем число с «ударом»
    void Reveal(int i)
    {
        if (i < 0 || i >= 3 || !landed[i]) return;
        shown[i] = true;
        int v = dice[i];
        dieLabels[i].text = v.ToString();
        dieLabels[i].color = ValueColor(v);
        StartCoroutine(Punch(dieLabels[i].transform, v == 20 ? 1.9f : v == 1 ? 1.7f : 1.5f));
    }

    // ждём, пока кубики покажут числа (на всякий случай не дольше 3 секунд)
    IEnumerator WaitShown(int only)
    {
        for (float t = 0; t < 3f; t += Time.unscaledDeltaTime)
        {
            bool all = true;
            for (int i = 0; i < 3; i++) if ((only < 0 || i == only) && !shown[i]) all = false;
            if (all) yield break;
            yield return null;
        }
        // кубик так и не лёг (например, его перебили) — кладём его сразу и показываем число
        for (int i = 0; i < 3; i++)
            if ((only < 0 || i == only) && !shown[i])
            {
                if (!landed[i]) { dice[i] = UnityEngine.Random.Range(1, 21); landed[i] = true; }
                if (diceView) diceView.Snap(i);
                Reveal(i);
            }
    }

    IEnumerator Punch(Transform tr, float peak, float baseScale = 1f)
    {
        for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.3f;
            tr.localScale = Vector3.one * baseScale * Mathf.Lerp(peak, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        tr.localScale = Vector3.one * baseScale;
    }

    Color ValueColor(int v) => v == 20 ? natTwenty : v >= 15 ? high : v <= 5 ? low : mid;

    void SetPanelAlpha(float a)
    {
        if (!panelImage) return;
        var c = panelImage.color; c.a = a; panelImage.color = c;
    }

    void ClickDie(int i)
    {
        if (busy) return;
        selected = selected == i ? -1 : i;
        Refresh();
    }

    void ClickStat(int s)
    {
        if (busy || selected < 0) return;
        for (int k = 0; k < 3; k++) if (assign[k] == selected) assign[k] = -1;   // кубик переезжает
        assign[s] = selected;
        selected = -1;
        Refresh();
    }

    void Confirm()
    {
        if (busy) return;
        for (int k = 0; k < 3; k++) if (assign[k] < 0) return;
        var d = done; done = null;
        d?.Invoke(dice[assign[0]], dice[assign[1]], dice[assign[2]]);
        StartCoroutine(Close());
    }

    // время плавно возвращается, панель гаснет
    IEnumerator Close()
    {
        busy = true;
        bool pausedByOther = false;
        for (float t = 0; t < rampTime; t += Time.unscaledDeltaTime)
        {
            // другой экран (книга баффов, пауза) остановил время, пока мы его разгоняли — время больше не трогаем
            if (t > 0f && Time.timeScale == 0f) pausedByOther = true;
            float k = t / rampTime;
            if (!pausedByOther) Time.timeScale = Mathf.Lerp(slowTimeScale, 1f, k * k);
            SetPanelAlpha(panelAlpha * (1f - k));
            yield return null;
        }
        if (!pausedByOther && Time.timeScale > 0f) Time.timeScale = 1f;
        busy = false;
        panel.SetActive(false);
    }

    void Refresh()
    {
        for (int i = 0; i < 3; i++)
        {
            if (landed[i] && shown[i]) dieLabels[i].text = dice[i].ToString();
            bool used = Array.IndexOf(assign, i) >= 0;
            Color c = i == selected ? selectedColor : used ? usedColor : normal;
            if (diceView)
            {
                // выбранный кубик красится в жёлтый (цвет в Dice Spin View), использованный темнеет
                diceView.SetSelected(i, i == selected);
                diceView.Tint(i, used && i != selected ? usedColor : normal);
                dieButtons[i].image.color = new Color(1f, 1f, 1f, 0f);
            }
            else dieButtons[i].image.color = c;
        }
        bool all = true;
        for (int s = 0; s < 3; s++)
        {
            int bonus = PlayerStats.I ? PlayerStats.I.Bonus((StatKind)s) : 0;
            string val = assign[s] < 0 ? "—" : dice[assign[s]] + (bonus > 0 ? " +" + bonus : "");
            statLabels[s].text = statNames[s] + "\n" + val;
            if (assign[s] < 0) all = false;
        }
        confirmButton.interactable = all && !busy;
    }
}
