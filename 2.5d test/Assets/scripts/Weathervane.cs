using UnityEngine;

// Флюгер на развилке: стрелка крутится туда-сюда и чаще всего останавливается на верной дорожке.
// Загадка чайки Кена: «не уверена, в какую сторону он крутился чаще». Вешается на корень флюгера,
// крутится дочерний объект Arrow (стрелка смотрит вдоль своей оси Z).
public class Weathervane : MonoBehaviour
{
    [Tooltip("Стрелка — дочерний объект, который вращается вокруг вертикали")]
    public Transform arrow;
    [Tooltip("Куда ведёт верная дорожка (пустой объект в начале дорожки)")]
    public Transform correctPath;
    [Tooltip("Куда ведёт неверная дорожка")]
    public Transform wrongPath;
    [Range(0f, 1f), Tooltip("Как часто стрелка останавливается на верной дорожке (остальное — случайные стороны и неверная дорожка)")]
    public float correctChance = 0.65f;
    [Tooltip("Сколько секунд стрелка стоит на месте между поворотами (от и до)")]
    public Vector2 holdTime = new Vector2(0.8f, 1.6f);
    [Tooltip("Скорость поворота, градусов в секунду")]
    public float turnSpeed = 220f;
    [Tooltip("Насколько стрелка дрожит на ветру, градусов")]
    public float wobble = 6f;

    float targetYaw, yaw, holdUntil;

    void Start()
    {
        yaw = arrow ? arrow.eulerAngles.y : 0f;
        PickTarget();
    }

    void Update()
    {
        if (!arrow) return;
        yaw = Mathf.MoveTowards(yaw, targetYaw, turnSpeed * Time.deltaTime);
        float w = Mathf.Sin(Time.time * 7f) * wobble * 0.5f + Mathf.Sin(Time.time * 2.3f) * wobble * 0.5f;
        arrow.rotation = Quaternion.Euler(0f, yaw + w, 0f);
        if (Mathf.Abs(yaw - targetYaw) < 0.5f && Time.time >= holdUntil) PickTarget();
    }

    void PickTarget()
    {
        yaw = Mathf.Repeat(yaw, 360f);
        float r = Random.value, raw;
        if (correctPath && r < correctChance) raw = YawTo(correctPath);
        else if (wrongPath && r < correctChance + (1f - correctChance) * 0.5f) raw = YawTo(wrongPath);
        else raw = Random.Range(0f, 360f);
        targetYaw = yaw + Mathf.DeltaAngle(yaw, raw);
        // крутится с размаха: иногда делает лишний оборот
        if (Random.value < 0.35f) targetYaw += 360f * (Random.value < 0.5f ? 1f : -1f);
        holdUntil = Time.time + Random.Range(holdTime.x, holdTime.y) + Mathf.Abs(targetYaw - yaw) / turnSpeed;
    }

    float YawTo(Transform t)
    {
        Vector3 d = t.position - transform.position; d.y = 0f;
        return d.sqrMagnitude < 0.001f ? yaw : Quaternion.LookRotation(d).eulerAngles.y;
    }
}
