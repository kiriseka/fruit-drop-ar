using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Colour at the edges of the screen that can be felt without looking at the HUD: a red flash when a life is lost,
/// a slow red pulse on the last life, gold during a Fruit Rush, blue during slow
/// time, and a green flash when the shield blocks a mistake. It covers the whole screen, behind the HUD, and
/// never takes a tap. Put this on the object that holds the HUD, inside the canvas.
/// </summary>
public class ScreenGlow : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Reports the lives. Found in the scene when left empty.")]
    ScoreManager m_Score;

    [SerializeField]
    [Tooltip("Reports whether a round is being played. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Reports a Fruit Rush. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Reports slow time. Found in the scene when left empty.")]
    PowerUpManager m_PowerUps;

    [SerializeField]
    [Tooltip("Opacity of the flash when a life is lost.")]
    float m_FlashAlpha = 0.75f;

    [SerializeField]
    [Tooltip("Seconds the flash takes to fade.")]
    float m_FlashSeconds = 0.6f;

    [SerializeField]
    [Tooltip("Opacity at the top of the pulse on the last life.")]
    float m_LastLifeAlpha = 0.3f;

    Image m_Image;
    float m_Flash;
    float m_Rush;
    float m_Slow;
    Color m_FlashColor = UiBuilder.tomato;
    int m_LastLives;

    /// <summary>
    /// Colour shown now; its opacity is 0 when there is nothing to show.
    /// </summary>
    public Color color => m_Image != null ? m_Image.color : Color.clear;

    void Awake()
    {
        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        if (m_PowerUps == null)
            m_PowerUps = FindAnyObjectByType<PowerUpManager>();

        // On the canvas itself rather than in the safe area, so it reaches every edge of the screen.
        m_Image = UiBuilder.NewImage("Screen Glow", GetComponentInParent<Canvas>().transform, Vector2.zero, Vector2.one, Color.clear);
        m_Image.sprite = UiTheme.current.edgeGlow;

        // Stretched only in the middle, so the glow is as wide at the sides as at the top on any screen shape.
        m_Image.type = Image.Type.Sliced;
        m_Image.pixelsPerUnitMultiplier = 0.5f;
        m_Image.transform.SetAsFirstSibling();
        m_Image.enabled = false;
    }

    void OnEnable()
    {
        if (m_Score == null)
            return;

        m_Score.changed += OnScoreChanged;
        m_Score.shieldUsed += OnShieldUsed;
    }

    void OnDisable()
    {
        if (m_Score == null)
            return;

        m_Score.changed -= OnScoreChanged;
        m_Score.shieldUsed -= OnShieldUsed;
    }

    void OnScoreChanged()
    {
        if (m_Score.lives < m_LastLives)
            Flash(UiBuilder.tomato);

        m_LastLives = m_Score.lives;
    }

    void OnShieldUsed()
    {
        Flash(UiBuilder.leaf);
    }

    void Flash(Color color)
    {
        m_Flash = 1f;
        m_FlashColor = color;
    }

    void Update()
    {
        m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime / Mathf.Max(0.01f, m_FlashSeconds));
        bool playing = m_Game != null && m_Game.state == GameStateManager.GameState.Playing;
        m_Rush = Mathf.MoveTowards(m_Rush, playing && m_Spawner != null && m_Spawner.isRush ? 1f : 0f, Time.deltaTime / 0.4f);

        m_Slow = Mathf.MoveTowards(m_Slow, playing && m_PowerUps != null && m_PowerUps.IsActive(PowerUpType.SlowTime) ? 1f : 0f, Time.deltaTime / 0.4f);

        // The flash of something that just happened comes first, then the strongest of the rest.
        float flash = m_Flash * m_FlashAlpha;
        float pulse = playing && m_Score != null && m_Score.lives == 1 ? m_LastLifeAlpha * (0.5f - 0.5f * Mathf.Cos(Time.time * 4f)) : 0f;
        float rush = m_Rush * (0.4f + 0.1f * Mathf.Sin(Time.time * 8f));
        float slow = m_Slow * 0.45f;
        var shown = m_FlashColor.WithAlpha(flash);
        if (pulse > shown.a)
            shown = UiBuilder.tomato.WithAlpha(pulse);

        if (slow > shown.a)
            shown = UiBuilder.sky.WithAlpha(slow);

        if (rush > shown.a)
            shown = UiBuilder.lemon.WithAlpha(rush);

        m_Image.color = shown;
        m_Image.enabled = shown.a > 0.005f;
    }
}
