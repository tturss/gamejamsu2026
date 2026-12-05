using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD героини (слева вверху): имя, HP текстом, ATK и SPD, иконка выбранного оружия.
// Полоска здоровья и портрет — в HealthBarUI.
public class PlayerHUD : MonoBehaviour
{
    [Tooltip("Имя героини над полоской здоровья")]
    public string playerName = "PLACEHOLDER";
    public TMP_Text nameText;
    [Tooltip("«HP : 10»")]
    public TMP_Text hpText;
    [Tooltip("«ATK : 10   SPD : 10» под полоской")]
    public TMP_Text statsText;
    [Tooltip("Иконка оружия (картинка берётся из WeaponSO → Icon)")]
    public Image weaponIcon;
    [Tooltip("Название оружия текстом (можно оставить пустым)")]
    public TMP_Text weaponText;
    [Tooltip("Ульта текстом (можно оставить пустым — ульты показывает UltimateBarUI)")]
    public TMP_Text ultText;

    void Update()
    {
        var st = PlayerStats.I;
        if (nameText) nameText.text = TextStub.Clean(playerName);
        if (st)
        {
            var hp = st.GetComponent<Health>();
            if (hpText) hpText.text = "HP : " + Mathf.CeilToInt(hp.Current);
            if (statsText) statsText.text = "ATK : " + st.Attack + "     SPD : " + st.Speed;
        }
        var pc = PlayerCombat.I;
        var w = pc ? pc.Weapon : null;
        if (weaponIcon)
        {
            weaponIcon.enabled = w && w.icon;
            if (w && w.icon) weaponIcon.sprite = w.icon;
        }
        if (weaponText && w)
        {
            float bonus = RunState.I ? RunState.I.weaponBonus : 0f;
            float dmg = (st ? st.Attack : 10) * w.damageScale + bonus;
            string wname = TextStub.Clean(w.displayName);   // имя-заглушку не показываем
            weaponText.text = (wname.Length > 0 ? wname + "   " : "") + "DMG " + Mathf.RoundToInt(dmg);
        }
        var pu = PlayerUltimate.I;
        if (ultText)
        {
            if (!pu || !pu.Ult) ultText.text = "";
            else
            {
                float cd = pu.CooldownLeft(pu.Ult);
                ultText.text = "Q  " + TextStub.Clean(pu.Ult.displayName) + "   " + (pu.Current + 1) + "/" + pu.owned.Count + "   " + (cd > 0f ? cd.ToString("0.0") : "OK");
            }
        }
    }
}
