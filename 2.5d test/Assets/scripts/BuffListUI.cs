using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Взятые баффы в HUD: иконки столбиком вниз под иконкой оружия.
// Один и тот же бафф несколько раз — одна иконка с «x2», «x3».
public class BuffListUI : MonoBehaviour
{
    [Tooltip("Образец иконки (Image, внутри надпись-счётчик). Сам скрыт")]
    public Image iconTemplate;
    [Tooltip("Расстояние между иконками сверху вниз, пиксели")]
    public float spacing = 74f;
    [Tooltip("Сколько иконок в столбике, дальше — новый столбик правее")]
    public int perColumn = 7;
    [Tooltip("Расстояние между столбиками, пиксели")]
    public float columnSpacing = 80f;

    readonly List<Image> icons = new List<Image>();
    RunState subscribed;

    void Start()
    {
        if (iconTemplate) iconTemplate.gameObject.SetActive(false);
        Rebuild();
    }

    void Update()
    {
        // RunState может появиться позже — подписываемся, как только он есть
        if (RunState.I && subscribed != RunState.I)
        {
            if (subscribed) subscribed.OnBuffsChanged -= Rebuild;
            subscribed = RunState.I;
            subscribed.OnBuffsChanged += Rebuild;
            Rebuild();
        }
    }

    void OnDestroy()
    {
        if (subscribed) subscribed.OnBuffsChanged -= Rebuild;
    }

    void Rebuild()
    {
        foreach (var i in icons) if (i) Destroy(i.gameObject);
        icons.Clear();
        var r = RunState.I;
        if (!r || !iconTemplate) return;

        var unique = new List<BuffSO>();
        foreach (var b in r.buffs) if (b && !unique.Contains(b)) unique.Add(b);
        for (int k = 0; k < unique.Count; k++)
        {
            var img = Instantiate(iconTemplate, transform);
            img.gameObject.SetActive(true);
            img.name = "Buff_" + unique[k].name;
            img.sprite = unique[k].icon;
            var rt = img.rectTransform;
            rt.anchoredPosition = new Vector2(k / perColumn * columnSpacing, -(k % perColumn) * spacing);
            int n = r.Stacks(unique[k]);
            var count = img.GetComponentInChildren<TMP_Text>(true);
            if (count) count.text = n > 1 ? "x" + n : "";
            icons.Add(img);
        }
    }
}
