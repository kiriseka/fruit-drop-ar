using TMPro;
using UnityEngine;

/// <summary>
/// The look of the interface: the font, the stretchable frames and the icons. <see cref="UiBuilder"/> reads it for
/// everything it builds, so a change here reaches every screen at once. The asset lives in a Resources folder,
/// because the screens are built in code and have nowhere to keep a reference to it.
/// Made by <b>Fruit Drop > Build UI Theme</b>.
/// </summary>
public class UiTheme : ScriptableObject
{
    [SerializeField]
    [Tooltip("Font of every text in the game.")]
    TMP_FontAsset m_Font;

    [SerializeField]
    [Tooltip("Material of text that stands over the camera picture: the font's own with a dark edge. A saved material, " +
        "because a build leaves out the outline when no asset uses it.")]
    Material m_OutlinedText;

    [SerializeField]
    [Tooltip("Rounded card, stretches without distorting its corners.")]
    Sprite m_Panel;

    [SerializeField]
    [Tooltip("Frame with fully round ends, for buttons and the bars of the HUD.")]
    Sprite m_Pill;

    [SerializeField]
    Sprite m_Circle;

    [SerializeField]
    Sprite m_Ring;

    [SerializeField]
    [Tooltip("Soft shadow that goes under a card.")]
    Sprite m_Shadow;

    [SerializeField]
    [Tooltip("Colour closing in from the edges of the screen, clear in the middle.")]
    Sprite m_EdgeGlow;

    [SerializeField]
    [Tooltip("Every icon, found by its name without the 'Icon' in front.")]
    Sprite[] m_Icons;

    static UiTheme s_Current;

    /// <summary>
    /// The theme in use, loaded the first time it is asked for.
    /// </summary>
    public static UiTheme current
    {
        get
        {
            if (s_Current == null)
                s_Current = Resources.Load<UiTheme>("UiTheme");

            return s_Current;
        }
    }

    public TMP_FontAsset font => m_Font;
    public Material outlinedText => m_OutlinedText;
    public Sprite panel => m_Panel;
    public Sprite pill => m_Pill;
    public Sprite circle => m_Circle;
    public Sprite ring => m_Ring;
    public Sprite shadow => m_Shadow;
    public Sprite edgeGlow => m_EdgeGlow;

    /// <summary>
    /// The icon with this name, such as "Play" for the sprite IconPlay, or null when there is none.
    /// </summary>
    public Sprite Icon(string iconName)
    {
        foreach (var icon in m_Icons)
        {
            if (icon != null && icon.name == "Icon" + iconName)
                return icon;
        }

        Debug.LogWarning($"[UiTheme] No icon called {iconName}");
        return null;
    }
}
