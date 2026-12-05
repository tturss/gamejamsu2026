using UnityEngine;

// Ульта (выпадает с босса). Клавиша Q — применить, 1/2/3 — выбрать.
// Создать: Project → правый клик → Create → Game → Ultimate.
[CreateAssetMenu(menuName = "Game/Ultimate")]
public class UltimateSO : ScriptableObject
{
    public string displayName = "PLACEHOLDER";
    public UltimateKind kind;
    [Tooltip("Картинка птички (она же иконка ульты). Птичка на картинке смотрит влево")]
    public Sprite birdSprite;
    [Tooltip("Сколько птичек появляется")]
    public int birdCount = 3;
    [Tooltip("Перезарядка, секунды")]
    public float cooldown = 15f;
    [Tooltip("Размер птички, метры")]
    public float birdSize = 0.7f;

    [Header("Взрыв (Explode)")]
    [Tooltip("Урон взрыва = ATK героини × это число")]
    public float damageScale = 1.5f;
    [Tooltip("Радиус взрыва, метры")]
    public float explodeRadius = 1.6f;
    [Tooltip("Скорость бега птички, м/с")]
    public float runSpeed = 6f;
    [Tooltip("Высота прыжков, метры")]
    public float hopHeight = 0.5f;
    [Tooltip("Прыжков в секунду")]
    public float hopsPerSecond = 3f;
    [Tooltip("Если до цели не добежала за столько секунд — взрывается где есть")]
    public float maxRunTime = 4f;

    [Header("Защита и лечение (Guard, Heal)")]
    [Tooltip("Сколько секунд птички живут рядом с героиней")]
    public float duration = 12f;
    [Tooltip("Радиус круга вокруг героини, метры")]
    public float orbitRadius = 1.6f;
    [Tooltip("Высота прыжков, пока птички бегают вокруг героини, метры")]
    public float orbitHopHeight = 0.15f;
    [Tooltip("Скорость кружения, градусов в секунду")]
    public float orbitSpeed = 90f;
    [Tooltip("Heal: сколько HP лечит одна птичка за раз")]
    public float healAmount = 1f;
    [Tooltip("Heal: раз во сколько секунд птичка лечит")]
    public float healInterval = 3f;

    [Header("Курапатёнок (Chick)")]
    [Tooltip("Сколько секунд толкнутая птичка ничего не делает")]
    public float stunTime = 2f;
}
