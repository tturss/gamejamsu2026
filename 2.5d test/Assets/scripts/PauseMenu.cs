using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Меню паузы: Tab (поле Open Key) -> игра замирает, камера наезжает на голову героя, вспышка,
// справа выезжает героиня, пункты меню стоят столбиком слева (или дугой — галочка Arc Layout).
// Рука с посохом поворачивается к выбранному пункту.
// Выбор: W/S, A/D, стрелки или колесо мыши; Enter/Space или клик по выбранному пункту.
// Закрыть: та же клавиша или Esc.
// Вся графика — обычные Image: замени Source Image на свои картинки.
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu I;
    public static bool IsOpen => I && I.state != State.Closed;

    [Tooltip("Клавиша, которая открывает и закрывает меню")]
    public Key openKey = Key.Tab;

    [Header("Пункты меню (порядок = порядок на дуге слева направо)")]
    public List<PauseMenuItem> items = new List<PauseMenuItem>
    {
        new PauseMenuItem { label = "CONTINUE", action = MenuAction.Continue },
        new PauseMenuItem { label = "SETTINGS", action = MenuAction.Settings },
        new PauseMenuItem { label = "RESTART",  action = MenuAction.Restart },
        new PauseMenuItem { label = "QUIT",     action = MenuAction.Quit },
    };

    [Header("Объекты UI")]
    [Tooltip("Корень меню (на нём CanvasGroup). Выключен, пока меню закрыто")]
    public CanvasGroup menuGroup;
    [Tooltip("Белая картинка на весь экран для вспышки (можно оставить пустым)")]
    public Image flash;
    [Tooltip("Героиня (объект со слоями картинок). Выезжает справа при открытии")]
    public RectTransform portrait;
    [Tooltip("Точка, вокруг которой стоят пункты (центр столбика или центр дуги)")]
    public RectTransform itemsRoot;
    [Tooltip("Образец надписи пункта; копируется для каждого пункта, сам скрыт")]
    public TMP_Text itemTemplate;

    [Header("Баффы (панель)")]
    [Tooltip("Панель баффов — открывается пунктом с действием Buffs (можно оставить пустым)")]
    public GameObject buffsPanel;

    [Header("Настройки (панель)")]
    public GameObject settingsPanel;
    public Slider volumeSlider;        // громкость 0..1
    public Slider sensitivitySlider;   // чувствительность мыши

    [Header("Наезд камеры")]
    [Tooltip("Спрайт героя, на голову которого наезжает камера (пусто = найдётся сам)")]
    public SpriteRenderer focus;
    [Tooltip("Где голова: доля высоты спрайта от низа (0.8 = почти макушка)")]
    [Range(0f, 1f)] public float headHeight = 0.8f;
    [Tooltip("На каком расстоянии от головы останавливается камера, метры")]
    public float zoomDistance = 0.6f;
    public float zoomFov = 35f;
    public float zoomInTime = 0.45f;
    public float zoomOutTime = 0.35f;
    public float flashTime = 0.35f;

    [Header("Столбик пунктов")]
    [Tooltip("Галочка — пункты стоят дугой (старый вариант), без галочки — столбиком")]
    public bool arcLayout = false;
    [Tooltip("Расстояние между пунктами по вертикали, пиксели")]
    public float listSpacing = 110f;
    [Tooltip("Насколько выбранный пункт выдвигается вправо, пиксели")]
    public float selectedShift = 40f;
    [Tooltip("Диагональ: на сколько пикселей каждый следующий пункт стоит правее предыдущего")]
    public float listSlant = 55f;
    [Tooltip("Изгиб столбика: средние пункты стоят ближе к героине, крайние отходят влево, пиксели")]
    public float listCurve = 40f;
    [Tooltip("Наклон пунктов: каждый смотрит острым концом на посох, градусы на один шаг от середины")]
    public float listTilt = 4f;
    [Tooltip("Насколько выбранный пункт покачивается, градусы (0 — не качается)")]
    public float selectedSway = 1.5f;
    [Tooltip("Высота кнопки-картинки, пиксели (ширина считается по картинке)")]
    public float buttonHeight = 120f;
    [Tooltip("Цвет невыбранной кнопки-картинки (выбранная — обычного цвета)")]
    public Color buttonNormalColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("Посох")]
    [Tooltip("Слой с рукой и посохом. Pivot этого объекта должен стоять у плеча — вокруг него рука поворачивается")]
    public RectTransform staff;
    [Tooltip("Где на картинке руки навершие посоха (доли от 0 до 1, отсчёт от левого нижнего угла)")]
    public Vector2 staffTip = new Vector2(0.42f, 0.65f);
    [Tooltip("На сколько градусов рука может повернуться от нарисованного положения")]
    public float staffMaxAngle = 30f;
    [Tooltip("Насколько быстро рука поворачивается к пункту")]
    public float staffSmooth = 10f;
    [Tooltip("Круг за героиней: поворачивается вместе с рукой (можно оставить пустым)")]
    public RectTransform circle;
    [Tooltip("Во сколько раз круг поворачивается сильнее руки (минус — в другую сторону)")]
    public float circleTurn = 4f;

    [Header("Дуга пунктов")]
    public float arcRadius = 330f;
    [Tooltip("Минимальный угол между соседними пунктами, градусы")]
    public float arcSpacing = 22f;
    [Tooltip("Расстояние между краями соседних надписей вдоль дуги, пиксели (длинные слова раздвигаются сами)")]
    public float arcGap = 40f;
    public float selectedScale = 1.3f;
    public Color normalColor = new Color(1f, 1f, 1f, 0.6f);
    public Color selectedColor = Color.white;
    [Tooltip("Насколько быстро дуга докручивается до выбранного пункта")]
    public float arcSmooth = 12f;
    [Tooltip("Насколько героиня выезжает справа при появлении, пиксели")]
    public float portraitSlide = 80f;

    enum State { Closed, Opening, Open, Closing }
    State state = State.Closed;

    readonly List<Graphic> labels = new List<Graphic>();   // надписи (TMP_Text) или кнопки-картинки (Image)
    int selected;
    float selectedSmooth;
    float prevTimeScale = 1f;
    float[] arcScale, arcPos;
    Vector2 portraitHome;

    Camera cam;
    readonly List<Behaviour> brains = new List<Behaviour>();
    Vector3 camPos; Quaternion camRot; float camFov;

    void Awake()
    {
        I = this;
        // корень меню всегда на весь экран (если его случайно сдвинули в окне Scene)
        if (menuGroup)
        {
            var r = (RectTransform)menuGroup.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }
        if (portrait) portraitHome = portrait.anchoredPosition;
        if (itemTemplate) itemTemplate.gameObject.SetActive(false);
        BuildItems();
        HideAll();
    }

    void Start()
    {
        // загружаем сохранённые настройки
        float vol = PlayerPrefs.GetFloat("opt_volume", 1f);
        AudioListener.volume = vol;
        var pc = FindAnyObjectByType<PlayerController>();
        if (pc && PlayerPrefs.HasKey("opt_sens")) pc.mouseSensitivity = PlayerPrefs.GetFloat("opt_sens");

        if (volumeSlider)
        {
            volumeSlider.minValue = 0f; volumeSlider.maxValue = 1f;
            volumeSlider.SetValueWithoutNotify(vol);
            volumeSlider.onValueChanged.AddListener(v => { AudioListener.volume = v; PlayerPrefs.SetFloat("opt_volume", v); });
        }
        if (sensitivitySlider)
        {
            sensitivitySlider.minValue = 0.02f; sensitivitySlider.maxValue = 0.5f;
            if (pc) sensitivitySlider.SetValueWithoutNotify(pc.mouseSensitivity);
            sensitivitySlider.onValueChanged.AddListener(v =>
            {
                var p = FindAnyObjectByType<PlayerController>();
                if (p) p.mouseSensitivity = v;
                PlayerPrefs.SetFloat("opt_sens", v);
            });
        }
    }

    // Создаём пункты: с картинкой — кнопка-картинка, без картинки — надпись из образца
    void BuildItems()
    {
        if (!itemsRoot) return;
        for (int i = 0; i < items.Count; i++)
        {
            Graphic t;
            if (items[i].sprite)
            {
                var go = new GameObject("Item_" + items[i].label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(itemsRoot, false);
                var img = go.GetComponent<Image>();
                img.sprite = items[i].sprite;
                var r = items[i].sprite.rect;
                img.rectTransform.sizeDelta = new Vector2(buttonHeight * r.width / r.height, buttonHeight);
                t = img;
            }
            else
            {
                if (!itemTemplate) continue;
                var tx = Instantiate(itemTemplate, itemsRoot);
                tx.gameObject.SetActive(true);
                tx.name = "Item_" + items[i].label;
                tx.text = items[i].label;
                if (!arcLayout) tx.alignment = TextAlignmentOptions.Left;   // в столбике надписи выровнены по левому краю
                t = tx;
            }
            if (!arcLayout) t.rectTransform.pivot = new Vector2(0f, 0.5f);
            int index = i;
            // клик: по невыбранному пункту — выбрать, по выбранному — выполнить
            var btn = t.GetComponent<Button>();
            if (!btn) btn = t.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { if (index == selected) Activate(); else Select(index); });
            labels.Add(t);
        }
    }

    void HideAll()
    {
        if (menuGroup) { menuGroup.alpha = 0f; menuGroup.gameObject.SetActive(false); }
        if (flash) { SetAlpha(flash, 0f); flash.gameObject.SetActive(false); }
        if (settingsPanel) settingsPanel.SetActive(false);
        if (buffsPanel) buffsPanel.SetActive(false);
    }

    bool CanOpen()
    {
        if (Time.timeScale <= 0f) return false;                              // уже открыт другой экран
        if (PlayerCombat.I && PlayerCombat.I.Locked) return false;          // кубы / улучшения
        if (RunManager.I && RunManager.I.IsOver) return false;
        if (PlayerStats.I && PlayerStats.I.GetComponent<Health>().IsDead) return false;
        return true;
    }

    void Update()
    {
        var kb = Keyboard.current; var mouse = Mouse.current;
        bool toggle = kb != null && openKey != Key.None && kb[openKey].wasPressedThisFrame;
        bool esc = toggle || (kb != null && kb.escapeKey.wasPressedThisFrame);   // закрывать можно и Esc

        if (state == State.Closed)
        {
            if (toggle && CanOpen()) StartCoroutine(OpenRoutine());
            return;
        }
        if (state != State.Open) return;

        if (esc)
        {
            if (settingsPanel && settingsPanel.activeSelf) settingsPanel.SetActive(false);
            else if (buffsPanel && buffsPanel.activeSelf) buffsPanel.SetActive(false);
            else StartCoroutine(CloseRoutine());
            return;
        }
        if (settingsPanel && settingsPanel.activeSelf) return;
        if (buffsPanel && buffsPanel.activeSelf) return;   // пока открыты настройки, дуга не крутится

        if (kb != null)
        {
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ||
                kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ||
                kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);
            if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Activate();
        }
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.1f) Select(selected - 1);
            else if (scroll < -0.1f) Select(selected + 1);
        }
    }

    void LateUpdate()
    {
        if (state == State.Closed) return;
        Layout(Time.unscaledDeltaTime);
    }

    void Select(int i)
    {
        if (items.Count == 0) return;
        selected = Mathf.Clamp(i, 0, items.Count - 1);
    }

    void Layout(float dt)
    {
        selectedSmooth = Mathf.Lerp(selectedSmooth, selected, 1f - Mathf.Exp(-arcSmooth * dt));
        if (arcLayout) LayoutArc(); else LayoutList();
        AimStaff(dt);
    }

    // Столбик слева лесенкой: каждый следующий пункт правее (List Slant), можно добавить дугу (List Curve)
    // и общий наклон к посоху (List Tilt). У каждого пункта есть свой ручной сдвиг и наклон (Offset, Tilt в Items).
    // Выбранный крупнее, ярче и выдвинут вправо.
    void LayoutList()
    {
        int n = labels.Count;
        float sway = Mathf.Sin(Time.unscaledTime * 2.5f) * selectedSway;
        for (int i = 0; i < n; i++)
        {
            float k = Mathf.Clamp01(1f - Mathf.Abs(i - selectedSmooth));  // 1 у выбранного
            float d = (n - 1) * 0.5f - i;                                 // шаг от середины: сверху плюс, снизу минус
            var rt = labels[i].rectTransform;
            Vector2 nudge = i < items.Count ? items[i].offset : Vector2.zero;
            float tilt = i < items.Count ? items[i].tilt : 0f;
            rt.anchoredPosition = new Vector2(selectedShift * k + listSlant * i - listCurve * d * d, d * listSpacing) + nudge;
            rt.localRotation = Quaternion.Euler(0f, 0f, -d * listTilt + tilt + sway * k);
            rt.localScale = Vector3.one * Mathf.Lerp(1f, selectedScale, k);
            labels[i].color = ItemColor(i, k);
        }
    }

    // цвет пункта: k = 1 у выбранного
    Color ItemColor(int i, float k)
    {
        return Color.Lerp(labels[i] is TMP_Text ? normalColor : buttonNormalColor, selectedColor, k);
    }

    float ItemWidth(int i)
    {
        return labels[i] is TMP_Text tx ? tx.preferredWidth : labels[i].rectTransform.rect.width;
    }

    // рука с посохом плавно поворачивается к правому краю выбранного пункта
    void AimStaff(float dt)
    {
        if (!staff || labels.Count == 0 || !staff.parent) return;
        var target = labels[Mathf.Clamp(selected, 0, labels.Count - 1)].rectTransform;
        var tr = target.rect;
        Vector3 world = target.TransformPoint(new Vector3(tr.xMax, tr.center.y, 0f));
        Vector2 to = (Vector2)(staff.parent.InverseTransformPoint(world) - staff.localPosition);

        var sr = staff.rect;
        Vector2 tip = new Vector2((staffTip.x - staff.pivot.x) * sr.width, (staffTip.y - staff.pivot.y) * sr.height);
        float rest = Mathf.Atan2(tip.y, tip.x) * Mathf.Rad2Deg;
        float want = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
        float angle = Mathf.Clamp(Mathf.DeltaAngle(rest, want), -staffMaxAngle, staffMaxAngle);

        float cur = Mathf.DeltaAngle(0f, staff.localEulerAngles.z);
        cur = Mathf.Lerp(cur, angle, 1f - Mathf.Exp(-staffSmooth * dt));
        staff.localRotation = Quaternion.Euler(0f, 0f, cur);
        if (circle) circle.localRotation = Quaternion.Euler(0f, 0f, cur * circleTurn);
    }

    // Расставляем пункты по дуге: выбранный — сверху по центру
    void LayoutArc()
    {
        int n = labels.Count;
        if (n == 0) return;
        // масштаб каждой надписи (выбранная крупнее)
        if (arcScale == null || arcScale.Length != n) { arcScale = new float[n]; arcPos = new float[n]; }
        for (int i = 0; i < n; i++)
            arcScale[i] = Mathf.Lerp(1f, selectedScale, Mathf.Clamp01(1f - Mathf.Abs(i - selectedSmooth)));
        // место каждой надписи на дуге в градусах: соседние не налезают друг на друга
        arcPos[0] = 0f;
        for (int i = 1; i < n; i++)
        {
            float half = (ItemWidth(i - 1) * arcScale[i - 1] + ItemWidth(i) * arcScale[i]) * 0.5f;
            float step = Mathf.Rad2Deg * (half + arcGap) / Mathf.Max(1f, arcRadius);
            arcPos[i] = arcPos[i - 1] + Mathf.Max(arcSpacing, step);
        }
        // выбранный пункт (с плавным переходом) — сверху по центру
        int a = Mathf.Clamp(Mathf.FloorToInt(selectedSmooth), 0, n - 1), b = Mathf.Min(a + 1, n - 1);
        float center = Mathf.Lerp(arcPos[a], arcPos[b], selectedSmooth - a);
        for (int i = 0; i < n; i++)
        {
            float angle = 90f - (arcPos[i] - center);
            float rad = angle * Mathf.Deg2Rad;
            var rt = labels[i].rectTransform;
            rt.anchoredPosition = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * arcRadius;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);   // буквы идут вдоль дуги
            float k = Mathf.Clamp01(1f - Mathf.Abs(i - selectedSmooth));  // 1 у выбранного
            rt.localScale = Vector3.one * arcScale[i];
            labels[i].color = ItemColor(i, k);
        }
    }

    void Activate()
    {
        if (items.Count == 0) return;
        switch (items[selected].action)
        {
            case MenuAction.Continue: StartCoroutine(CloseRoutine()); break;
            case MenuAction.Settings: if (settingsPanel) settingsPanel.SetActive(true); break;
            case MenuAction.Buffs: if (buffsPanel) buffsPanel.SetActive(true); break;
            case MenuAction.Restart:
                Time.timeScale = 1f;
                CameraCloseFade.ForceOpaque = false;
                LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
                break;
            case MenuAction.Quit:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }

    // Открыть / закрыть меню из кода или с кнопки
    public void Open() { if (state == State.Closed && CanOpen()) StartCoroutine(OpenRoutine()); }
    public void Close() { if (state == State.Open) StartCoroutine(CloseRoutine()); }

    // Кнопка "назад" на панели настроек
    public void CloseSettings() { if (settingsPanel) settingsPanel.SetActive(false); }

    IEnumerator OpenRoutine()
    {
        state = State.Opening;
        prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;                       // мир замирает
        CameraCloseFade.ForceOpaque = true;
        selected = 0; selectedSmooth = 0f;

        // камера: забираем управление у Cinemachine на время меню
        cam = Camera.main;
        if (!focus && PlayerStats.I) focus = PlayerStats.I.GetComponentInChildren<SpriteRenderer>();
        if (cam)
        {
            brains.Clear();
            foreach (var b in cam.GetComponents<Behaviour>())
                if (b.enabled && b.GetType().Name == "CinemachineBrain") { b.enabled = false; brains.Add(b); }
            camPos = cam.transform.position; camRot = cam.transform.rotation; camFov = cam.fieldOfView;

            Vector3 head = HeadPoint();
            Vector3 dir = (head - camPos).normalized;
            Vector3 toPos = head - dir * zoomDistance;
            Quaternion toRot = Quaternion.LookRotation(dir);

            // наезд с ускорением (медленно в начале, резко в конце)
            for (float t = 0f; t < zoomInTime; t += Time.unscaledDeltaTime)
            {
                float k = t / zoomInTime; k = k * k * k;
                cam.transform.SetPositionAndRotation(Vector3.Lerp(camPos, toPos, k), Quaternion.Slerp(camRot, toRot, k));
                cam.fieldOfView = Mathf.Lerp(camFov, zoomFov, k);
                yield return null;
            }
            cam.transform.SetPositionAndRotation(toPos, toRot);
            cam.fieldOfView = zoomFov;
        }

        // вспышка и появление меню
        if (menuGroup) { menuGroup.gameObject.SetActive(true); menuGroup.alpha = 1f; }
        if (flash) flash.gameObject.SetActive(true);
        Layout(100f);
        for (float t = 0f; t < flashTime; t += Time.unscaledDeltaTime)
        {
            float k = t / flashTime;
            if (flash) SetAlpha(flash, 1f - k);
            if (portrait)
            {
                float e = 1f - (1f - k) * (1f - k);   // плавное торможение
                portrait.anchoredPosition = portraitHome + Vector2.right * portraitSlide * (1f - e);
            }
            yield return null;
        }
        if (flash) { SetAlpha(flash, 0f); flash.gameObject.SetActive(false); }
        if (portrait) portrait.anchoredPosition = portraitHome;
        state = State.Open;
    }

    IEnumerator CloseRoutine()
    {
        state = State.Closing;
        if (settingsPanel) settingsPanel.SetActive(false);
        if (buffsPanel) buffsPanel.SetActive(false);

        // меню гаснет
        const float fade = 0.15f;
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            if (menuGroup) menuGroup.alpha = 1f - t / fade;
            yield return null;
        }
        if (menuGroup) { menuGroup.alpha = 0f; menuGroup.gameObject.SetActive(false); }

        // камера отъезжает обратно
        if (cam)
        {
            Vector3 fromPos = cam.transform.position; Quaternion fromRot = cam.transform.rotation; float fromFov = cam.fieldOfView;
            for (float t = 0f; t < zoomOutTime; t += Time.unscaledDeltaTime)
            {
                float k = t / zoomOutTime; k = 1f - (1f - k) * (1f - k);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, camPos, k), Quaternion.Slerp(fromRot, camRot, k));
                cam.fieldOfView = Mathf.Lerp(fromFov, camFov, k);
                yield return null;
            }
            cam.transform.SetPositionAndRotation(camPos, camRot);
            cam.fieldOfView = camFov;
            foreach (var b in brains) if (b) b.enabled = true;
            brains.Clear();
        }

        CameraCloseFade.ForceOpaque = false;
        // если меню открыли во время замирания от удара (timeScale 0.05), возвращаем обычную скорость,
        // иначе игра так и осталась бы замедленной
        Time.timeScale = prevTimeScale >= 0.1f ? prevTimeScale : 1f;
        var pc = FindAnyObjectByType<PlayerController>();
        if (pc) pc.RelockCursor();
        state = State.Closed;
    }

    Vector3 HeadPoint()
    {
        if (focus)
        {
            var b = focus.bounds;
            return new Vector3(b.center.x, b.min.y + b.size.y * headHeight, b.center.z);
        }
        return PlayerStats.I ? PlayerStats.I.transform.position + Vector3.up * 1.5f : Vector3.zero;
    }

    static void SetAlpha(Graphic g, float a) { var c = g.color; c.a = a; g.color = c; }

    void OnDestroy()
    {
        if (I == this) { I = null; CameraCloseFade.ForceOpaque = false; }
    }
}
