using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Builds the game's screen panels in code: cards, text, icons and buttons placed with anchors, so a panel fits any
/// screen shape inside the safe area. The shapes and the font come from <see cref="UiTheme"/>; the colours are here,
/// so every panel matches.
/// </summary>
public static class UiBuilder
{
    /// <summary>
    /// Dark green of the HUD and of text on light cards (1F3A2E).
    /// </summary>
    public static readonly Color forest = new Color(0.122f, 0.227f, 0.180f, 1f);

    /// <summary>
    /// Yellow of the titles and the main buttons (F4C430).
    /// </summary>
    public static readonly Color lemon = new Color(0.957f, 0.769f, 0.188f, 1f);

    /// <summary>
    /// Warm white of the cards (FFF6E0).
    /// </summary>
    public static readonly Color cream = new Color(1f, 0.965f, 0.878f, 1f);

    /// <summary>
    /// A shade darker than the cards, for boxes on them and for the less important buttons (EADFC2).
    /// </summary>
    public static readonly Color sand = new Color(0.918f, 0.875f, 0.761f, 1f);

    /// <summary>
    /// Green for things that are on or done (4FA66B).
    /// </summary>
    public static readonly Color leaf = new Color(0.310f, 0.651f, 0.420f, 1f);

    /// <summary>
    /// Red for hearts, losses and warnings (E5483F).
    /// </summary>
    public static readonly Color tomato = new Color(0.898f, 0.282f, 0.247f, 1f);

    /// <summary>
    /// Blue of everything about power-ups (3FC1E0).
    /// </summary>
    public static readonly Color sky = new Color(0.247f, 0.757f, 0.878f, 1f);

    /// <summary>
    /// How far the face of a button stands above its darker edge, in canvas units.
    /// </summary>
    public const float buttonDepth = 12f;

    /// <summary>
    /// The same colour with another opacity.
    /// </summary>
    public static Color WithAlpha(this Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    /// <summary>
    /// Goes from 0 to 1 as <paramref name="t"/> does, shooting a little past 1 before it settles.
    /// </summary>
    public static float Spring(float t)
    {
        const float overshoot = 1.70158f;
        float back = Mathf.Clamp01(t) - 1f;
        return 1f + (overshoot + 1f) * back * back * back + overshoot * back * back;
    }

    /// <summary>
    /// An empty box stretched between two anchor points of its parent, given as fractions of the parent's size.
    /// </summary>
    public static GameObject NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect.gameObject;
    }

    /// <summary>
    /// Gives a box a fixed size in canvas units, hung from one point of its parent.
    /// </summary>
    public static T Fix<T>(this T component, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size) where T : Component
    {
        var rect = (RectTransform)component.transform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return component;
    }

