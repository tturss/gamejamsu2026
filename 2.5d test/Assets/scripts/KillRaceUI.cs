using TMPro;
using UnityEngine;

// Счёт гонки убийств с боссом (вверху экрана): «YOU 2 : 1 BOSS», номер волны, итог.
public class KillRaceUI : MonoBehaviour
{
    public static KillRaceUI I;

    [Tooltip("Панель со счётом (скрыта, пока нет боя с боссом)")]
    public GameObject root;
    public TMP_Text scoreText;
    public TMP_Text waveText;
    public TMP_Text messageText;

    void Awake()
    {
        I = this;
        Show(false);
    }

    void OnDestroy() { if (I == this) I = null; }

    public void Show(bool on)
    {
        if (root) root.SetActive(on);
        if (on && messageText) messageText.text = "";
    }

    public void Set(int you, int boss, int wave, int waves)
    {
        if (scoreText) scoreText.text = "YOU " + you + "  :  " + boss + " BOSS";
        if (waveText) waveText.text = "WAVE " + wave + "/" + waves;
    }

    // Произвольные строки (другие боссы): верхняя — крупно, нижняя — мельче
    public void SetLines(string top, string bottom)
    {
        if (scoreText) scoreText.text = TextStub.Clean(top);
        if (waveText) waveText.text = TextStub.Clean(bottom);
    }

    // заглушка (PLACEHOLDER) не показывается — строка остаётся пустой
    public void Message(string text)
    {
        if (messageText) messageText.text = TextStub.Clean(text);
    }
}
