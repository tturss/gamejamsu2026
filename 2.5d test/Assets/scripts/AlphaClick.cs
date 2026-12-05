using UnityEngine;
using UnityEngine.UI;

// Клик по прозрачной части картинки кнопки проходит насквозь (кнопки нарисованы с пустыми полями).
// Для картинки должна быть включена галочка Read/Write в настройках импорта.
[RequireComponent(typeof(Image))]
public class AlphaClick : MonoBehaviour
{
    [Range(0f, 1f), Tooltip("Пиксели прозрачнее этого не ловят клик")]
    public float threshold = 0.1f;

    void Awake()
    {
        GetComponent<Image>().alphaHitTestMinimumThreshold = threshold;
    }
}
