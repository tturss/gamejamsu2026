using UnityEngine;

// Кусок разговора: реплики по очереди, в конце — варианты ответа или переход дальше.
// Ветки строятся так: у каждого варианта ответа своё поле Next с другим DialogueSO.
[CreateAssetMenu(menuName = "Game/Dialogue")]
public class DialogueSO : ScriptableObject
{
    public DialogueLine[] lines = { new DialogueLine() };

    [Header("После последней реплики")]
    [Tooltip("Варианты ответа (кнопки). Пусто = без выбора")]
    public DialogueChoice[] choices = new DialogueChoice[0];
    [Tooltip("Если вариантов нет: какой диалог идёт дальше (пусто = конец разговора)")]
    public DialogueSO next;
}
