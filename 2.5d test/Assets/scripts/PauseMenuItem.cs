// Один пункт меню паузы: надпись (или картинка-кнопка) и действие
[System.Serializable]
public class PauseMenuItem
{
    public string label = "PLACEHOLDER";
    [UnityEngine.Tooltip("Картинка кнопки. Пусто — вместо неё пишется надпись label")]
    public UnityEngine.Sprite sprite;
    [UnityEngine.Tooltip("Ручной сдвиг этой кнопки, пиксели (чтобы столбик выглядел разложенным руками, а не по линейке)")]
    public UnityEngine.Vector2 offset;
    [UnityEngine.Tooltip("Ручной наклон этой кнопки, градусы (плюс — против часовой)")]
    public float tilt;
    public MenuAction action = MenuAction.None;
}
