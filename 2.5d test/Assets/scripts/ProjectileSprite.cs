using UnityEngine;

// Картинка снаряда (стрела, лепесток): листает кадры по кругу и поворачивает
// спрайт к камере так, чтобы остриё смотрело туда, куда летит снаряд.
// Вешается на дочерний объект со SpriteRenderer внутри префаба снаряда.
public class ProjectileSprite : MonoBehaviour
{
    public SpriteRenderer sr;
    [Tooltip("Кадры анимации по порядку")]
    public Sprite[] frames;
    [Tooltip("Кадров в секунду")]
    public float fps = 12f;
    [Tooltip("Начинать со случайного кадра, чтобы снаряды не мигали одинаково")]
    public bool randomStart = true;
    [Tooltip("Остриё на картинке смотрит вправо (иначе — влево)")]
    public bool artPointsRight = true;
    [Tooltip("Вращение вокруг себя, градусов в секунду (0 = не крутится)")]
    public float spin = 0f;

    float t;

    void Awake()
    {
        if (!sr) sr = GetComponent<SpriteRenderer>();
        if (randomStart) t = Random.value * 10f;
    }

    void LateUpdate()
    {
        t += Time.deltaTime;
        if (sr && frames != null && frames.Length > 0)
            sr.sprite = frames[(int)(t * fps) % frames.Length];

        var cam = Camera.main;
        if (!cam) return;
        // направление полёта — «вперёд» у корня снаряда
        Vector3 dir = transform.parent ? transform.parent.forward : transform.forward;
        float x = Vector3.Dot(dir, cam.transform.right);
        float y = Vector3.Dot(dir, cam.transform.up);
        float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
        if (!artPointsRight) angle += 180f;
        angle += spin * t;
        transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, angle);
    }
}
