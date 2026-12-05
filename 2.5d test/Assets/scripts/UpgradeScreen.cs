using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Панель выбора одного из трёх улучшений. Пока открыта, игра на паузе.
public class UpgradeScreen : MonoBehaviour
{
    public UpgradeSO[] pool;
    public Button[] buttons;
    public TMP_Text[] labels;

    Action onDone;
    readonly List<UpgradeSO> shown = new List<UpgradeSO>();

    public void Show(Action done)
    {
        onDone = done;
        var s = RunState.I;
        var candidates = new List<UpgradeSO>();
        foreach (var u in pool) if (u && !u.IsUseless(s)) candidates.Add(u);

        shown.Clear();
        for (int k = 0; k < buttons.Length && candidates.Count > 0; k++)
        {
            var pick = WeightedPick(candidates);
            candidates.Remove(pick);
            shown.Add(pick);
        }

        for (int k = 0; k < buttons.Length; k++)
        {
            bool on = k < shown.Count;
            buttons[k].gameObject.SetActive(on);
            buttons[k].onClick.RemoveAllListeners();
            if (!on) continue;
            int idx = k;
            buttons[k].onClick.AddListener(() => Pick(idx));
            if (k < labels.Length) labels[k].text = "<b>" + shown[k].title + "</b>\n<size=70%>" + shown[k].description + "</size>";
        }

        if (shown.Count == 0) { done?.Invoke(); return; }   // нечего предложить — сразу дальше
        gameObject.SetActive(true);
        Time.timeScale = 0f;
    }

    static UpgradeSO WeightedPick(List<UpgradeSO> list)
    {
        float total = 0; foreach (var u in list) total += Mathf.Max(0.01f, u.weight);
        float r = UnityEngine.Random.value * total;
        foreach (var u in list) { r -= Mathf.Max(0.01f, u.weight); if (r <= 0) return u; }
        return list[list.Count - 1];
    }

    void Pick(int i)
    {
        shown[i].Apply(RunState.I);
        gameObject.SetActive(false);
        Time.timeScale = 1f;
        var d = onDone; onDone = null;
        d?.Invoke();
    }
}
