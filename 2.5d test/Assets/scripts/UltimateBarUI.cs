using UnityEngine;
using UnityEngine.UI;

// Ульты внизу справа: птички по слотам (1, 2, 3, 4). Выбранная — крупнее и ярче,
// на перезарядке поверх птички темнеет «часы» (Image Type = Filled, Radial 360).
// Во время диалога птички прячутся.
public class UltimateBarUI : MonoBehaviour
{
    CanvasGroup group;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (!group) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
    }

    [Tooltip("Картинки птичек по слотам 1, 2, 3, 4")]
    public Image[] slots = new Image[3];
    [Tooltip("Тёмные накладки перезарядки поверх птичек (Filled)")]
    public Image[] cooldowns = new Image[3];
    [Tooltip("Во сколько раз выбранная птичка крупнее")]
    public float selectedScale = 1.2f;
    [Tooltip("Цвет невыбранных птичек")]
    public Color unselectedColor = new Color(1f, 1f, 1f, 0.5f);

    void Update()
    {
        if (group) group.alpha = DialogueUI.IsOpen ? 0f : 1f;
        var pu = PlayerUltimate.I;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            var cd = cooldowns != null && i < cooldowns.Length ? cooldowns[i] : null;
            var u = pu && i < pu.owned.Count ? pu.owned[i] : null;
            if (slot) slot.enabled = u;
            if (cd) cd.enabled = u;
            if (!u) continue;
            bool selected = i == pu.Current;
            if (slot)
            {
                slot.sprite = u.birdSprite;
                slot.color = selected ? Color.white : unselectedColor;
                slot.rectTransform.localScale = Vector3.one * (selected ? selectedScale : 1f);
            }
            if (cd)
            {
                cd.sprite = u.birdSprite;
                cd.fillAmount = u.cooldown > 0f ? pu.CooldownLeft(u) / u.cooldown : 0f;
                cd.rectTransform.localScale = Vector3.one;   // накладка — дочерний объект птички
            }
        }
    }
}
