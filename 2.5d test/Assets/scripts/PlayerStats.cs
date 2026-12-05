using System;
using UnityEngine;

// Характеристики героя на текущую комнату. Число на кубике — это и есть характеристика:
// выпало 7 и поставила на SPD — скорость 7 м/с; 12 на HP — 12 здоровья; 9 на ATK — базовый урон 9.
// Бонусы улучшений (RunState) прибавляются к числу. Кубы кидаются при входе в комнату (StatRollUI).
[RequireComponent(typeof(Health))]
public class PlayerStats : MonoBehaviour
{
    public static PlayerStats I;

    [Header("Значение до первой комнаты (в лобби)")]
    public int startValue = 10;

    [Header("Нижняя граница (значение не опустится ниже)")]
    public int minHp = 1;
    public int minAttack = 3;               // урон не ниже 3, даже если на кубике выпало 1–2
    public int minSpeed = 2;     // при 1 м/с герой почти стоит — оставим хотя бы 2

    public int HpDie { get; private set; }
    public int AttackDie { get; private set; }
    public int SpeedDie { get; private set; }

    public int MaxHp => Mathf.Max(minHp, Value(StatKind.Hp));            // здоровье
    public int Attack => Mathf.Max(minAttack, Value(StatKind.Attack));   // базовый урон удара
    public int Speed => Mathf.Max(minSpeed, Value(StatKind.Speed));      // скорость, м/с

    public event Action OnStatsChanged;

    Health hp;
    PlayerController pc;

    void Awake()
    {
        I = this;
        hp = GetComponent<Health>();
        pc = GetComponent<PlayerController>();
        HpDie = AttackDie = SpeedDie = startValue;
    }

    void Start() => Apply(startValue, startValue, startValue, false);

    // Итоговое значение = кубик + бонус улучшений
    public int Value(StatKind s) => Die(s) + Bonus(s);

    public int Die(StatKind s) => s == StatKind.Hp ? HpDie : s == StatKind.Attack ? AttackDie : SpeedDie;

    public int Bonus(StatKind s)
    {
        var r = RunState.I;
        int temp = PlayerBuffs.I ? PlayerBuffs.I.TempStatBonus : 0;   // Ранняя пташка — ко всем сразу
        if (!r) return temp;
        return temp + (s == StatKind.Hp ? r.hpBonus : s == StatKind.Attack ? r.attackBonus : r.speedBonus);
    }

    // keepRatio: при новом максимуме HP сохраняется доля здоровья (раны не исчезают)
    public void Apply(int hpDie, int attackDie, int speedDie, bool keepRatio = true)
    {
        HpDie = hpDie; AttackDie = attackDie; SpeedDie = speedDie;
        hp.SetMax(MaxHp, keepRatio);
        if (pc) pc.speed = Speed;
        OnStatsChanged?.Invoke();
    }

    // Пересчёт после улучшения (бонус к кубу)
    public void Refresh() => Apply(HpDie, AttackDie, SpeedDie, true);
}
