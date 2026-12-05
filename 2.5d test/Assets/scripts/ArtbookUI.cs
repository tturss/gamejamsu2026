using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Мини-артбук в панели Extras главного меню: картинка, стрелки «назад / вперёд», номер страницы.
// Листать — кнопками, стрелками ← → или A / D.
public class ArtbookUI : MonoBehaviour
{
    [Tooltip("Картинки артбука по порядку")]
    public Sprite[] pages;
    public Image view;
    public Button prevButton;
    public Button nextButton;
    [Tooltip("Надпись «1 / 11» (можно оставить пустым)")]
    public TMP_Text counter;

    int index;

    void Awake()
    {
        if (prevButton) prevButton.onClick.AddListener(() => Show(index - 1));
        if (nextButton) nextButton.onClick.AddListener(() => Show(index + 1));
    }

    void OnEnable() => Show(0);

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Show(index - 1);
        if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Show(index + 1);
    }

    void Show(int i)
    {
        if (pages == null || pages.Length == 0 || !view) return;
        index = (i % pages.Length + pages.Length) % pages.Length;   // по кругу
        view.sprite = pages[index];
        view.preserveAspect = true;
        if (counter) counter.text = (index + 1) + " / " + pages.Length;
    }
}
