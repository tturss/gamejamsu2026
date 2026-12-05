using UnityEngine;

// Диалоги босса. Вешается на префаб босса, чтобы разговор переезжал вместе с ним в любую сцену.
// Обычный босс (Boss1, Boss2…): комната EncounterRoom берёт отсюда разговор при входе на арену
// и после победы, если в самой комнате поля диалогов пустые.
// Брат (BrotherBoss): вступление играет, когда героиня подходит, бой начинается после разговора.
public class BossDialogue : MonoBehaviour
{
    [Tooltip("Разговор, когда героиня заходит на арену (пусто = без слов)")]
    public DialogueSO introDialogue;
    [Tooltip("Разговор после победы над боссом (пусто = без слов)")]
    public DialogueSO defeatDialogue;

    // ищет диалоги босса среди префабов комнаты
    public static BossDialogue FindIn(GameObject[] prefabs)
    {
        if (prefabs == null) return null;
        foreach (var p in prefabs)
            if (p && p.TryGetComponent(out BossDialogue d)) return d;
        return null;
    }
}
