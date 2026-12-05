using UnityEngine;

// Оружие: кулаки есть с начала, остальные выдают боссы
[CreateAssetMenu(menuName = "Game/Weapon")]
public class WeaponSO : ScriptableObject
{
    public string displayName = "PLACEHOLDER";
    public Sprite icon;                    // пусто, добавишь позже
    public GameObject modelPrefab;         // пусто, добавишь позже

    [Header("Удар")]
    [Tooltip("Урон = ATK (число с кубика) × этот множитель. 1 = как кулаки")]
    public float damageScale = 1f;
    public float range = 2.2f;             // насколько далеко вперёд достаёт удар
    [Range(10f, 360f)]
    public float arc = 100f;               // ширина удара в градусах перед героем (360 = по кругу)
    [Tooltip("Скорость удара: 1 = как в клипе, 1.5 = в полтора раза быстрее (и анимация, и урон, и комбо)")]
    public float attackSpeed = 1f;
    [Tooltip("Можно держать ЛКМ: удары комбо идут сами, без кликов (быстрое оружие)")]
    public bool holdToRepeat = false;
    [Tooltip("Замирание игры при попадании, секунды. -1 = как в PlayerCombat (0.03). Быстрому оружию лучше 0–0.01")]
    public float hitStop = -1f;

    [Header("Звук")]
    [Tooltip("Звук удара/взмаха (играет в начале каждого удара комбо)")]
    public AudioClip attackSound;
    [Range(0f, 1f)] public float attackVolume = 0.8f;
    [Tooltip("Включить: звук играет в момент удара (Hit Time). Выключить: в начале замаха")]
    public bool soundAtHit = false;
    [Tooltip("Сколько секунд тишины/разгона пропустить в начале звука, чтобы он звучал сразу")]
    public float soundSkip = 0f;
    [Tooltip("Высота звука удара: меньше 1 — ниже и тяжелее, больше 1 — звонче")]
    [Range(0.5f, 1.5f)] public float attackPitch = 1f;

    [Header("Комбо: удары по очереди, после последнего — снова первый")]
    public ComboStep[] combo = { new ComboStep() };
    [Tooltip("Сколько секунд после конца удара ещё можно продолжить комбо")]
    public float comboResetTime = 0.35f;
    [Tooltip("С какого удара комбо начинается заново после последнего (0 = с первого)")]
    public int loopFromStep = 0;

    [Header("Удар в рывке (как в Hades): ЛКМ во время рывка. Пустое имя состояния = выключен")]
    public ComboStep dashAttack = new ComboStep { state = "" };

    [Header("Дальний бой (посох). Пусто = ближний удар")]
    public GameObject projectilePrefab;
    public float projectileSpeed = 18f;
    public float projectileLife = 1.5f;
    [Tooltip("Откуда вылетает снаряд относительно героя: x вправо, y вверх, z вперёд")]
    public Vector3 muzzleOffset = new Vector3(0.4f, 0.6f, 0.6f);
    [Tooltip("Наводка: целимся в ближайшего врага в секторе Arc и дальности Range")]
    public bool autoAim = true;
}
