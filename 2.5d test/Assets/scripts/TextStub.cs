// Тексты-заглушки (PLACEHOLDER) остаются в данных, пока команда не напишет настоящие,
// но игроку на экране их не показываем: реплика пропускается, надпись остаётся пустой.
public static class TextStub
{
    public const string Mark = "PLACEHOLDER";

    // пусто или заглушка
    public static bool Is(string s) => string.IsNullOrWhiteSpace(s) || s.TrimStart().StartsWith(Mark);

    // текст для экрана: заглушка — пустая строка, у настоящего текста срезаем лишние пробелы и переносы по краям
    public static string Clean(string s) => Is(s) ? "" : s.Trim();
}
