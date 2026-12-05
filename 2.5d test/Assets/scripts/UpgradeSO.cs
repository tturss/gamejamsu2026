using UnityEngine;

[CreateAssetMenu(menuName = "Game/Upgrade")]
public class UpgradeSO : ScriptableObject
{
    public string title = "PLACEHOLDER";
    [TextArea] public string description = "PLACEHOLDER";
    public UpgradeKind kind;
    public float amount = 1;
    [Tooltip("Вес выпадения: 1 = обычное, 0.3 = редкое")]
    public float weight = 1f;

    public const int MaxRerolls = 3;

    public void Apply(RunState s)
    {
        switch (kind)
        {
            case UpgradeKind.Reroll:       s.rerollsPerRoom = Mathf.Min(MaxRerolls, s.rerollsPerRoom + Mathf.RoundToInt(amount)); break;
            case UpgradeKind.HpBonus:      s.hpBonus += Mathf.RoundToInt(amount); break;
            case UpgradeKind.AttackBonus:  s.attackBonus += Mathf.RoundToInt(amount); break;
            case UpgradeKind.SpeedBonus:   s.speedBonus += Mathf.RoundToInt(amount); break;
            case UpgradeKind.WeaponDamage: s.weaponBonus += amount; break;
            case UpgradeKind.HealBonus:    s.healBonus += amount; break;
        }
        if (PlayerStats.I) PlayerStats.I.Refresh();   // бонус к кубу сразу меняет характеристики
    }

    // Улучшение уже ничего не даст — не показываем
    public bool IsUseless(RunState s) => kind == UpgradeKind.Reroll && s.rerollsPerRoom >= MaxRerolls;
}
