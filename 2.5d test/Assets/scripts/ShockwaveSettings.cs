using UnityEngine;

// Настройки звуковой волны (кольца по полу). Заполняются в Inspector у того, кто волну выпускает
// (например, BrotherBoss → Shockwave). Само кольцо — ShockwaveRing.
[System.Serializable]
public class ShockwaveSettings
{
    [Tooltip("Скорость, с которой кольцо расходится, м/с")]
    public float speed = 8f;
    [Tooltip("Толщина кольца, метры (чем толще, тем сложнее проскочить рывком)")]
    public float thickness = 1.2f;
    [Tooltip("До какого радиуса доходит кольцо, метры")]
    public float maxRadius = 16f;
    [Tooltip("Урон по героине (если 0 — урон = ATK героини × Damage Per Atk)")]
    public float damage = 0f;
    [Tooltip("Урон = ATK героини × это число (когда Damage = 0)")]
    public float damagePerAtk = 0.2f;
    public float minDamage = 1.5f;

    [Header("Вид")]
    [Tooltip("Картинка кольца (можно несколько кадров). Пусто = кольцо рисуется кодом")]
    public Sprite[] sprites;
    [Tooltip("Толщина нарисованного кольца как доля радиуса — это и есть зона урона")]
    [Range(0.02f, 1f)] public float spriteRingWidth = 0.18f;
    public float spriteFps = 10f;
    [Tooltip("Цвет заливки кольца (полупрозрачный)")]
    public Color fill = new Color(0.75f, 0.88f, 1f, 0.35f);
    [Tooltip("Цвет контура кольца")]
    public Color ink = new Color(0.15f, 0.2f, 0.45f, 1f);
    [Tooltip("Толщина контура, метры")]
    public float inkWidth = 0.12f;
    [Tooltip("Насколько кольцо неровное, метры (0 = идеальный круг)")]
    public float wobble = 0.18f;
    [Tooltip("Сколько раз в секунду линия «дрожит», как рисованная анимация")]
    public float boilFps = 10f;

    // итоговый урон с учётом ATK героини
    public float Damage => damage > 0f ? damage
        : Mathf.Max(minDamage, (PlayerStats.I ? PlayerStats.I.Attack : 10f) * damagePerAtk);
}
