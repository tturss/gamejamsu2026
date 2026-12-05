using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Окно диалога внизу экрана: портреты слева и справа, имя, текст печатается по буквам.
// Дальше: E / Space / Enter / ЛКМ. Если текст ещё печатается — сначала показывается целиком.
// В конце куска — кнопки вариантов ответа (клик или клавиши 1–4).
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI I;
    public static bool IsOpen => I && I.current != null;
    public static int LastClosedFrame = -10;

    // события для других систем (открыть дверь, выдать награду и т.д.)
    public static event Action<DialogueSO> OnDialogueStarted;
    public static event Action<DialogueSO> OnDialogueEnded;      // весь разговор закончился (передаётся последний кусок)
    public static event Action<DialogueChoice> OnChoiceMade;

    [Header("Объекты UI")]
    public GameObject root;                // панель диалога (выключена, пока разговора нет)
    public Image portraitLeft;
    public Image portraitRight;
    public TMP_Text nameText;
    public TMP_Text bodyText;
    public RectTransform choicesRoot;      // сюда создаются кнопки ответов
    public Button choiceTemplate;          // образец кнопки (скрыт)
    public GameObject continueMark;        // значок "дальше" (можно оставить пустым)

    [Header("Подсказка у НПС")]
    public GameObject prompt;              // кнопка "E" над головой НПС, когда рядом есть с кем поговорить
    public TMP_Text promptText;
    [Tooltip("Показывать кнопку E над НПС. Выключено — вместо неё НПС рядом подсвечивается (NpcInteract)")]
    public bool showPromptButton = false;
    [Tooltip("На сколько метров выше макушки НПС висит подсказка")]
    public float promptHeight = 0.9f;

    [Header("Настройки")]
    [Tooltip("Букв в секунду. 0 = текст сразу целиком")]
    public float charsPerSecond = 40f;
    [Tooltip("Цвет портрета того, кто сейчас молчит")]
    public Color inactivePortrait = new Color(0.45f, 0.45f, 0.45f, 1f);

    DialogueSO current;
    int lineIndex;
    bool typing, choosing;
    int openedFrame;
    Coroutine typeRoutine;
    readonly List<Button> choiceButtons = new List<Button>();
    readonly List<int> choiceMap = new List<int>();   // кнопка → номер варианта в DialogueSO (варианты-заглушки не показываются)
    bool lockedByUs;

    void Awake()
    {
        I = this;
        if (choiceTemplate) choiceTemplate.gameObject.SetActive(false);
        if (root) root.SetActive(false);
        if (prompt) prompt.SetActive(false);
    }

    void OnDestroy() { if (I == this) I = null; }

    // Начать разговор
    public void Play(DialogueSO dialogue) => Play(dialogue, 0);

    void Play(DialogueSO dialogue, int depth)
    {
        if (dialogue == null || dialogue.lines == null || dialogue.lines.Length == 0) return;
        int start = NextLine(dialogue, 0);
        // кусок целиком из заглушек (PLACEHOLDER) — не показываем, считаем прочитанным
        if (start < 0 && !HasChoices(dialogue))
        {
            if (dialogue.next && depth < 16) { Play(dialogue.next, depth + 1); return; }
            if (current != null) { current = dialogue; Close(); }
            else { LastClosedFrame = Time.frameCount; OnDialogueEnded?.Invoke(dialogue); }
            return;
        }
        bool first = current == null;
        current = dialogue;
        lineIndex = start >= 0 ? start : dialogue.lines.Length - 1;   // только варианты ответа — сразу к ним
        openedFrame = Time.frameCount;
        if (first)
        {
            if (portraitLeft) portraitLeft.gameObject.SetActive(false);
            if (portraitRight) portraitRight.gameObject.SetActive(false);
            // герой стоит и не бьёт, пока идёт разговор
            if (PlayerCombat.I && !PlayerCombat.I.Locked) { PlayerCombat.I.Locked = true; lockedByUs = true; }
            OnDialogueStarted?.Invoke(dialogue);
        }
        if (root) root.SetActive(true);
        if (prompt) prompt.SetActive(false);
        ShowLine();
    }

    void ShowLine()
    {
        ClearChoices();
        choosing = false;
        var line = current.lines[lineIndex];
        if (nameText) nameText.text = TextStub.Clean(line.speakerName);

        // портрет на своей стороне; говорящий яркий, второй притушен
        var img = line.portraitOnRight ? portraitRight : portraitLeft;
        var other = line.portraitOnRight ? portraitLeft : portraitRight;
        if (img)
        {
            if (line.portrait) { img.sprite = line.portrait; img.gameObject.SetActive(true); }
            img.color = Color.white;
        }
        if (other) other.color = inactivePortrait;

        if (typeRoutine != null) StopCoroutine(typeRoutine);
        if (bodyText)
        {
            bodyText.text = TextStub.Clean(line.text);
            if (charsPerSecond > 0f) typeRoutine = StartCoroutine(TypeText());
            else { bodyText.maxVisibleCharacters = int.MaxValue; typing = false; }
        }
        if (continueMark) continueMark.SetActive(!typing);
    }

    IEnumerator TypeText()
    {
        typing = true;
        bodyText.ForceMeshUpdate();
        int total = bodyText.textInfo.characterCount;
        float shown = 0f;
        bodyText.maxVisibleCharacters = 0;
        while (shown < total)
        {
            shown += charsPerSecond * Time.unscaledDeltaTime;
            bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
            yield return null;
        }
        FinishTyping();
    }

    // ставит подсказку над головой НПС и чуть покачивает. false — НПС за камерой
    bool PlacePrompt(NpcInteract npc)
    {
        var cam = Camera.main;
        var parent = prompt.transform.parent as RectTransform;
        if (!cam || !parent) return true;     // не можем посчитать — остаётся на старом месте
        // макушка — верх коллайдера НПС (у картинок много пустого места сверху, по ним не считаем)
        Vector3 top = npc.transform.position + Vector3.up * 2f;
        if (npc.TryGetComponent(out Collider c)) top = new Vector3(c.bounds.center.x, c.bounds.max.y, c.bounds.center.z);
        top += Vector3.up * promptHeight;
        Vector3 screen = cam.WorldToScreenPoint(top);
        if (screen.z <= 0f) return false;
        var canvas = prompt.GetComponentInParent<Canvas>();
        Camera uiCam = canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out Vector2 local)) return false;
        local.y += Mathf.Sin(Time.unscaledTime * 3f) * 6f;
        prompt.transform.localPosition = local;
        return true;
    }

    void FinishTyping()
    {
        if (typeRoutine != null) { StopCoroutine(typeRoutine); typeRoutine = null; }
        if (bodyText) bodyText.maxVisibleCharacters = int.MaxValue;
        typing = false;
        if (continueMark) continueMark.SetActive(true);
        // последняя реплика с вариантами — сразу показываем кнопки
        if (NextLine(current, lineIndex + 1) < 0 && HasChoices(current)) ShowChoices();
    }

    void Update()
    {
        // подсказка "E" над головой НПС, когда он рядом. Прячется, пока крутится кубик,
        // открыта книга баффов / пауза (время стоит) или идёт ритм-игра
        bool showPrompt = showPromptButton && !IsOpen &&NpcInteract.Current != null && !PauseMenu.IsOpen && !RhythmGame.IsPlaying
                          && !DiceGameNpc.IsOpen && Time.timeScale > 0f;
        if (prompt)
        {
            if (showPrompt && !PlacePrompt(NpcInteract.Current)) showPrompt = false;
            prompt.SetActive(showPrompt);
        }
        if (promptText && NpcInteract.Current) promptText.text = NpcInteract.Current.promptText.Trim('[', ']', ' ');

        if (!IsOpen || Time.frameCount == openedFrame) return;
        var kb = Keyboard.current; var mouse = Mouse.current;

        if (choosing)
        {
            if (kb != null)
                for (int i = 0; i < choiceButtons.Count && i < 9; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { Choose(choiceMap[i]); return; }
            return;   // ждём выбора, клики по кнопкам обрабатывает Button
        }

        bool next = (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                    || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (!next) return;

        if (typing) { FinishTyping(); return; }
        Advance();
    }

    // следующая реплика с настоящим текстом (не заглушка), начиная с from. -1 — таких больше нет
    static int NextLine(DialogueSO d, int from)
    {
        for (int i = from; i < d.lines.Length; i++)
            if (d.lines[i] != null && !TextStub.Is(d.lines[i].text)) return i;
        return -1;
    }

    // есть хотя бы один вариант ответа с настоящим текстом
    static bool HasChoices(DialogueSO d)
    {
        if (d.choices == null) return false;
        foreach (var c in d.choices) if (c != null && !TextStub.Is(c.text)) return true;
        return false;
    }

    void Advance()
    {
        int next = NextLine(current, lineIndex + 1);
        if (next >= 0) { lineIndex = next; ShowLine(); return; }
        if (HasChoices(current)) { ShowChoices(); return; }
        if (current.next) { Play(current.next); return; }
        Close();
    }

    void ShowChoices()
    {
        if (choosing) return;
        choosing = true;
        if (continueMark) continueMark.SetActive(false);
        ClearChoices();
        if (!choiceTemplate || !choicesRoot) return;
        for (int i = 0; i < current.choices.Length; i++)
        {
            if (current.choices[i] == null || TextStub.Is(current.choices[i].text)) continue;   // заглушку не показываем
            var b = Instantiate(choiceTemplate, choicesRoot);
            b.gameObject.SetActive(true);
            var t = b.GetComponentInChildren<TMP_Text>();
            if (t) t.text = (choiceButtons.Count + 1) + ". " + current.choices[i].text.Trim();
            int index = i;
            b.onClick.AddListener(() => Choose(index));
            choiceButtons.Add(b);
            choiceMap.Add(index);
        }
    }

    void Choose(int i)
    {
        if (!choosing || i < 0 || i >= current.choices.Length) return;
        var c = current.choices[i];
        OnChoiceMade?.Invoke(c);
        if (c.next) Play(c.next);
        else Close();
    }

    void ClearChoices()
    {
        foreach (var b in choiceButtons) if (b) Destroy(b.gameObject);
        choiceButtons.Clear();
        choiceMap.Clear();
    }

    public void Close()
    {
        if (current == null) return;
        var last = current;
        if (typeRoutine != null) { StopCoroutine(typeRoutine); typeRoutine = null; }
        ClearChoices();
        current = null;
        choosing = typing = false;
        if (root) root.SetActive(false);
        LastClosedFrame = Time.frameCount;
        StartCoroutine(UnlockNextFrame());   // чтобы клик, закрывший диалог, не стал ударом
        OnDialogueEnded?.Invoke(last);
    }

    IEnumerator UnlockNextFrame()
    {
        yield return null;
        if (lockedByUs && PlayerCombat.I) PlayerCombat.I.Locked = false;
        lockedByUs = false;
    }
}
