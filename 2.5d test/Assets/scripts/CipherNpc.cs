using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Пазл-шифр у НПС. Висит рядом с NpcInteract на том же объекте.
// Когда заканчивается разговор Start After Dialogue — открывается окно с заданием и полем ввода.
// Правильный ответ — дальше разговор Solved Dialogue. Неправильный — поле вздрагивает и краснеет, можно ещё раз.
// Esc — закрыть (поговорить с НПС можно заново).
public class CipherNpc : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    // пазл решён (true) или закрыт без ответа (false)
    public static event Action<CipherNpc, bool> OnFinished;

    [Header("Разговоры")]
    [Tooltip("После какого куска разговора открывается пазл")]
    public DialogueSO startAfterDialogue;
    [Tooltip("Разговор после правильного ответа")]
    public DialogueSO solvedDialogue;

    [Header("Задание")]
    [Tooltip("Текст задания (шифр)")]
    [TextArea(3, 10)] public string question = "PLACEHOLDER";
    [Tooltip("Картинка задания (можно пусто)")]
    public Sprite picture;
    [Tooltip("Правильный ответ (большие/маленькие буквы и пробелы по краям не важны)")]
    public string answer = "16";

    [Header("Вид")]
    [Tooltip("Шрифт (тот же, что в диалогах: ui_russian_font SDF)")]
    public TMP_FontAsset font;
    [Tooltip("Нарисованная кнопка (спрайт ALL BUTTONS) — для кнопки и поля ввода")]
    public Sprite buttonSprite;
    [Range(0f, 1f)] public float dim = 0.75f;

    GameObject canvasGo;
    TMP_InputField input;
    List<Canvas> hidden;
    bool lockedByUs;
    float wrongAt = -10f;

    void OnEnable() => DialogueUI.OnDialogueEnded += DialogueEnded;
    void OnDisable()
    {
        DialogueUI.OnDialogueEnded -= DialogueEnded;
        // НПС выключили посреди пазла — просто убираем окно и возвращаем управление
        if (canvasGo) Destroy(canvasGo);
        canvasGo = null;
        OverlayUI.ShowCanvases(hidden);
        IsOpen = false;
        if (lockedByUs && PlayerCombat.I) PlayerCombat.I.Locked = false;
        lockedByUs = false;
    }

    void DialogueEnded(DialogueSO last)
    {
        if (!startAfterDialogue || last != startAfterDialogue || !NpcInteract.IsMine(gameObject)) return;
        StartCoroutine(OpenSoon());
    }

    IEnumerator OpenSoon()
    {
        // ждём пару кадров: окно диалога ещё снимает блокировку героини
        yield return null;
        yield return null;
        Open();
    }

    void Open()
    {
        if (canvasGo) return;
        IsOpen = true;
        if (PlayerCombat.I && !PlayerCombat.I.Locked) { PlayerCombat.I.Locked = true; lockedByUs = true; }

        var root = OverlayUI.CreateCanvas("CipherCanvas", 45, dim);
        canvasGo = root.gameObject;
        hidden = OverlayUI.HideOtherCanvases(canvasGo);

        if (picture)
        {
            var img = OverlayUI.Image(root, "Picture", picture, Color.white);
            OverlayUI.Place(img.rectTransform, new Vector2(0f, 200f), new Vector2(900f, 420f));
            OverlayUI.Text(root, "Question", font, 40f, new Vector2(0f, -70f), new Vector2(1400f, 120f)).text = question;
        }
        else OverlayUI.Text(root, "Question", font, 48f, new Vector2(0f, 120f), new Vector2(1400f, 320f)).text = question;

        input = OverlayUI.Input(root, font, new Vector2(-110f, -230f), new Vector2(420f, 110f), "Ответ:", buttonSprite);
        input.onSubmit.AddListener(_ => Submit());
        var ok = OverlayUI.Button(root, "Ok", font, "ОК", new Vector2(240f, -230f), new Vector2(240f, 110f), buttonSprite);
        ok.onClick.AddListener(Submit);
        input.ActivateInputField();
    }

    void Update()
    {
        if (!canvasGo) return;
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(false); return; }
        // неверный ответ: поле трясётся и краснеет полсекунды
        if (input)
        {
            float t = Time.unscaledTime - wrongAt;
            var rt = (RectTransform)input.transform;
            bool shake = t < 0.5f;
            rt.anchoredPosition = new Vector2(-110f + (shake ? Mathf.Sin(t * 60f) * 14f * (1f - t / 0.5f) : 0f), -230f);
            input.GetComponent<Image>().color = shake ? Color.Lerp(new Color(1f, 0.45f, 0.45f), Color.white, t / 0.5f) : Color.white;
        }
    }

    void Submit()
    {
        if (!input) return;
        string a = input.text.Trim();
        if (string.Equals(a, answer.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            Close(true);
            return;
        }
        wrongAt = Time.unscaledTime;
        input.text = "";
        input.ActivateInputField();
    }

    void Close(bool solved)
    {
        if (canvasGo) Destroy(canvasGo);
        canvasGo = null;
        OverlayUI.ShowCanvases(hidden);
        IsOpen = false;
        StartCoroutine(Finish(solved));
    }

    IEnumerator Finish(bool solved)
    {
        // кадр паузы, чтобы Enter/Esc не попал в следующее окно
        yield return null;
        if (lockedByUs && PlayerCombat.I) PlayerCombat.I.Locked = false;
        lockedByUs = false;
        if (PlayerStats.I && PlayerStats.I.TryGetComponent(out PlayerController pc)) pc.RelockCursor();
        OnFinished?.Invoke(this, solved);
        if (solved && solvedDialogue && DialogueUI.I) DialogueUI.I.Play(solvedDialogue);
    }
}
