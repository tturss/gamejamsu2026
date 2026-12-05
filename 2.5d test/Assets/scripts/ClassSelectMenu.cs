using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Меню выбора класса — раскрытая книга.
// Клик по закладке: она выдвигается, остальные задвигаются, страница переворачивается на нужный класс.
// Кнопка Confirm сохраняет класс и загружает игру.
// Перевёрнутую страницу скрипт создаёт сам — из картинок страниц, разрезанных по корешку.
public class ClassSelectMenu : MonoBehaviour
{
    // выбранный класс (0 — первый). Хранится между сценами и запусками игры.
    public const string SaveKey = "hero_class";
    public static int SelectedClass => PlayerPrefs.GetInt(SaveKey, 0);

    [Header("Книга")]
    [Tooltip("Картинка разворота книги (на неё ставится страница выбранного класса)")]
    public Image page;
    [Tooltip("Развороты классов по порядку: CLASS1, CLASS2, CLASS3")]
    public Sprite[] classPages = new Sprite[3];
    [Tooltip("Где корешок книги: доля ширины картинки слева направо")]
    [Range(0f, 1f)] public float spine = 0.537f;
    [Tooltip("Где на картинке бумага страниц (доли от 0 до 1, отсчёт от левого нижнего угла). Переворачивается только эта часть")]
    public Rect paper = new Rect(0.177f, 0.085f, 0.758f, 0.84f);

    [Header("Закладки")]
    [Tooltip("Картинки закладок по порядку классов. Pivot должен стоять на правом крае закладки (у страницы)")]
    public RectTransform[] bookmarks = new RectTransform[3];
    [Tooltip("Кнопки на закладках по порядку классов")]
    public Button[] bookmarkButtons = new Button[3];
    [Tooltip("Во сколько раз выбранная закладка длиннее обычной (выдвинута)")]
    public float bookmarkOut = 1.3f;
    [Tooltip("Во сколько раз остальные закладки короче обычной (задвинуты)")]
    public float bookmarkIn = 0.75f;
    [Tooltip("Жёсткость закладок: больше — дёргаются резче")]
    public float bookmarkStiffness = 260f;
    [Tooltip("Торможение закладок: меньше — сильнее пружинят на месте")]
    public float bookmarkDamping = 16f;
    [Tooltip("Задержка между закладками, секунды: они двигаются не все разом, а по очереди от выбранной")]
    public float bookmarkStagger = 0.06f;

    [Header("Анимация")]
    [Tooltip("Сколько секунд переворачивается страница")]
    public float flipTime = 0.5f;
    [Tooltip("Как темнеет страница, когда стоит ребром")]
    public Color flipShade = new Color(0.7f, 0.67f, 0.64f);
    [Tooltip("Насколько медленно страница отлипает в начале (1 — равномерно, больше — дольше поддевается, потом падает)")]
    [Range(1f, 3f)] public float flipPeel = 1.8f;
    [Tooltip("Насколько страница подпрыгивает, когда шлёпается на другую сторону, градусы")]
    public float flipFlutter = 9f;
    [Tooltip("Небольшой случайный перекос поднятой страницы, градусы (страница не идеально ровная)")]
    public float flipWobble = 0.8f;

    [Header("Звук")]
    [Tooltip("Звук перелистывания страницы")]
    public AudioClip flipSound;
    [Range(0f, 1f)] public float flipVolume = 0.8f;

    [Header("Кнопки")]
    public Button confirmButton;
    [Tooltip("Сцена, которая загружается после Confirm")]
    public string gameScene = "Lobby";

    int selected;
    bool flipping;
    RawImage flipper, cover;    // переворачиваемая страница и старая половина, которая лежит до конца переворота
    float[] markVel, markStart;  // скорость пружины каждой закладки и когда она начинает двигаться

    void Start()
    {
        Time.timeScale = 1f;
        selected = Mathf.Clamp(SelectedClass, 0, classPages.Length - 1);
        if (page && classPages.Length > 0) page.sprite = classPages[selected];

        for (int i = 0; i < bookmarkButtons.Length; i++)
        {
            int k = i;
            if (bookmarkButtons[i]) bookmarkButtons[i].onClick.AddListener(() => Select(k));
        }
        if (confirmButton) confirmButton.onClick.AddListener(Confirm);

        // порядок слоёв: разворот, старая половина, переворачиваемая страница, потом закладки
        flipper = MakeLayer("PageFlip");
        cover = MakeLayer("PageCover");
    }

    // слой поверх разворота, того же размера
    RawImage MakeLayer(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        var rt = (RectTransform)go.transform;
        rt.SetParent(page.transform.parent, false);
        rt.SetSiblingIndex(page.transform.GetSiblingIndex() + 1);
        var img = go.GetComponent<RawImage>();
        img.raycastTarget = false;
        go.SetActive(false);
        return img;
    }

