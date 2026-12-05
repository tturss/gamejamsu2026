using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Тронный зал: бой с братом. Висит на объекте ThroneRoom.
// Разговор перед боем и после — в BossDialogue на брате (Intro / Defeat).
// После победы и разговора: сюжет отмечается пройденным (StoryProgress.FinalDone),
// героиня возвращается в лобби, там появляется брат.
// Между боем и возвратом: CG-картинка на весь экран и разговор (Куропатка встречает брата), потом затемнение.
// Нет картинки — разговор идёт на чёрном фоне.
public class FinalBattle : MonoBehaviour
{
    public BrotherBoss brother;
    [Tooltip("Куда вернуть героиню после боя (LobbySpawn)")]
    public Transform lobbySpawn;
    [Tooltip("Сколько секунд подождать после разговора, прежде чем вернуться в лобби")]
    public float returnDelay = 1.5f;
    [Tooltip("Что спрятать, когда финал уже пройден (брат, Харпион)")]
    public GameObject[] hideWhenDone;

    [Header("CG после боя")]
    [Tooltip("Картинка на весь экран (можно оставить пустой — будет чёрный фон)")]
    public Sprite cgImage;
    [Tooltip("Разговор поверх картинки")]
    public DialogueSO cgDialogue;
    [Tooltip("Сколько секунд длится затемнение")]
    public float fadeTime = 0.8f;

    Image black, cg;
    GameObject overlay;
    Canvas dialogueCanvas;
    bool addedCanvas, oldOverride;
    int oldOrder;

    void Start()
    {
        if (StoryProgress.FinalDone)
        {
            foreach (var g in hideWhenDone) if (g) g.SetActive(false);
            return;
        }
        if (brother) brother.OnDefeated += Defeated;
    }

    void OnDestroy()
    {
        if (brother) brother.OnDefeated -= Defeated;
    }

    void Defeated() => StartCoroutine(Back());

    IEnumerator Back()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        while (DialogueUI.IsOpen) yield return null;
        yield return new WaitForSecondsRealtime(returnDelay);

        bool cutscene = cgImage || cgDialogue;
        if (cutscene)
        {
            BuildOverlay();
            yield return Fade(black, 0f, 1f);                  // в темноту
            if (cgImage) { cg.gameObject.SetActive(true); yield return Fade(cg, 0f, 1f); }
            if (cgDialogue && DialogueUI.I)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                DialogueUI.I.Play(cgDialogue);
                DialogueOnTop(true);                           // после Play: окно уже включено, иначе сортировка не применится
                yield return null;
                while (DialogueUI.IsOpen) yield return null;
                DialogueOnTop(false);
            }
            if (cgImage) yield return Fade(cg, 1f, 0f);       // «Экран затемняется»
            cg.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.6f);
        }

        StoryProgress.FinalDone = true;
        foreach (var g in hideWhenDone) if (g) g.SetActive(false);
        var pc = PlayerStats.I ? PlayerStats.I.GetComponent<PlayerController>() : null;
        if (pc && lobbySpawn) pc.Teleport(lobbySpawn.position, lobbySpawn.rotation);
        if (PlayerStats.I && PlayerStats.I.TryGetComponent(out Health hp)) hp.Heal(hp.maxHealth);

        if (cutscene)
        {
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Fade(black, 1f, 0f);                  // уже в лобби
            Destroy(overlay);
        }
    }

    // Чёрный экран и CG поверх игры и HUD (окно диалога поднимаем ещё выше)
    void BuildOverlay()
    {
        overlay = new GameObject("FinalCG", typeof(Canvas), typeof(CanvasScaler));
        var c = overlay.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 30000;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        black = FullScreen("Black", Color.black);
        cg = FullScreen("CG", Color.white);
        cg.sprite = cgImage;
        cg.preserveAspect = true;
        cg.gameObject.SetActive(false);
    }

    Image FullScreen(string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(overlay.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = new Color(color.r, color.g, color.b, 0f);
        return img;
    }

    IEnumerator Fade(Image img, float from, float to)
    {
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            var col = img.color; col.a = Mathf.Lerp(from, to, t / fadeTime); img.color = col;
            yield return null;
        }
        var end = img.color; end.a = to; img.color = end;
    }

    // окно диалога — поверх CG (на время сцены у него своя сортировка)
    void DialogueOnTop(bool on)
    {
        var root = DialogueUI.I ? DialogueUI.I.root : null;
        if (!root) return;
        if (on)
        {
            dialogueCanvas = root.GetComponent<Canvas>();
            addedCanvas = !dialogueCanvas;
            if (addedCanvas) { dialogueCanvas = root.AddComponent<Canvas>(); root.AddComponent<GraphicRaycaster>(); }
            oldOverride = dialogueCanvas.overrideSorting; oldOrder = dialogueCanvas.sortingOrder;
            dialogueCanvas.overrideSorting = true;
            dialogueCanvas.sortingOrder = 30001;
        }
        else if (dialogueCanvas)
        {
            if (addedCanvas)
            {
                var ray = root.GetComponent<GraphicRaycaster>();
                if (ray) Destroy(ray);
                Destroy(dialogueCanvas);
            }
            else { dialogueCanvas.overrideSorting = oldOverride; dialogueCanvas.sortingOrder = oldOrder; }
            dialogueCanvas = null;
        }
    }
}
