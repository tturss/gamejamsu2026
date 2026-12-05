using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// ОТЛАДКА: рисует хитбоксы прямо в окне игры (поверх всего).
//   зелёный   — коллайдер героя (голубой во время рывка = неуязвим)
//   жёлтый    — радиус удара текущего оружия, белая вспышка в момент урона
//   красный   — коллайдеры врагов (ярче во время замаха), круг = дальность их удара
//   оранжевый — снаряды
//   бирюзовый — триггеры комнат, дверей и портала (F6)
public class HitboxDebug : MonoBehaviour
{
    public static HitboxDebug I;
    public bool showHitboxes = false;  // F5
    public bool showTriggers = false;  // F6

    public Color playerColor = new Color(0.2f, 1f, 0.3f);
    public Color dashColor = new Color(0.4f, 0.8f, 1f);
    public Color attackColor = new Color(1f, 0.9f, 0.2f);
    public Color attackHitColor = Color.white;
    public Color enemyColor = new Color(1f, 0.3f, 0.3f, 0.7f);
    public Color enemyTelegraphColor = new Color(1f, 0.1f, 0.1f);
    public Color projectileColor = new Color(1f, 0.55f, 0.1f);
    public Color triggerColor = new Color(0.2f, 1f, 0.9f, 0.6f);

    Material mat;
    readonly List<Collider> colliders = new List<Collider>();
    float refreshAt;

    void Awake()
    {
        I = this;
        mat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        mat.SetInt("_ZTest", (int)CompareFunction.Always);   // видно сквозь стены и спрайты
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_Cull", (int)CullMode.Off);
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
    }

    void OnEnable() => RenderPipelineManager.endCameraRendering += Draw;
    void OnDisable() => RenderPipelineManager.endCameraRendering -= Draw;
    void OnDestroy() { if (mat) Destroy(mat); }

    void Draw(ScriptableRenderContext ctx, Camera cam)
    {
        if (!showHitboxes || cam != Camera.main) return;
        if (Time.unscaledTime >= refreshAt)       // список коллайдеров обновляем 5 раз в секунду
        {
            refreshAt = Time.unscaledTime + 0.2f;
            colliders.Clear();
            colliders.AddRange(FindObjectsByType<Collider>());
        }

        GL.PushMatrix();
        mat.SetPass(0);
        GL.LoadProjectionMatrix(GL.GetGPUProjectionMatrix(cam.projectionMatrix, false));
        GL.modelview = cam.worldToCameraMatrix;
        GL.Begin(GL.LINES);

        foreach (var c in colliders)
        {
            if (!c || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            Color col;
            if (c.CompareTag("Player"))
            {
                var pc = c.GetComponent<PlayerController>();
                col = pc && pc.IsDashing ? dashColor : playerColor;
            }
            else if (c.GetComponent<Projectile>() || c.GetComponent<PlayerProjectile>()) col = projectileColor;
            else if (c.gameObject.layer == LayerMask.NameToLayer("Enemy"))
            {
                var ai = c.GetComponentInParent<EnemyAI>();
                col = ai && ai.IsTelegraphing ? enemyTelegraphColor : enemyColor;
                if (ai) DrawEnemyReach(ai);
            }
            else if (c.isTrigger) { if (!showTriggers) continue; col = triggerColor; }
            else continue;                          // стены и пол не рисуем
            DrawCollider(c, col);
        }

        // радиус удара героя
        var combat = PlayerCombat.I;
        if (combat && combat.Weapon)
        {
            bool flash = Time.time - combat.LastHitTime < 0.12f;
            var w = combat.Weapon;
            Color ac = flash ? attackHitColor : attackColor;
            Vector3 fwd = combat.transform.forward; fwd.y = 0; fwd.Normalize();
            // сектор удара на уровне ног и на уровне груди
            Arc(combat.transform.position + Vector3.down * 0.95f, fwd, w.range, w.arc, ac);
            Arc(combat.transform.position, fwd, w.range, w.arc, flash ? ac : new Color(ac.r, ac.g, ac.b, 0.35f));
        }

        GL.End();
        GL.PopMatrix();
    }

    void DrawEnemyReach(EnemyAI ai)
    {
        if (ai.IsRanged) return;
        Vector3 feet = new Vector3(ai.transform.position.x, ai.transform.position.y - ai.transform.lossyScale.y + 0.05f, ai.transform.position.z);
        bool strike = Time.time - ai.LastStrikeTime < 0.15f;
        Color c = strike ? Color.white : ai.IsTelegraphing ? enemyTelegraphColor : new Color(1f, 0.3f, 0.3f, 0.25f);
        Circle(feet, ai.MeleeReach, Vector3.up, c);
    }

    // ---------- примитивы ----------
    void DrawCollider(Collider c, Color col)
    {
        var t = c.transform;
        switch (c)
        {
            case BoxCollider b:
                WireBox(t.localToWorldMatrix, b.center, b.size, col); break;
            case SphereCollider s:
            {
                float r = s.radius * MaxAbs(t.lossyScale);
                WireSphere(t.TransformPoint(s.center), r, col); break;
            }
            case CapsuleCollider cap:
            {
                var sc = t.lossyScale;
                float r = cap.radius * Mathf.Max(Mathf.Abs(sc.x), Mathf.Abs(sc.z));
                float h = Mathf.Max(cap.height * Mathf.Abs(sc.y), r * 2f);
                WireCapsule(t.TransformPoint(cap.center), r, h, col); break;
            }
            case CharacterController cc:
            {
                var sc = t.lossyScale;
                float r = cc.radius * Mathf.Max(Mathf.Abs(sc.x), Mathf.Abs(sc.z));
                float h = Mathf.Max(cc.height * Mathf.Abs(sc.y), r * 2f);
                WireCapsule(t.TransformPoint(cc.center), r, h, col); break;
            }
        }
    }

    static float MaxAbs(Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));

