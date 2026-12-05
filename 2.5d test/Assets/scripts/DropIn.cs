using System.Collections;
using UnityEngine;

// Панель падает сверху как тяжёлый предмет и пару раз подпрыгивает (экран смерти).
// Вешается на саму панель. Срабатывает каждый раз, когда панель включается.
// Время не масштабируется — работает, даже если игра на паузе.
[RequireComponent(typeof(RectTransform))]
public class DropIn : MonoBehaviour
{
    [Tooltip("За сколько секунд панель падает сверху до места")]
    public float fallTime = 0.55f;
    [Tooltip("Высота первого отскока (доля высоты экрана)")]
    public float bounceHeight = 0.012f;
    [Tooltip("Сколько раз панель отскакивает")]
    public int bounces = 1;
    [Tooltip("Во сколько раз каждый следующий отскок ниже предыдущего")]
    [Range(0.05f, 0.9f)] public float bounceDamping = 0.3f;
    [Tooltip("Сплющивание при ударе о землю (0 — без него)")]
    public float squash = 0.05f;

    RectTransform rt;
    Vector2 home;
    CanvasGroup group;

    void Awake()
    {
        rt = (RectTransform)transform;
        home = rt.anchoredPosition;
        group = GetComponent<CanvasGroup>();
    }

    void OnEnable()
    {
        StopAllCoroutines();
        StartCoroutine(Drop());
    }

    void OnDisable()
    {
        // если панель выключили посреди падения — вернуть на место
        if (rt) { rt.anchoredPosition = home; rt.localScale = Vector3.one; }
        if (group) group.interactable = true;
    }

    IEnumerator Drop()
    {
        if (group) group.interactable = false;   // пока падает, кнопки не нажимаются
        var parent = rt.parent as RectTransform;
        float h = parent ? parent.rect.height : Screen.height;

        // падение с ускорением, как под действием тяжести: сначала медленно, у земли резко
        for (float t = 0f; t < fallTime; t += Time.unscaledDeltaTime)
        {
            float k = t / fallTime;
            Set(h * (1f - k * k * k), 1f);
            yield return null;
        }
        yield return Impact();

        // отскоки: каждый ниже и короче предыдущего
        float bh = h * bounceHeight;
        float bt = fallTime * 0.3f;
        for (int b = 0; b < bounces; b++)
        {
            for (float t = 0f; t < bt; t += Time.unscaledDeltaTime)
            {
                float k = t / bt;
                Set(bh * 4f * k * (1f - k), 1f);
                yield return null;
            }
            if (b == 0) yield return Impact();
            bh *= bounceDamping;
            bt *= 0.6f;
        }

        Set(0f, 1f);
        if (group) group.interactable = true;
    }

    // короткое сплющивание при ударе
    IEnumerator Impact()
    {
        if (squash <= 0f) yield break;
        const float time = 0.18f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            Set(0f, 1f - Mathf.Sin(t / time * Mathf.PI) * squash);
            yield return null;
        }
        Set(0f, 1f);
    }

    void Set(float y, float scaleY)
    {
        rt.anchoredPosition = home + new Vector2(0f, y);
        rt.localScale = new Vector3(1f + (1f - scaleY) * 0.5f, scaleY, 1f);
    }
}
