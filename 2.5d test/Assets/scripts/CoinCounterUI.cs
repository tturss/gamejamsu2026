using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Счётчик монеток на экране: значок монетки и «2/5» (сколько в кармане / сколько всего спрятано).
// Пока не найдено ни одной монетки, счётчик спрятан — чтобы игрок сам догадался, что их можно искать.
public class CoinCounterUI : MonoBehaviour
{
    [Tooltip("Весь счётчик (значок + текст)")]
    public GameObject root;
    public TMP_Text countText;
    public Image icon;
    [Tooltip("Показывать «0/5», даже если ещё ничего не найдено")]
    public bool showWhenEmpty = false;
    [Tooltip("Насколько значок «подпрыгивает», когда подобрали монетку")]
    public float punchScale = 1.35f;

    float punch;

    void OnEnable()
    {
        CoinBank.OnChanged += Changed;
        Refresh();
    }

    void OnDisable() => CoinBank.OnChanged -= Changed;

    void Changed()
    {
        punch = 1f;
        Refresh();
    }

    void Refresh()
    {
        if (countText) countText.text = CoinBank.Count + "/" + CoinBank.Total;
        if (root) root.SetActive(showWhenEmpty || CoinBank.Found > 0);
    }

    void Update()
    {
        if (!icon || punch <= 0f) return;
        punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 3f);
        icon.transform.localScale = Vector3.one * Mathf.Lerp(1f, punchScale, punch);
    }
}
