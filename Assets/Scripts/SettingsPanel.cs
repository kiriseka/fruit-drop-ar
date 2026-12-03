using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The settings, opened from the home screen and from the pause menu: switches for music, sound and vibration, and
/// who made what the game uses. Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class SettingsPanel : MonoBehaviour
{
    const string k_Credits =
        "Fruit Drop AR v{0}\n" +
        "Made with Unity and AR Foundation\n" +
        "Font: Fredoka, © The Fredoka Project Authors, SIL Open Font License 1.1";

    class Switch
    {
        public Func<bool> isOn;
        public Button button;
        public RectTransform knob;
        public Image track;
        public TMP_Text state;
        public float shown;
    }

    readonly Switch[] m_Switches = new Switch[3];
    GameObject m_Panel;

    /// <summary>
    /// True while the settings are open.
    /// </summary>
    public bool isShowing => m_Panel != null && m_Panel.activeSelf;

    void Awake()
    {
        m_Panel = UiBuilder.NewScreen("Settings", transform, new Vector2(0.06f, 0.22f), new Vector2(0.94f, 0.80f), out var card);
        UiBuilder.NewText("Settings Title", card, new Vector2(0.18f, 0.86f), new Vector2(0.82f, 0.96f), "Settings", 84f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_Switches[0] = NewSwitch(card, 0, "Music", "Music", () => GameSettings.musicOn, on => GameSettings.musicOn = on);
        m_Switches[1] = NewSwitch(card, 1, "Sound", "Sound", () => GameSettings.soundOn, on => GameSettings.soundOn = on);
        m_Switches[2] = NewSwitch(card, 2, "Vibration", "Vibration", () => GameSettings.vibrationOn, on => GameSettings.vibrationOn = on);
        UiBuilder.NewText("Credits Text", card, new Vector2(0.08f, 0.20f), new Vector2(0.92f, 0.36f), string.Format(k_Credits, Application.version), 32f, UiBuilder.forest.WithAlpha(0.75f), TextAlignmentOptions.Center);
        UiBuilder.NewButton("Settings Done Button", card, new Vector2(0.20f, 0.05f), new Vector2(0.80f, 0.17f), "Done", UiBuilder.lemon, UiBuilder.forest, 64f, Close);
        m_Panel.SetActive(false);
    }

    // The whole row is the button, so it is easy to hit.
    static Switch NewSwitch(Transform card, int row, string name, string icon, Func<bool> isOn, Action<bool> set)
    {
        float top = 0.83f - row * 0.155f;
        var button = UiBuilder.NewButton($"{name} Button", card, new Vector2(0.07f, top - 0.135f), new Vector2(0.93f, top), "", UiBuilder.sand, UiBuilder.forest, 56f, () => set(!isOn()), icon);
        var face = button.transform.Find("Face");
        var label = face.Find(UiBuilder.LabelName($"{name} Button")).GetComponent<TMP_Text>();
        label.text = name;
        label.alignment = TextAlignmentOptions.Left;
        label.rectTransform.anchorMax = new Vector2(0.60f, 0.9f);
        label.rectTransform.offsetMax = new Vector2(0f, label.rectTransform.offsetMax.y);
        var state = UiBuilder.NewText($"{name} State", face, new Vector2(0.60f, 0.2f), new Vector2(0.74f, 0.8f), "", 40f, UiBuilder.forest.WithAlpha(0.75f), TextAlignmentOptions.Right);
        var right = new Vector2(1f, 0.5f);
        var track = UiBuilder.NewPill("Track", face, right, right, UiBuilder.leaf).Fix(right, right, new Vector2(-34f, 0f), new Vector2(132f, 72f));
        var left = new Vector2(0f, 0.5f);
        var knob = UiBuilder.NewImage("Knob", track.transform, left, left, Color.white).Fix(left, Vector2.one * 0.5f, Vector2.zero, Vector2.one * 58f);
        knob.sprite = UiTheme.current.circle;
        return new Switch { isOn = isOn, button = button, knob = knob.rectTransform, track = track, state = state };
    }

    void OnDisable()
    {
        Close();
    }

    public void Open()
    {
        foreach (var item in m_Switches)
            item.shown = item.isOn() ? 1f : 0f;

        Apply();
        m_Panel.transform.SetAsLastSibling();
        m_Panel.SetActive(true);
        BackStack.Opened(Close);
    }

    public void Close()
    {
        if (m_Panel != null)
            m_Panel.SetActive(false);

        BackStack.Closed(Close);
    }

    void Update()
    {
        if (!isShowing)
            return;

        foreach (var item in m_Switches)
            item.shown = Mathf.MoveTowards(item.shown, item.isOn() ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);

        Apply();
    }

    void Apply()
    {
        foreach (var item in m_Switches)
        {
            item.knob.anchoredPosition = new Vector2(Mathf.Lerp(36f, 96f, item.shown), 0f);
            item.track.color = Color.Lerp(UiBuilder.forest.WithAlpha(0.35f), UiBuilder.leaf, item.shown);
            item.state.text = item.isOn() ? "On" : "Off";
        }
    }
}
