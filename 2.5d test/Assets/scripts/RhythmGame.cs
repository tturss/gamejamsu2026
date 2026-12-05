using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Ритм-игра с бардом: вверху две строки стрелок (слева — бард, справа — героиня),
// снизу вверх едут стрелки, их нужно «поймать» в момент, когда они совпадают с верхними.
// Музыка — трек босса джунглей. В нём главный лейтмотив звучит два раза подряд:
// первый раз его «поёт» бард (его стрелки нажимаются сами), второй раз — играет героиня.
// Клавиши: стрелки или WASD (← A, ↓ S, ↑ W, → D). Длинные стрелки нужно держать. Esc — сдаться.
// Экран строится кодом, отдельный Canvas не нужен. Компонент вешается на любой объект в сцене.
public class RhythmGame : MonoBehaviour
{
    public static RhythmGame I;
    public static bool IsPlaying => I && I.playing;
    // Игра закончилась: бард, победа, точность 0..1. Награду можно повесить сюда
    public static event Action<RhythmNpc, bool, float> OnFinished;

    [Header("Музыка")]
    [Tooltip("Трек (music/jungle boss.wav)")]
    public AudioClip song;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("Темп трека, ударов в минуту")]
    public float bpm = 150f;
    [Tooltip("Где в треке первая доля, секунды")]
    public float firstBeat = 0.048f;
    [Tooltip("С какой секунды трека начинать (0 = с самого начала, лейтмотив начнётся на 19.2 с)")]
    public float musicStartTime = 12.8f;
    [Tooltip("Доля, на которой лейтмотив звучит первый раз (партия барда). 48 = 19.2 с")]
    public float npcStartBeat = 48f;
    [Tooltip("Доля, на которой лейтмотив звучит второй раз (партия героини). 64 = 25.6 с")]
    public float playerStartBeat = 64f;
    [Tooltip("Если стрелки приходят раньше звука — увеличь (секунды, например 0.05)")]
    public float audioOffset = 0f;

    [Header("Ноты: «доля  стрелка  [удержание]», доли от начала лейтмотива, стрелки L D U R")]
    [TextArea(6, 20)] public string npcChart = DefaultNpcChart;
    [TextArea(6, 20)] public string playerChart = DefaultPlayerChart;

    [Header("Картинки")]
    [Tooltip("Стрелки по порядку: влево, вниз, вверх, вправо (arts/ui/fridaynightfunkin: 0310, 0309, 0311, 0312)")]
    public Sprite[] arrows = new Sprite[4];
    [Tooltip("Цвета дорожек (для хвостов длинных стрелок): влево, вниз, вверх, вправо")]
    public Color[] laneColors =
    {
        new Color(0.71f, 0.80f, 0.50f), new Color(0.80f, 0.49f, 0.73f),
        new Color(0.49f, 0.79f, 0.56f), new Color(0.49f, 0.79f, 0.77f),
    };
    [Tooltip("Шрифт надписей (если вместо русских букв квадраты — перетащи сюда шрифт из диалогов)")]
    public TMP_FontAsset font;

    [Header("Экран (в пикселях при 1920×1080)")]
    public float arrowSize = 190f;
    public float laneSpacing = 125f;
    [Tooltip("Расстояние от верха экрана до верхних стрелок")]
    public float strumY = 150f;
    [Tooltip("Расстояние от центра экрана до середины каждой половины")]
    public float sideOffset = 450f;
    [Tooltip("Скорость стрелок, пикселей в секунду")]
    public float scrollSpeed = 750f;
    [Range(0f, 1f), Tooltip("Затемнение экрана во время игры")]
    public float dim = 0.35f;

    [Header("Оценка")]
    [Tooltip("Окна попадания, секунды: «Отлично», «Хорошо», «Плохо»")]
    public float perfectWindow = 0.07f;
    public float goodWindow = 0.14f;
    public float badWindow = 0.22f;
    [Range(0f, 1f), Tooltip("Победа, если точность не меньше этого")]
    public float winAccuracy = 0.5f;
    [Tooltip("Сколько секунд показывать результат")]
    public float resultTime = 2.5f;

    // Лейтмотив по нотам (E5 D5 E5 B4 G4 A4 E4 G4 F#4 A4 C5 …): высокие — вверх, низкие — влево/вниз
    const string DefaultNpcChart =
        "0 U 1.25\n1.5 R\n1.75 U\n2 L\n3.5 D\n3.75 R\n4 L\n6 D\n6.25 L\n7 R\n8 U 3.5\n12 L 3.5";
    // партия героини попроще: без быстрых двойных стрелок
    const string DefaultPlayerChart =
        "0 U 1.25\n2 L\n3.5 D\n4 L\n6 D\n7 R\n8 U 3.5\n12 R 1.5\n14 D 1.5";

    // одна стрелка
    class Note
    {
        public int side, lane;           // side: 0 — бард, 1 — героиня
        public float time, end;          // секунды трека; end > time — длинная
        public bool Hold => end > time;
        public bool done, holding, dropped;
        public RectTransform head, tail;
        public Image headImg, tailImg;
    }

    readonly List<Note> notes = new List<Note>();
    readonly RectTransform[,] receptors = new RectTransform[2, 4];
    readonly Image[,] receptorImgs = new Image[2, 4];
    readonly float[,] flashUntil = new float[2, 4];
    readonly Note[] npcHolding = new Note[4];

    AudioSource source;
    GameObject canvasGo;
    RectTransform root;
    TMP_Text infoText, judgeText, comboText;
    float judgeShownAt = -10f;
    RhythmNpc npc;
    bool playing, aborted;
    float songTime;
    float points, maxPoints;
    int combo;
    bool lockedByUs;
    readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    float BeatLen => 60f / Mathf.Max(1f, bpm);
    float BeatToTime(float beat) => firstBeat + beat * BeatLen;
    float T => songTime - audioOffset;     // время для нот (с поправкой на задержку звука)

    void Awake()
    {
        I = this;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        HideOtherUI(false);
    }

    // Начать игру с бардом
    public void Begin(RhythmNpc who)
    {
        if (playing) return;
        if (!song) { Debug.LogWarning("RhythmGame: не задан трек (поле Song)."); return; }
        npc = who;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        playing = true; aborted = false;
        points = maxPoints = 0f; combo = 0;
        if (PlayerCombat.I && !PlayerCombat.I.Locked) { PlayerCombat.I.Locked = true; lockedByUs = true; }
        if (MusicManager.I) MusicManager.I.Play(null);   // музыка лобби затихает

        HideOtherUI(true);
        BuildUI();
        notes.Clear();
        Parse(npcChart, 0, npcStartBeat);
        Parse(playerChart, 1, playerStartBeat);
        foreach (var n in notes) CreateNoteVisual(n);
        float lastEnd = 0f;
        foreach (var n in notes) lastEnd = Mathf.Max(lastEnd, n.end);

        source.clip = song;
        source.volume = volume;
        float startAt = Mathf.Clamp(musicStartTime, 0f, song.length - 0.1f);
        source.time = startAt;
        source.Play();
        source.time = startAt;                    // ещё раз после Play — так надёжнее
        songTime = startAt;

        while (!aborted && T < lastEnd + 1f)
        {
            UpdateSongTime();
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { aborted = true; break; }
            NpcAutoPlay();
            PlayerInput();
            CheckMisses();
            Draw();
            yield return null;
        }

        // итог
        float acc = maxPoints > 0f ? points / maxPoints : 0f;
        bool won = !aborted && acc >= winAccuracy;
        foreach (var n in notes) { if (n.head) n.head.gameObject.SetActive(false); if (n.tail) n.tail.gameObject.SetActive(false); }
        if (judgeText) judgeText.text = "";
        if (comboText) comboText.text = "";
        // итог без надписей: победу или проигрыш скажет разговор с Бардом

        // музыка плавно затихает
        float v0 = source.volume;
        for (float t = 0f; t < resultTime; t += Time.unscaledDeltaTime)
        {
            source.volume = v0 * Mathf.Clamp01(1f - t / 1f);
            yield return null;
        }
        source.Stop();
        if (canvasGo) Destroy(canvasGo);
        HideOtherUI(false);
        if (MusicManager.I) MusicManager.I.Play(MusicManager.I.lobbyMusic);
        if (lockedByUs && PlayerCombat.I) PlayerCombat.I.Locked = false;
        lockedByUs = false;
        playing = false;
        OnFinished?.Invoke(npc, won, acc);
    }

    // время трека: идём по реальному времени, сверяемся со звуком (он обновляется рывками)
    void UpdateSongTime()
    {
        songTime += Time.unscaledDeltaTime;
        if (source.isPlaying && Mathf.Abs(source.time - songTime) > 0.06f) songTime = source.time;
    }

    // ---------- Ноты ----------

    void Parse(string chart, int side, float startBeat)
    {
        if (string.IsNullOrEmpty(chart)) return;
        foreach (var raw in chart.Split('\n'))
        {
            string line = raw.Trim();
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line.Substring(0, hash).Trim();
            if (line.Length == 0) continue;
            var parts = line.Replace(',', '.').Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float beat)) continue;
            int lane = "LDUR".IndexOf(char.ToUpperInvariant(parts[1][0]));
            if (lane < 0) { Debug.LogWarning("RhythmGame: непонятная стрелка в строке «" + raw + "» (нужно L, D, U или R)"); continue; }
            float hold = 0f;
            if (parts.Length >= 3) float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out hold);
            float t = BeatToTime(startBeat + beat);
            var n = new Note { side = side, lane = lane, time = t, end = t + Mathf.Max(0f, hold) * BeatLen };
            notes.Add(n);
            if (side == 1) maxPoints += n.Hold ? 2f : 1f;   // голова + удержание до конца
        }
    }

    // партия барда нажимается сама
    void NpcAutoPlay()
    {
        foreach (var n in notes)
        {
            if (n.side != 0) continue;
            if (!n.done && T >= n.time)
            {
                n.done = true;
                if (n.head) n.head.gameObject.SetActive(false);
                Flash(0, n.lane);
                if (n.Hold) { n.holding = true; npcHolding[n.lane] = n; }
            }
            if (n.holding && T >= n.end)
            {
                n.holding = false;
                if (n.tail) n.tail.gameObject.SetActive(false);
                if (npcHolding[n.lane] == n) npcHolding[n.lane] = null;
            }
        }
    }

    static bool LaneHeld(int lane, Keyboard kb, Gamepad gp)
    {
        bool k = kb != null && lane switch
        {
            0 => kb.leftArrowKey.isPressed || kb.aKey.isPressed,
            1 => kb.downArrowKey.isPressed || kb.sKey.isPressed,
            2 => kb.upArrowKey.isPressed || kb.wKey.isPressed,
            _ => kb.rightArrowKey.isPressed || kb.dKey.isPressed,
        };
        bool g = gp != null && lane switch
        {
            0 => gp.dpad.left.isPressed,
            1 => gp.dpad.down.isPressed,
            2 => gp.dpad.up.isPressed,
            _ => gp.dpad.right.isPressed,
        };
        return k || g;
    }

    static bool LanePressed(int lane, Keyboard kb, Gamepad gp)
    {
        bool k = kb != null && lane switch
        {
            0 => kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame,
            1 => kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame,
            2 => kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame,
            _ => kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame,
        };
        bool g = gp != null && lane switch
        {
            0 => gp.dpad.left.wasPressedThisFrame,
            1 => gp.dpad.down.wasPressedThisFrame,
            2 => gp.dpad.up.wasPressedThisFrame,
            _ => gp.dpad.right.wasPressedThisFrame,
        };
        return k || g;
    }

    void PlayerInput()
    {
        var kb = Keyboard.current; var gp = Gamepad.current;
        for (int lane = 0; lane < 4; lane++)
        {
            bool held = LaneHeld(lane, kb, gp);

            // отпустила длинную стрелку раньше времени
            foreach (var n in notes)
            {
                if (n.side != 1 || n.lane != lane || !n.holding) continue;
                if (T >= n.end) { n.holding = false; points += 1f; if (n.tail) n.tail.gameObject.SetActive(false); }
                else if (!held && T < n.end - 0.12f) Drop(n);
                else if (!held) { n.holding = false; points += 1f; if (n.tail) n.tail.gameObject.SetActive(false); }
                else Flash(1, lane, 0.05f);       // держит — верхняя стрелка горит
            }

            if (!LanePressed(lane, kb, gp)) continue;
            // ближайшая ещё не пойманная стрелка в этой дорожке
            Note best = null;
            foreach (var n in notes)
            {
                if (n.side != 1 || n.lane != lane || n.done) continue;
                if (Mathf.Abs(n.time - T) > badWindow) continue;
                if (best == null || n.time < best.time) best = n;
            }
            if (best == null) continue;             // нажала мимо стрелок — не наказываем
            float diff = Mathf.Abs(best.time - T);
            best.done = true;
            if (best.head) best.head.gameObject.SetActive(false);
            Flash(1, lane);
            if (diff <= perfectWindow) Judge("Отлично!", new Color(1f, 0.85f, 0.3f), 1f);
            else if (diff <= goodWindow) Judge("Хорошо", new Color(0.5f, 1f, 0.6f), 0.75f);
            else Judge("Плохо", new Color(0.7f, 0.7f, 1f), 0.4f);
            if (best.Hold) best.holding = true;
        }
    }

    void CheckMisses()
    {
        foreach (var n in notes)
        {
            if (n.side != 1 || n.done || T - n.time <= badWindow) continue;
            n.done = true;
            if (n.headImg) n.headImg.color = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            if (n.Hold) n.dropped = true;
            if (n.tailImg) n.tailImg.color = new Color(0.4f, 0.4f, 0.4f, 0.4f);
            combo = 0;
            Judge("Мимо", new Color(1f, 0.4f, 0.4f), 0f, false);
        }
    }

    void Drop(Note n)
    {
        n.holding = false;
        n.dropped = true;
        if (n.tailImg) n.tailImg.color = new Color(0.4f, 0.4f, 0.4f, 0.4f);
        combo = 0;
    }

    void Judge(string text, Color c, float pts, bool hit = true)
    {
        points += pts;
        if (hit) combo++;
        // надписей нет: попадание видно по вспышке стрелки
        judgeShownAt = Time.unscaledTime;
    }

    void Flash(int side, int lane, float time = 0.12f) =>
        flashUntil[side, lane] = Mathf.Max(flashUntil[side, lane], Time.unscaledTime + time);

    // ---------- Рисование ----------

    void Draw()
    {
        var kb = Keyboard.current; var gp = Gamepad.current;
        // верхние стрелки: серые; нажата — светлее; попадание — белые
        for (int s = 0; s < 2; s++)
            for (int l = 0; l < 4; l++)
            {
                var img = receptorImgs[s, l];
                if (!img) continue;
                bool flash = Time.unscaledTime < flashUntil[s, l] || (s == 0 && npcHolding[l] != null);
                bool pressed = s == 1 && LaneHeld(l, kb, gp);
                img.color = flash ? Color.white : pressed ? new Color(0.85f, 0.85f, 0.85f, 0.9f) : new Color(0.45f, 0.45f, 0.5f, 0.75f);
            }

        // едущие стрелки и хвосты
        foreach (var n in notes)
        {
            var rec = receptors[n.side, n.lane];
            if (!rec) continue;
            float x = rec.anchoredPosition.x;
            float headY = -strumY - (n.time - T) * scrollSpeed;
            if (n.head && n.head.gameObject.activeSelf) n.head.anchoredPosition = new Vector2(x, headY);
            if (n.tail && n.tail.gameObject.activeSelf)
            {
                // хвост от головы (или от верхней стрелки, пока держим) до конца
                float from = n.holding ? Mathf.Max(n.time, T) : n.time;
                if (n.dropped) from = Mathf.Max(from, T);
                float topY = -strumY - (from - T) * scrollSpeed;
                float len = Mathf.Max(0f, (n.end - from) * scrollSpeed);
                n.tail.anchoredPosition = new Vector2(x, topY);
                n.tail.sizeDelta = new Vector2(arrowSize * 0.18f, len);
                if (len <= 0f || (n.dropped && T > n.end)) n.tail.gameObject.SetActive(false);
            }
        }

        // надпись оценки висит немного и пропадает
        if (judgeText && judgeText.text != "" && Time.unscaledTime - judgeShownAt > 0.6f) judgeText.text = "";
    }

    // остальной интерфейс (полоски здоровья, баффы и т.д.) прячем на время игры
    void HideOtherUI(bool hide)
    {
        if (hide)
        {
            hiddenCanvases.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c.isRootCanvas && c.enabled && c.gameObject != canvasGo) { c.enabled = false; hiddenCanvases.Add(c); }
        }
        else
        {
            foreach (var c in hiddenCanvases) if (c) c.enabled = true;
            hiddenCanvases.Clear();
        }
    }

    // ---------- Экран ----------

    void BuildUI()
    {
        if (canvasGo) Destroy(canvasGo);
        canvasGo = new GameObject("RhythmCanvas", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)canvasGo.transform;

        // затемнение
        var bg = NewImage("Dim", root, null, new Color(0f, 0f, 0f, dim));
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

        // верхние стрелки
        for (int s = 0; s < 2; s++)
            for (int l = 0; l < 4; l++)
            {
                var img = NewImage("Receptor", root, Arrow(l), Color.gray);
                var rt = img.rectTransform;
                TopCenter(rt);
                rt.sizeDelta = new Vector2(arrowSize, arrowSize);
                rt.anchoredPosition = new Vector2(LaneX(s, l), -strumY);
                receptors[s, l] = rt; receptorImgs[s, l] = img;
            }

        infoText = NewText("Info", 72f, Color.white);
        infoText.rectTransform.anchorMin = infoText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        infoText.rectTransform.anchoredPosition = new Vector2(0f, 40f);

        judgeText = NewText("Judge", 64f, Color.white);
        TopCenter(judgeText.rectTransform);
        judgeText.rectTransform.anchoredPosition = new Vector2(sideOffset, -strumY - arrowSize * 0.9f);

        comboText = NewText("Combo", 44f, Color.white);
        TopCenter(comboText.rectTransform);
        comboText.rectTransform.anchoredPosition = new Vector2(sideOffset, -strumY - arrowSize * 0.9f - 70f);

        for (int s = 0; s < 2; s++) for (int l = 0; l < 4; l++) { flashUntil[s, l] = 0f; }
        for (int l = 0; l < 4; l++) npcHolding[l] = null;
    }

    void CreateNoteVisual(Note n)
    {
        if (n.Hold)
        {
            Color c = laneColors != null && n.lane < laneColors.Length ? laneColors[n.lane] : Color.white;
            c.a = 0.8f;
            n.tailImg = NewImage("Tail", root, null, c);
            n.tail = n.tailImg.rectTransform;
            n.tail.anchorMin = n.tail.anchorMax = new Vector2(0.5f, 1f);
            n.tail.pivot = new Vector2(0.5f, 1f);        // хвост растёт вниз от головы
        }
        n.headImg = NewImage("Note", root, Arrow(n.lane), Color.white);
        n.head = n.headImg.rectTransform;
        TopCenter(n.head);
        n.head.sizeDelta = new Vector2(arrowSize, arrowSize);
        n.head.anchoredPosition = new Vector2(LaneX(n.side, n.lane), -5000f);
        // чтобы стрелки были поверх своих хвостов и надписей
        n.head.SetAsLastSibling();
        if (infoText) infoText.transform.SetAsLastSibling();
        if (judgeText) judgeText.transform.SetAsLastSibling();
        if (comboText) comboText.transform.SetAsLastSibling();
    }

    float LaneX(int side, int lane) => (side == 0 ? -sideOffset : sideOffset) + (lane - 1.5f) * laneSpacing;

    Sprite Arrow(int lane) => arrows != null && lane < arrows.Length ? arrows[lane] : null;

    static void TopCenter(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
    }

    Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        img.preserveAspect = true;
        return img;
    }

    TMP_Text NewText(string name, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(root, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.2f;
        t.outlineColor = new Color32(0, 0, 0, 200);
        t.rectTransform.sizeDelta = new Vector2(900f, 200f);
        t.text = "";
        return t;
    }
}