    void Update()
    {
        // закладки дёргаются на пружинке: выбранную тянут наружу, она чуть проскакивает и встаёт,
        // остальные задвигаются следом по очереди (правый край остаётся под страницей)
        if (markVel == null || markVel.Length != bookmarks.Length)
        {
            markVel = new float[bookmarks.Length];
            markStart = new float[bookmarks.Length];
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        for (int i = 0; i < bookmarks.Length; i++)
        {
            if (!bookmarks[i] || Time.unscaledTime < markStart[i]) continue;
            var sc = bookmarks[i].localScale;
            float target = i == selected ? bookmarkOut : bookmarkIn;
            markVel[i] += (target - sc.x) * bookmarkStiffness * dt;
            markVel[i] *= Mathf.Exp(-bookmarkDamping * dt);
            sc.x += markVel[i] * dt;
            bookmarks[i].localScale = sc;
        }

        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
            Select(selected - 1);
        if (kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
            Select(selected + 1);
        if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Confirm();
    }

    public void Select(int i)
    {
        if (classPages.Length == 0) return;
        i = Mathf.Clamp(i, 0, classPages.Length - 1);
        if (i == selected || flipping) return;
        int old = selected;
        selected = i;
        // соседние закладки начинают двигаться чуть позже выбранной, дальние — ещё позже
        if (markStart != null)
            for (int b = 0; b < markStart.Length; b++)
                markStart[b] = Time.unscaledTime + Mathf.Abs(b - i) * bookmarkStagger * Random.Range(0.7f, 1.3f);
        StartCoroutine(FlipTo(old, i));
    }

    void Confirm()
    {
        if (flipping) return;
        PlayerPrefs.SetInt(SaveKey, selected);
        PlayerPrefs.Save();
        LoadingScreen.Load(gameScene);
    }

    // перевернуть страницу со старого класса на новый
    IEnumerator FlipTo(int from, int to)
    {
        flipping = true;
        UISound.Play2D(flipSound, flipVolume, Random.Range(0.94f, 1.06f));
        Texture oldTex = classPages[from].texture, newTex = classPages[to].texture;
        bool forward = to > from;   // вперёд — страница идёт справа налево

        // под низом уже новый разворот, а старая половина лежит сверху, пока её не накроет страница
        page.sprite = classPages[to];
        Place(cover, oldTex, !forward, crop: false);
        cover.color = Color.white;
        cover.gameObject.SetActive(true);

        yield return Flip(oldTex, newTex, forward, flipTime * Random.Range(0.92f, 1.08f));

        cover.gameObject.SetActive(false);
        flipping = false;
    }

    // сам переворот: страницу поддевают (медленно отлипает), она перелетает всё быстрее,
    // шлёпается на другую сторону и чуть подпрыгивает
    IEnumerator Flip(Texture front, Texture back, bool forward, float time)
    {
        RawImage img = flipper;
        img.gameObject.SetActive(true);
        var rt = img.rectTransform;
        float wobble = Random.Range(-flipWobble, flipWobble);   // у каждого переворота свой перекос
        float flutterTime = time * 0.3f;

        // шаг времени ограничен: если игра подвиснет на кадр, страница не перескочит половину переворота
        for (float t = 0f; t <= time + flutterTime; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            float angle;
            if (t < time)
                angle = Mathf.Pow(t / time, flipPeel) * Mathf.PI;     // 0 — лежит справа, π — лежит слева
            else
            {
                // после удара страница чуть приподнимается и снова ложится
                float s = (t - time) / flutterTime;
                angle = Mathf.PI - Mathf.Sin(s * Mathf.PI) * (1f - s) * flipFlutter * Mathf.Deg2Rad;
            }
            DrawPage(img, front, back, forward, angle, wobble);
            yield return null;
        }

        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        img.gameObject.SetActive(false);
    }

    // страница под углом angle (0 — лежит на старой стороне, π — на новой)
    void DrawPage(RawImage img, Texture front, Texture back, bool forward, float angle, float wobble)
    {
        var rt = img.rectTransform;
        bool secondHalf = angle > Mathf.PI * 0.5f;
        // первая половина — лицевая сторона уходит с одной стороны, вторая — оборот ложится на другую
        if (secondHalf) Place(img, back, !forward);
        else Place(img, front, forward);

        float width = Mathf.Abs(Mathf.Cos(angle));   // как видна страница сбоку
        float lift = Mathf.Sin(angle);               // насколько страница поднята
        rt.localScale = new Vector3(width, 1f + lift * 0.025f, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, wobble * lift);
        img.color = Color.Lerp(Color.white, flipShade, lift);
    }

    // показать в слое правую (right = true) или левую половину разворота tex
    // crop: только бумага страницы (для переворота), иначе вся половина картинки
    void Place(RawImage img, Texture tex, bool right, bool crop = true)
    {
        var rt = img.rectTransform;
        var full = ((RectTransform)page.transform).rect;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

        Rect area = crop ? paper : new Rect(0f, 0f, 1f, 1f);
        float l = area.xMin, r = area.xMax;
        float uw = right ? r - spine : spine - l;          // ширина половины в долях картинки
        float x = full.xMin + full.width * spine;
        float y = full.yMin + full.height * area.center.y;

        rt.pivot = new Vector2(right ? 0f : 1f, 0.5f);               // вращаемся вокруг корешка
        rt.sizeDelta = new Vector2(full.width * uw, full.height * area.height);
        rt.anchoredPosition = (Vector2)page.rectTransform.localPosition + new Vector2(x, y);
        img.texture = tex;

        if (right)
            img.uvRect = new Rect(spine, area.yMin, uw, area.height);
        else
            img.uvRect = new Rect(l, area.yMin, uw, area.height);
    }
}
