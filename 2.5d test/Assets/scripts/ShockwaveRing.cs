using UnityEngine;

// Одна звуковая волна: кольцо по полу расходится от центра, задевает героиню один раз,
// если она не в рывке (рывок даёт неуязвимость — через кольцо можно проскочить).
// Создаётся кодом: ShockwaveRing.Spawn(центр, настройки). Вешать руками никуда не нужно.
// Выглядит как у лесного босса: неровный круг с обводкой или твоя картинка кольца.
public class ShockwaveRing : MonoBehaviour
{
    const int Segments = 64;
    static Material lineMat;

    ShockwaveSettings s;
    Vector3 center;
    float r = 0.5f, t, seed, nextBoil;
    bool hit;
    Health playerHp;
    Transform player;
    LineRenderer fill, inner, outer;
    SpriteRenderer sr;
    float spriteSize = 1f;

    // Выпустить волну. center — точка на полу
    public static ShockwaveRing Spawn(Vector3 center, ShockwaveSettings settings)
    {
        if (settings == null) return null;
        if (!lineMat)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader) lineMat = new Material(shader);
        }
        var go = new GameObject("Shockwave");
        var ring = go.AddComponent<ShockwaveRing>();
        ring.Init(center, settings);
        return ring;
    }

    void Init(Vector3 c, ShockwaveSettings settings)
    {
        s = settings;
        center = c + Vector3.up * 0.05f;
        if (PlayerStats.I) { player = PlayerStats.I.transform; playerHp = player.GetComponent<Health>(); }
        transform.SetPositionAndRotation(center, Quaternion.Euler(90f, 0f, 0f));

        if (s.sprites != null && s.sprites.Length > 0 && s.sprites[0])
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = lineMat;
            sr.sprite = s.sprites[0];
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spriteSize = Mathf.Max(0.01f, s.sprites[0].bounds.size.x);
        }
        else
        {
            fill = MakeLine(s.fill, s.thickness, 0);
            inner = MakeLine(s.ink, s.inkWidth, 1);
            outer = MakeLine(s.ink, s.inkWidth * 1.4f, 1);
        }
    }

    LineRenderer MakeLine(Color color, float width, int order)
    {
        var go = new GameObject("Line");
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = Segments; lr.loop = true; lr.useWorldSpace = true;
        lr.alignment = LineAlignment.TransformZ;      // лежит на полу, а не ленточкой к камере
        lr.widthMultiplier = width;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = order;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = lineMat;
        return lr;
    }

    // случайная толщина вдоль линии — как мазок кистью
    static AnimationCurve BrushCurve()
    {
        var c = new AnimationCurve();
        for (int i = 0; i <= 8; i++) c.AddKey(i / 8f, Random.Range(0.55f, 1.25f));
        return c;
    }

    void Update()
    {
        t += Time.deltaTime;
        r += s.speed * Time.deltaTime;
        if (r >= s.maxRadius) { Destroy(gameObject); return; }
        float fade = 1f - r / s.maxRadius * 0.75f;                 // к краю бледнеет

        if (sr) DrawSprite(fade);
        else DrawLines(fade);

        // героиня на кольце и не в рывке — урон (один раз за волну)
        if (hit || !player || !playerHp || playerHp.IsDead || playerHp.IsInvulnerable) return;
        Vector3 d = player.position - center; d.y = 0f;
        float dist = d.magnitude;
        bool onRing = sr ? dist <= r && dist >= r * (1f - s.spriteRingWidth)
                         : Mathf.Abs(dist - r) < s.thickness * 0.5f;
        if (onRing) { playerHp.TakeDamage(s.Damage); hit = true; }
    }

    void DrawSprite(float fade)
    {
        var frame = s.sprites[(int)(t * s.spriteFps) % s.sprites.Length];
        if (frame) sr.sprite = frame;
        transform.localScale = Vector3.one * (2f * r / spriteSize);
        sr.color = new Color(1f, 1f, 1f, fade);
    }

    void DrawLines(float fade)
    {
        // новая «дрожь» линии — как перерисованный кадр
        if (Time.time >= nextBoil)
        {
            nextBoil = Time.time + 1f / Mathf.Max(1f, s.boilFps);
            seed = Random.Range(0f, 100f);
            inner.widthCurve = BrushCurve();
            outer.widthCurve = BrushCurve();
        }
        float half = s.thickness * 0.5f;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float n1 = (Mathf.PerlinNoise(seed + ca * 1.5f, seed + sa * 1.5f) - 0.5f) * 2f * s.wobble;
            float n2 = (Mathf.PerlinNoise(seed + 40f + ca * 2.5f, seed + sa * 2.5f) - 0.5f) * s.wobble;
            Vector3 dir = new Vector3(ca, 0f, sa);
            fill.SetPosition(i, center + dir * (r + n1));
            inner.SetPosition(i, center + dir * Mathf.Max(0.05f, r - half + n1 + n2) + Vector3.up * 0.01f);
            outer.SetPosition(i, center + dir * (r + half + n1 - n2) + Vector3.up * 0.01f);
        }
        Color cf = s.fill; cf.a *= fade; fill.startColor = fill.endColor = cf;
        Color ci = s.ink; ci.a *= fade; inner.startColor = inner.endColor = outer.startColor = outer.endColor = ci;
    }
}
