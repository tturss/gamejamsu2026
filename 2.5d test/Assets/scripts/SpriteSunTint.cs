using UnityEngine;

// Свет на героине: спрайт не освещается 3D-светом, поэтому подкрашиваем его сами.
// На солнце — тёплый оттенок, в тени деревьев — темнее и холоднее. Переход плавный.
// Вешается на объект Sprite. Прозрачность не трогает (ей управляет CameraCloseFade),
// а пока спрайт мигает от удара (PlayerHitReaction), не мешает вспышке.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteSunTint : MonoBehaviour
{
    [Tooltip("Цвет спрайта на солнце")]
    public Color sunTint = new Color(1f, 0.94f, 0.84f);
    [Tooltip("Цвет спрайта в тени")]
    public Color shadeTint = new Color(0.72f, 0.74f, 0.8f);
    [Tooltip("Как быстро меняется цвет при выходе из тени и входе в неё")]
    public float blendSpeed = 4f;
    [Tooltip("Солнце. Пусто — главный направленный свет сцены")]
    public Light sun;
    [Tooltip("Что считается преградой для солнца (деревья, камни)")]
    public LayerMask blockers = ~0;

    SpriteRenderer sr;
    Color applied;
    bool hasApplied;
    float shade;      // 0 — на солнце, 1 — в тени

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void Start()
    {
        if (!sun) sun = RenderSettings.sun;
        if (!sun)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
    }

    void LateUpdate()
    {
        // в тени ли героиня: луч от груди к солнцу
        bool inShade = false;
        if (sun)
        {
            Vector3 from = (transform.parent ? transform.parent.position : transform.position) + Vector3.up * 1f;
            var hits = Physics.RaycastAll(from, -sun.transform.forward, 40f, blockers, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (!h.collider.transform.IsChildOf(transform.root)) { inShade = true; break; }
        }
        shade = Mathf.MoveTowards(shade, inShade ? 1f : 0f, blendSpeed * Time.unscaledDeltaTime);

        // кто-то другой перекрасил спрайт (вспышка от удара) — ждём, пока вернёт белый
        Color cur = sr.color;
        bool ours = hasApplied && Approx(cur, applied);
        bool white = Approx(cur, Color.white);
        if (hasApplied && !ours && !white) return;

        Color c = Color.Lerp(sunTint, shadeTint, shade);
        c.a = cur.a;
        sr.color = c;
        applied = c;
        hasApplied = true;
    }

    static bool Approx(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
}