    /// <summary>
    /// A square-cornered box filled with one colour.
    /// </summary>
    public static Image NewImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color, bool takesTaps = false)
    {
        var image = NewRect(name, parent, anchorMin, anchorMax).AddComponent<Image>();
        image.color = color;
        image.raycastTarget = takesTaps;
        return image;
    }

    /// <summary>
    /// A box with round corners. <paramref name="cornerScale"/> makes the corners larger or smaller.
    /// </summary>
    public static Image NewPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color, bool takesTaps = false, float cornerScale = 1f)
    {
        return Frame(NewImage(name, parent, anchorMin, anchorMax, color, takesTaps), UiTheme.current.panel, cornerScale);
    }

    /// <summary>
    /// A box with fully round ends.
    /// </summary>
    public static Image NewPill(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color, bool takesTaps = false)
    {
        var image = Frame(NewImage(name, parent, anchorMin, anchorMax, color, takesTaps), UiTheme.current.pill, 1f);
        image.gameObject.AddComponent<RoundEnds>();
        return image;
    }

    static Image Frame(Image image, Sprite sprite, float cornerScale)
    {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.01f, cornerScale);
        return image;
    }

    /// <summary>
    /// A full-screen layer that dims the game and takes every tap, with a card on it that springs in when the
    /// layer is switched on. Returns the layer; <paramref name="card"/> is what to build on.
    /// </summary>
    public static GameObject NewScreen(string name, Transform parent, Vector2 cardMin, Vector2 cardMax, out RectTransform card)
    {
        var layer = NewImage(name, parent, Vector2.zero, Vector2.one, forest.WithAlpha(0.62f), true);

        // Past the safe area, so no bright strip is left beside a camera hole.
        layer.rectTransform.offsetMin = Vector2.one * -400f;
        layer.rectTransform.offsetMax = Vector2.one * 400f;
        var inside = NewRect("Content", layer.transform, Vector2.zero, Vector2.one);
        ((RectTransform)inside.transform).offsetMin = Vector2.one * 400f;
        ((RectTransform)inside.transform).offsetMax = Vector2.one * -400f;

        card = (RectTransform)NewRect(name + " Card", inside.transform, cardMin, cardMax).transform;
        var shadow = NewImage("Shadow", card, Vector2.zero, Vector2.one, Color.black.WithAlpha(0.35f));
        shadow.sprite = UiTheme.current.shadow;
        shadow.type = Image.Type.Sliced;
        shadow.rectTransform.offsetMin = new Vector2(-34f, -54f);
        shadow.rectTransform.offsetMax = new Vector2(34f, 18f);
        NewPanel("Card Face", card, Vector2.zero, Vector2.one, cream, true, 1.4f);

        layer.gameObject.AddComponent<CanvasGroup>();
        layer.gameObject.AddComponent<UiPanel>().SetCard(card);
        return layer.gameObject;
    }

    /// <summary>
    /// An icon of the theme, kept in proportion inside its box.
    /// </summary>
    public static Image NewIcon(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string icon, Color color)
    {
        var image = NewImage(name, parent, anchorMin, anchorMax, color);
        image.sprite = UiTheme.current.Icon(icon);
        image.preserveAspect = true;
        return image;
    }

    /// <summary>
    /// Text that shrinks to fit its box, so the same panel reads on a narrow phone and a wide tablet.
    /// It never takes taps, so a label never hides its button.
    /// </summary>
    public static TextMeshProUGUI NewText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string content, float maxSize, Color color, TextAlignmentOptions alignment)
    {
        var text = NewRect(name, parent, anchorMin, anchorMax).AddComponent<TextMeshProUGUI>();
        text.font = UiTheme.current.font;
        text.text = content;
        text.color = color;
        text.alignment = alignment;
        text.enableAutoSizing = true;
        text.fontSizeMin = 16f;
        text.fontSizeMax = maxSize;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>
    /// Puts a dark edge around a text, so it reads over any camera picture.
    /// </summary>
    public static T Outlined<T>(this T text) where T : TMP_Text
    {
        text.fontSharedMaterial = UiTheme.current.outlinedText;
        return text;
    }

    /// <summary>
    /// A button with a face on a darker edge, which sinks while it is pressed, and a centred label.
    /// The label object is named after the button with " Label" added.
    /// </summary>
    public static Button NewButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string label, Color fill, Color labelColor, float maxSize, UnityAction onClick, string icon = null)
    {
        var button = NewButtonBase(name, parent, anchorMin, anchorMax, fill, onClick, out var face);
        if (icon != null)
        {
            // The icon's box is as wide as the button is high, at the left end.
            var image = NewIcon("Icon", face, new Vector2(0f, 0.2f), new Vector2(0f, 0.8f), icon, labelColor);
            image.rectTransform.pivot = new Vector2(0f, 0.5f);
            image.rectTransform.offsetMin = new Vector2(44f, image.rectTransform.offsetMin.y);
            image.rectTransform.offsetMax = new Vector2(124f, image.rectTransform.offsetMax.y);
        }

        var text = NewText(LabelName(name), face, new Vector2(0f, 0.1f), new Vector2(1f, 0.9f), label, maxSize, labelColor, TextAlignmentOptions.Center);

        // Clear of the icon, and of the round ends.
        text.rectTransform.offsetMin = new Vector2(icon != null ? 140f : 36f, text.rectTransform.offsetMin.y);
        text.rectTransform.offsetMax = new Vector2(icon != null ? -48f : -36f, text.rectTransform.offsetMax.y);
        return button;
    }

    /// <summary>
    /// A round button with only an icon on it.
    /// </summary>
    public static Button NewIconButton(string name, Transform parent, string icon, Color fill, Color iconColor, UnityAction onClick)
    {
        var button = NewButtonBase(name, parent, Vector2.zero, Vector2.one, fill, onClick, out var face);
        NewIcon("Icon", face, new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.78f), icon, iconColor);
        return button;
    }

    static Button NewButtonBase(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color fill, UnityAction onClick, out Transform face)
    {
        var edge = Color.Lerp(fill, Color.black, 0.28f).WithAlpha(fill.a);
        var image = NewPill(name, parent, anchorMin, anchorMax, edge, true);
        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (onClick != null)
            button.onClick.AddListener(onClick);

        var faceImage = NewPill("Face", image.transform, Vector2.zero, Vector2.one, fill);
        faceImage.rectTransform.offsetMin = new Vector2(0f, buttonDepth);
        image.gameObject.AddComponent<UiButton>().SetFace(faceImage.rectTransform, buttonDepth);
        face = faceImage.transform;
        return button;
    }

    /// <summary>
    /// Changes the colour of a button made here, its darker edge included.
    /// </summary>
    public static void SetButtonColor(Button button, Color fill)
    {
        button.GetComponent<Image>().color = Color.Lerp(fill, Color.black, 0.28f).WithAlpha(fill.a);
        button.transform.Find("Face").GetComponent<Image>().color = fill;
    }

    /// <summary>
    /// Name of the label object that <see cref="NewButton"/> makes for a button with this name.
    /// </summary>
    public static string LabelName(string buttonName)
    {
        return buttonName.EndsWith(" Button") ? buttonName.Substring(0, buttonName.Length - 7) + " Label" : buttonName + " Label";
    }
}
