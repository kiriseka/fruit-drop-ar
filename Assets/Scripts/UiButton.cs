using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Makes a button feel like one: its face sinks onto the darker edge below it while it is held, and springs back
/// when it is let go. Also tells the game's sound about every tap. Added by <see cref="UiBuilder"/>.
/// </summary>
[RequireComponent(typeof(Button))]
public class UiButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    const float k_PressSeconds = 0.06f;
    const float k_ReleaseSeconds = 0.14f;

    RectTransform m_Face;
    float m_Depth;
    float m_Pressed;
    bool m_Held;

    /// <summary>
    /// Called when any button of the game is pressed.
    /// </summary>
    public static event Action tapped;

    /// <summary>
    /// The part that moves, and how far it sinks, in canvas units.
    /// </summary>
    public void SetFace(RectTransform face, float depth)
    {
        m_Face = face;
        m_Depth = depth;
    }

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => tapped?.Invoke());
    }

    void OnDisable()
    {
        // A button often hides its own screen, and should not still be down when the screen comes back.
        m_Held = false;
        m_Pressed = 0f;
        Apply();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        m_Held = GetComponent<Button>().IsInteractable();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        m_Held = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        m_Held = false;
    }

    void Update()
    {
        float target = m_Held ? 1f : 0f;
        if (Mathf.Approximately(m_Pressed, target))
            return;

        m_Pressed = Mathf.MoveTowards(m_Pressed, target, Time.unscaledDeltaTime / (m_Held ? k_PressSeconds : k_ReleaseSeconds));
        Apply();
    }

    void Apply()
    {
        if (m_Face == null)
            return;

        // The face rests m_Depth above the bottom of the button, which leaves the darker edge showing.
        float sink = m_Depth * m_Pressed;
        m_Face.offsetMin = new Vector2(0f, m_Depth - sink);
        m_Face.offsetMax = new Vector2(0f, -sink);
    }
}
