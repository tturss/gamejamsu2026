using UnityEngine;

// Когда камера прижата к герою (например, у стены), спрайт становится полупрозрачным,
// чтобы не закрывать экран. Вешается на объект Sprite героя.
[RequireComponent(typeof(SpriteRenderer))]
public class CameraCloseFade : MonoBehaviour
{
    public float fadeStart = 2.5f;     // ближе этой дистанции начинаем гасить
    public float fadeEnd = 1.2f;       // на этой дистанции и ближе — minAlpha
    [Range(0f, 1f)] public float minAlpha = 0.25f;

    // true — спрайт всегда непрозрачный (меню паузы наезжает камерой вплотную)
    public static bool ForceOpaque;

    SpriteRenderer sr;

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam) return;
        float d = Vector3.Distance(cam.transform.position, transform.parent ? transform.parent.position : transform.position);
        float a = Mathf.Lerp(minAlpha, 1f, Mathf.InverseLerp(fadeEnd, fadeStart, d));
        if (ForceOpaque) a = 1f;
        var c = sr.color; c.a = a; sr.color = c;
    }
}
