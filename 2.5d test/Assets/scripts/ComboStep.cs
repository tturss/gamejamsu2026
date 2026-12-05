using UnityEngine;

// Один удар в цепочке комбо. Все времена — в секундах от начала клипа анимации
// (те же числа, что на шкале окна Animation), поэтому их легко подогнать под кадры.
[System.Serializable]
public class ComboStep
{
    [Tooltip("Имя состояния в Animator")]
    public string state = "Attack1";
    [Tooltip("С какого момента клипа начинать (пропустить медленный замах)")]
    public float startTime = 0f;
    [Tooltip("С какого момента клипа начинать, если удар идёт продолжением комбо (-1 = как Start Time). Например, сразу с замаха")]
    public float chainedStartTime = -1f;
    [Tooltip("Момент удара: тут проходит урон")]
    public float hitTime = 0.2f;
    [Tooltip("В этот момент (если был второй клик) начинается следующий удар комбо")]
    public float chainTime = 0.3f;
    [Tooltip("Конец удара: дальше герой возвращается в idle/run")]
    public float endTime = 0.5f;

    [Header("Ощущение")]
    [Tooltip("Небольшой шаг вперёд в момент удара, метры")]
    public float lunge = 0.4f;
    [Range(0f, 1f), Tooltip("Скорость ходьбы во время удара (0 = стоим, 1 = обычная)")]
    public float moveWhileAttacking = 0.15f;
    [Tooltip("Множитель урона этого удара (финальный удар комбо можно сделать сильнее)")]
    public float damageMultiplier = 1f;
    [Tooltip("Тяжёлый удар: на сколько секунд оглушает врага (0 = не оглушает). Боссы тоже оглушаются")]
    public float stunTime = 0f;
}
