using System;
using System.Collections.Generic;
using UnityEngine;

// Состояние забега: взятые баффы и бонусы к кубикам.
// Забег — от входа в биом до победы над боссом (или до смерти). Потом всё сбрасывается (ResetRun).
public class RunState : MonoBehaviour
{
    public static RunState I;
    public int hpBonus, attackBonus, speedBonus;   // прибавка к значению кубика
    public int rerollsPerRoom;                     // сколько раз можно перекинуть куб в комнате
    public float weaponBonus;                      // прибавка к урону любого оружия
    public float healBonus;                        // доп. лечение между комнатами (0.05 = +5%)

    [Tooltip("Баффы, взятые в этом забеге. Один и тот же бафф несколько раз — стаки (эффект сильнее)")]
    public List<BuffSO> buffs = new List<BuffSO>();
    [Tooltip("Сколько раз уже сработал Феникс в этом забеге")]
    public int phoenixUsed;
    // Подарки НПС, полученные в лобби: переносятся в следующий забег.
    // Общие для всех сцен (static): биом — отдельная сцена, и подарок доживает до неё
    public static readonly List<BuffSO> giftsForNextRun = new List<BuffSO>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => giftsForNextRun.Clear();

    // список баффов изменился (взяли новый или забег сбросился)
    public event Action OnBuffsChanged;

    void Awake() => I = this;

    // сколько раз взят бафф такого типа
    public int Stacks(BuffKind k)
    {
        int n = 0;
        foreach (var b in buffs) if (b && b.kind == k) n++;
        return n;
    }

    public int Stacks(BuffSO buff)
    {
        int n = 0;
        foreach (var b in buffs) if (b == buff) n++;
        return n;
    }

    public void AddBuff(BuffSO b)
    {
        if (!b) return;
        buffs.Add(b);
        Unlock(b);
        switch (b.kind)
        {
            case BuffKind.HpBonus:     hpBonus += b.amount; break;
            case BuffKind.AttackBonus: attackBonus += b.amount; break;
            case BuffKind.SpeedBonus:  speedBonus += b.amount; break;
        }
        if (PlayerStats.I) PlayerStats.I.Refresh();   // прибавка к кубику сразу меняет характеристики
        OnBuffsChanged?.Invoke();
    }

    // Открытые баффы: хоть раз взятые в любом забеге. Хранятся навсегда (PlayerPrefs)
    const string UnlockKey = "buff_unlocked_";
    public static bool IsUnlocked(BuffSO b) => b && PlayerPrefs.GetInt(UnlockKey + b.name, 0) == 1;
    public static void Unlock(BuffSO b)
    {
        if (!b || IsUnlocked(b)) return;
        PlayerPrefs.SetInt(UnlockKey + b.name, 1);
        PlayerPrefs.Save();
    }

    // Уже взятый бафф — подарок НПС. Если сейчас не забег (лобби), он доживёт до начала следующего забега
    public void MarkGift(BuffSO b)
    {
        if (!b) return;
        bool inRun = RunManager.I && RunManager.I.CurrentBranch >= 0;
        if (!inRun) giftsForNextRun.Add(b);
    }

    // Новый забег: все баффы и бонусы снимаются (подарки из лобби остаются на этот забег)
    public void ResetRun()
    {
        buffs.Clear();
        hpBonus = attackBonus = speedBonus = 0;
        rerollsPerRoom = 0;
        weaponBonus = 0f;
        healBonus = 0f;
        phoenixUsed = 0;
        // подарки НПС из лобби — в этот забег, потом они кончаются
        var gifts = new List<BuffSO>(giftsForNextRun);
        giftsForNextRun.Clear();
        foreach (var g in gifts) AddBuff(g);
        if (PlayerStats.I) PlayerStats.I.Refresh();
        OnBuffsChanged?.Invoke();
    }
}
