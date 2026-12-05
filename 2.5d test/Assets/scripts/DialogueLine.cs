using UnityEngine;

// Одна реплика: кто говорит, его портрет и текст
[System.Serializable]
public class DialogueLine
{
    public string speakerName = "PLACEHOLDER";
    [Tooltip("Портрет говорящего (можно оставить пустым — останется прошлый)")]
    public Sprite portrait;
    [Tooltip("Портрет справа (обычно героиня) или слева (собеседник)")]
    public bool portraitOnRight = false;
    [TextArea(2, 5)]
    public string text = "PLACEHOLDER";
}
