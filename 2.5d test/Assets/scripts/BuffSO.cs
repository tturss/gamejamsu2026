using UnityEngine;

// Один бафф: картинка, название, описание и что он делает.
// Создать: Project → правый клик → Create → Game → Buff.
[CreateAssetMenu(menuName = "Game/Buff")]
public class BuffSO : ScriptableObject
{
    [Tooltip("Название в книге баффов")]
    public string title = "PLACEHOLDER";
    [TextArea(2, 5), Tooltip("Описание под названием")]
    public string description = "PLACEHOLDER";
    public Sprite icon;
    [Tooltip("Набор: общий, для перчаток / посоха / меча или прибавка к характеристике")]
    public BuffGroup group;
    public BuffKind kind;
    [Tooltip("Для прибавки к характеристике: на сколько (обычно 2). Остальным баффам не нужно")]
    public int amount = 2;
}
