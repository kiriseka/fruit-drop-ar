using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Colour at the edges of the screen that can be felt without looking at the HUD: a red flash when a life is lost,
/// a slow red pulse on the last life, and gold during a Fruit Rush. It covers the whole screen, behind the HUD, and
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
        if (m_Score != null)
            m_Score.changed += OnScoreChanged;
    }

    void OnDisable()
    {
        if (m_Score != null)
            m_Score.changed -= OnScoreChanged;
    }

    void OnScoreChanged()
    {
        if (m_Score.lives < m_LastLives)
            m_Flash = 1f;

        m_LastLives = m_Score.lives;
    }

    void Update()
    {
        m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime / Mathf.Max(0.01f, m_FlashSeconds));
        bool playing = m_Game != null && m_Game.state == GameStateManager.GameState.Playing;
        m_Rush = Mathf.MoveTowards(m_Rush, playing && m_Spawner != null && m_Spawner.isRush ? 1f : 0f, Time.deltaTime / 0.4f);

        // The strongest of them shows; a lost life comes before everything else.
        float flash = m_Flash * m_FlashAlpha;
        float pulse = playing && m_Score != null && m_Score.lives == 1 ? m_LastLifeAlpha * (0.5f - 0.5f * Mathf.Cos(Time.time * 4f)) : 0f;
        float rush = m_Rush * (0.4f + 0.1f * Mathf.Sin(Time.time * 8f));
        var shown = flash >= rush ? UiBuilder.tomato.WithAlpha(Mathf.Max(flash, pulse)) : UiBuilder.lemon.WithAlpha(rush);
        m_Image.color = shown;
        m_Image.enabled = shown.a > 0.005f;
    }
}
