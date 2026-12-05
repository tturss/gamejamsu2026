using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Ставит картинку персонажа ногами ровно на пол: не висит в воздухе и не проваливается.
// Вешается на дочерний объект Sprite (тот, где SpriteRenderer и Animator).
// Нижняя точка ног берётся из всех кадров анимаций и считается сама в редакторе.
[DefaultExecutionOrder(1000)]   // после всех, кто двигает персонажа
public class SpriteGrounder : MonoBehaviour
{
    public SpriteRenderer sr;
    [Tooltip("Где ноги на картинке (в единицах спрайта, обычно минус). Считается само по кадрам анимаций")]
    public float footBottom;
    [Tooltip("Поднять картинку над полом, метры (0 = ровно на полу)")]
    public float lift = 0.02f;
    [Tooltip("Какие слои считаются полом")]
    public LayerMask groundMask = ~0;

    static readonly RaycastHit[] hits = new RaycastHit[16];
    Transform body;   // персонаж (родитель картинки)

    void Awake()
    {
        if (!sr) sr = GetComponent<SpriteRenderer>();
        body = transform.parent ? transform.parent : transform;
        if (footBottom == 0f && sr && sr.sprite) footBottom = Bottom(sr.sprite);
    }

    void LateUpdate()
    {
        if (!FindFloor(body.position, body, groundMask, out float floor)) return;
        // насколько ноги ниже центра картинки в мире (учитываем масштаб и наклон к камере)
        float k = transform.up.y * transform.lossyScale.y;
        var p = transform.position;
        p.y = floor + lift - footBottom * k;
        transform.position = p;
    }

    // Нижняя видимая точка картинки (у спрайтов с Mesh Type = Tight сетка обтягивает рисунок)
    public static float Bottom(Sprite s)
    {
        float min = float.MaxValue;
        foreach (var v in s.vertices) if (v.y < min) min = v.y;
        return min == float.MaxValue ? 0f : min;
    }

    // Высота пола под точкой. Персонажи (всё, где есть Health или CharacterController) полом не считаются
    public static bool FindFloor(Vector3 from, Transform self, LayerMask mask, out float y)
    {
        y = 0f;
        int n = Physics.RaycastNonAlloc(from + Vector3.up * 0.5f, Vector3.down, hits, 8f, mask, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (self && c.transform.IsChildOf(self)) continue;
            if (c.GetComponentInParent<Health>() || c.GetComponentInParent<CharacterController>()) continue;
            if (!found || hits[i].point.y > y) { y = hits[i].point.y; found = true; }
        }
        return found;
    }

#if UNITY_EDITOR
    // В редакторе: самая нижняя точка ног среди всех кадров всех анимаций
    void OnValidate()
    {
        if (!sr) sr = GetComponent<SpriteRenderer>();
        float min = sr && sr.sprite ? Bottom(sr.sprite) : 0f;
        var anim = GetComponent<Animator>();
        if (anim && anim.runtimeAnimatorController)
            foreach (var clip in anim.runtimeAnimatorController.animationClips)
                foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    if (b.type != typeof(SpriteRenderer)) continue;
                    foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, b))
                        if (key.value is Sprite s) min = Mathf.Min(min, Bottom(s));
                }
        if (!Mathf.Approximately(min, footBottom)) footBottom = min;
    }
#endif
}
