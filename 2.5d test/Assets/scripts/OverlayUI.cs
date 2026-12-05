using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Помощник для мини-игр (шифр, кубик): собирает экран поверх игры прямо из кода,
// поэтому мини-игре не нужен готовый интерфейс в сцене — она работает в любой сцене.
public static class OverlayUI
{
    // новый экран поверх всего (1920×1080) с затемнением фона
    public static RectTransform CreateCanvas(string name, int sortingOrder, float dim)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)go.transform;
        var bg = Image(root, "Dim", null, new Color(0f, 0f, 0f, dim));
        Stretch(bg.rectTransform);
        return root;
    }

    public static Image Image(Transform parent, string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        img.preserveAspect = true;
        return img;
    }

    public static TMP_Text Text(Transform parent, string name, TMP_FontAsset font, float size, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.outlineWidth = 0.2f;
        t.outlineColor = new Color32(0, 0, 0, 200);
        Place(t.rectTransform, pos, box);
        t.text = "";
        return t;
    }

    // цвет надписи на нарисованной кнопке (как в главном меню)
    public static readonly Color InkColor = new Color(0.1f, 0.09f, 0.09f);

    // кнопка с надписью; sprite — нарисованная кнопка (ALL BUTTONS), пусто — тёмный прямоугольник
    public static Button Button(Transform parent, string name, TMP_FontAsset font, string label, Vector2 pos, Vector2 box, Sprite sprite = null)
    {
        var img = Image(parent, name, sprite, sprite ? Color.white : new Color(0.15f, 0.15f, 0.2f, 0.9f));
        img.preserveAspect = false;
        img.raycastTarget = true;
        Place(img.rectTransform, pos, box);
        var b = img.gameObject.AddComponent<Button>();
        var t = Text(img.transform, "Label", font, 40f, Vector2.zero, box);
        if (sprite) { t.color = InkColor; t.outlineWidth = 0f; }
        t.text = label;
        return b;
    }

    // поле ввода текста
    // sprite — нарисованная подложка (ALL BUTTONS), пусто — белый прямоугольник
    public static TMP_InputField Input(Transform parent, TMP_FontAsset font, Vector2 pos, Vector2 box, string placeholder, Sprite sprite = null)
    {
        var bg = Image(parent, "Input", sprite, sprite ? Color.white : new Color(1f, 1f, 1f, 0.92f));
        bg.preserveAspect = false;
        bg.raycastTarget = true;
        Place(bg.rectTransform, pos, box);
        var field = bg.gameObject.AddComponent<TMP_InputField>();

        var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        area.transform.SetParent(bg.transform, false);
        var areaRt = (RectTransform)area.transform;
        Stretch(areaRt);
        areaRt.offsetMin = new Vector2(20f, 8f); areaRt.offsetMax = new Vector2(-20f, -8f);

        var ph = Text(area.transform, "Placeholder", font, 44f, Vector2.zero, box);
        Stretch(ph.rectTransform);
        ph.text = placeholder;
        ph.color = new Color(0.4f, 0.4f, 0.4f, 0.8f);
        ph.outlineWidth = 0f;
        var txt = Text(area.transform, "Text", font, 44f, Vector2.zero, box);
        Stretch(txt.rectTransform);
        txt.color = InkColor;
        txt.outlineWidth = 0f;
        txt.textWrappingMode = TextWrappingModes.NoWrap;

        field.textViewport = areaRt;
        field.textComponent = txt;
        field.placeholder = ph;
        if (font) field.fontAsset = font;
        field.pointSize = 44f;
        field.characterLimit = 20;
        return field;
    }

    public static void Place(RectTransform rt, Vector2 pos, Vector2 box)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // прячет остальной интерфейс (полоски здоровья и т.д.); вернуть — ShowCanvases
    public static List<Canvas> HideOtherCanvases(GameObject except)
    {
        var hidden = new List<Canvas>();
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            if (c.isRootCanvas && c.enabled && c.gameObject != except) { c.enabled = false; hidden.Add(c); }
        return hidden;
    }

    public static void ShowCanvases(List<Canvas> hidden)
    {
        if (hidden == null) return;
        foreach (var c in hidden) if (c) c.enabled = true;
        hidden.Clear();
    }
}
