using UnityEngine;
using UnityEngine.InputSystem;

// НПС, с которым можно поговорить: подходишь ближе Interact Radius — НПС мягко подсвечивается
// (кнопку E над головой можно включить в Dialogue UI → Show Prompt Button),
// жмёшь E — начинается диалог (DialogueUI). Если рядом несколько НПС, говорим с ближайшим.
public class NpcInteract : MonoBehaviour
{
    [Header("Подсветка, когда героиня рядом")]
    [Tooltip("Подсвечивать НПС, с которым можно поговорить")]
    public bool highlight = true;
    [Tooltip("Цвет подсветки (тёплый, чуть ярче обычного)")]
    public Color highlightColor = new Color(1f, 0.95f, 0.82f);
    [Tooltip("Сила подсветки: 0 — нет, 1 — полностью цвет подсветки")]
    [Range(0f, 1f)] public float highlightStrength = 0.25f;
    [Tooltip("Как быстро подсветка «дышит» (раз в секунду)")]
    public float pulseSpeed = 1.5f;
    [Tooltip("Яркость тёплого света на земле вокруг НПС (0 — без света)")]
    public float glowLightIntensity = 0.8f;
    [Tooltip("Размер светлого пятна, метры")]
    public float glowLightRange = 2.6f;

    SpriteRenderer sprite;
    Light glowLight;
    Color baseColor = Color.white;
    float glow;   // 0..1, плавно

    // ближайший НПС, до которого можно дотянуться (null = никого рядом)
    public static NpcInteract Current { get; private set; }
    // с кем героиня заговорила последней (мини-игры НПС реагируют только на свой разговор)
    public static NpcInteract LastTalked { get; set; }

    // этот разговор начал не другой НПС (если разговор начат не через НПС — тоже да)
    public static bool IsMine(GameObject npc) => !LastTalked || LastTalked.gameObject == npc;

    public DialogueSO dialogue;
    public float interactRadius = 2.5f;
    public string promptText = "[E]";

    void Update()
    {
        var player = PlayerStats.I ? PlayerStats.I.transform : null;
        if (!player || dialogue == null) { if (Current == this) Current = null; return; }

        Vector3 d = player.position - transform.position; d.y = 0f;
        float dist = d.magnitude;
        bool inRange = dist <= interactRadius;

        if (inRange)
        {
            // становимся текущим, если никого нет или мы ближе
            if (Current == null || Current == this) Current = this;
            else
            {
                Vector3 o = player.position - Current.transform.position; o.y = 0f;
                if (dist < o.magnitude) Current = this;
            }
        }
        else if (Current == this) Current = null;

        if (Current != this) return;
        if (DialogueUI.IsOpen || PauseMenu.IsOpen || Time.timeScale == 0f) return;
        if (Time.frameCount - DialogueUI.LastClosedFrame <= 1) return;   // тот же E закрыл прошлый диалог
        if (PlayerCombat.I && PlayerCombat.I.Locked) return;             // кубы / улучшения

        var kb = Keyboard.current;
        if (kb == null || !kb.eKey.wasPressedThisFrame) return;
        if (!DialogueUI.I)
        {
            // окно диалога не работает: обычно выключен объект Canvas → Dialogue
            Debug.LogWarning("NpcInteract: окно диалога не найдено. Проверь, что объект Canvas → Dialogue включён (выключенными должны быть только Panel и Prompt внутри него).");
            return;
        }
        LastTalked = this;
        DialogueUI.I.Play(dialogue);
    }

    void Awake()
    {
        sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite) baseColor = sprite.color;
        if (highlight && glowLightIntensity > 0f)
        {
            var go = new GameObject("TalkGlow");
            go.transform.SetParent(transform, false);
            // выше над землёй — пятно мягкое, без яркого «горящего» центра
            go.transform.localPosition = new Vector3(0f, 2f, 0f);
            glowLight = go.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = highlightColor;
            glowLight.range = glowLightRange;
            glowLight.shadows = LightShadows.None;
            glowLight.intensity = 0f;
            glowLight.enabled = false;
        }
    }

    // подсветка: героиня рядом и разговор ещё не начат
    void LateUpdate()
    {
        if (!highlight) return;
        bool on = Current == this && dialogue && !DialogueUI.IsOpen && !PauseMenu.IsOpen && Time.timeScale > 0f;
        glow = Mathf.MoveTowards(glow, on ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * pulseSpeed * Mathf.PI * 2f);
        if (sprite)
        {
            Color c = Color.Lerp(baseColor, highlightColor, glow * highlightStrength * pulse);
            c.a = sprite.color.a;
            sprite.color = c;
        }
        if (glowLight)
        {
            glowLight.enabled = glow > 0.01f;
            glowLight.intensity = glowLightIntensity * glow * pulse;
        }
    }

    void OnDisable()
    {
        if (Current == this) Current = null;
        if (sprite) { var c = baseColor; c.a = sprite.color.a; sprite.color = c; }
        if (glowLight) glowLight.enabled = false;
        glow = 0f;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
