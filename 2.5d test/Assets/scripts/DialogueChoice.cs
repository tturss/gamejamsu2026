using UnityEngine;

// Вариант ответа: текст на кнопке и куда он ведёт
[System.Serializable]
public class DialogueChoice
{
    public string text = "PLACEHOLDER";
    [Tooltip("Какой диалог начнётся после выбора (пусто = разговор закончится)")]
    public DialogueSO next;
}
