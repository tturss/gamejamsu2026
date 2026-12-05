using UnityEngine;

// Простая покадровая анимация без Animator: листает картинки по кругу.
// Для НПС с парой кадров idle. Вешается на объект со SpriteRenderer.
public class SpriteFlipbook : MonoBehaviour
{
    public SpriteRenderer sr;
    [Tooltip("Кадры по порядку")]
    public Sprite[] frames;
    [Tooltip("Кадров в секунду")]
    public float fps = 3f;

    float t;

    void Awake()
    {
        if (!sr) sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        if (!sr || frames == null || frames.Length == 0) return;
        t += Time.unscaledDeltaTime;
        var f = frames[(int)(t * fps) % frames.Length];
        if (f) sr.sprite = f;
    }
}
