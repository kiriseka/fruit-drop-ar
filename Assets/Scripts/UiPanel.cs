using UnityEngine;

/// <summary>
/// Brings a screen or card in with a short fade and a small spring in its size, every time it is switched on.
/// Taps work from the first frame, so a quick player never has to wait for it. Added by <see cref="UiBuilder"/>.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class UiPanel : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Seconds the fade and the spring take.")]
    float m_Seconds = 0.28f;

    [SerializeField]
    [Tooltip("Size the panel starts from, as a share of its full size.")]
    float m_StartScale = 0.86f;

    CanvasGroup m_Group;
    RectTransform m_Card;
    float m_Age;

    /// <summary>
    /// The part that springs. The whole panel fades, so a dim layer behind a card does not change size with it.
    /// </summary>
    public void SetCard(RectTransform card)
    {
        m_Card = card;
    }

    void Awake()
    {
        m_Group = GetComponent<CanvasGroup>();
    }

    void OnEnable()
    {
        m_Age = 0f;
        Apply();
    }

    void Update()
    {
        if (m_Age >= m_Seconds)
            return;

        // Unscaled, so a panel opens at the same speed whatever the round is doing.
        m_Age += Time.unscaledDeltaTime;
        Apply();
    }

    void Apply()
    {
        float t = Mathf.Clamp01(m_Age / Mathf.Max(0.01f, m_Seconds));
        m_Group.alpha = Mathf.Clamp01(t * 2f);
        if (m_Card != null)
            m_Card.localScale = Vector3.one * Mathf.LerpUnclamped(m_StartScale, 1f, UiBuilder.Spring(t));
    }
}