    void Line(Vector3 a, Vector3 b, Color c) { GL.Color(c); GL.Vertex(a); GL.Vertex(b); }

    void Circle(Vector3 center, float r, Vector3 normal, Color c, int seg = 32)
    {
        Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(normal, u);
        Vector3 prev = center + u * r;
        for (int i = 1; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            Vector3 p = center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r;
            Line(prev, p, c); prev = p;
        }
    }

    // Сектор (веер) в горизонтальной плоскости: края + дуга
    void Arc(Vector3 center, Vector3 fwd, float r, float angle, Color c, int seg = 24)
    {
        if (angle >= 359f) { Circle(center, r, Vector3.up, c); return; }
        float half = angle * 0.5f;
        Vector3 prev = center + Quaternion.Euler(0, -half, 0) * fwd * r;
        Line(center, prev, c);
        for (int i = 1; i <= seg; i++)
        {
            Vector3 p = center + Quaternion.Euler(0, -half + angle * i / seg, 0) * fwd * r;
            Line(prev, p, c); prev = p;
        }
        Line(center, prev, c);
    }

    void WireSphere(Vector3 c, float r, Color col)
    {
        Circle(c, r, Vector3.up, col); Circle(c, r, Vector3.right, col); Circle(c, r, Vector3.forward, col);
    }

    void WireCapsule(Vector3 c, float r, float h, Color col)
    {
        float half = h * 0.5f - r;
        Vector3 top = c + Vector3.up * half, bot = c - Vector3.up * half;
        Circle(top, r, Vector3.up, col); Circle(bot, r, Vector3.up, col);
        Circle(top, r, Vector3.right, col); Circle(bot, r, Vector3.right, col);
        Circle(top, r, Vector3.forward, col); Circle(bot, r, Vector3.forward, col);
        Line(top + Vector3.right * r, bot + Vector3.right * r, col);
        Line(top - Vector3.right * r, bot - Vector3.right * r, col);
        Line(top + Vector3.forward * r, bot + Vector3.forward * r, col);
        Line(top - Vector3.forward * r, bot - Vector3.forward * r, col);
    }

    void WireBox(Matrix4x4 m, Vector3 center, Vector3 size, Color col)
    {
        Vector3 e = size * 0.5f;
        var p = new Vector3[8];
        for (int i = 0; i < 8; i++)
            p[i] = m.MultiplyPoint3x4(center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
        int[] edges = { 0,1, 2,3, 4,5, 6,7, 0,2, 1,3, 4,6, 5,7, 0,4, 1,5, 2,6, 3,7 };
        for (int i = 0; i < edges.Length; i += 2) Line(p[edges[i]], p[edges[i + 1]], col);
    }
}
