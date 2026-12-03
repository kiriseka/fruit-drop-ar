using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The pause button of a round, and the menu it opens: carry on, start over, the settings, or go home. Starting over
/// and going home ask first, because both throw the round away. The menu shows whenever the player has paused, also
/// after the app was left in the middle of a round. Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PauseMenu : MonoBehaviour
{
    [SerializeField]
    [Tooltip("The game flow to pause and resume. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Gives the score that would be lost. Found in the scene when left empty.")]
    ScoreManager m_Score;

    GameObject m_PauseButton;
    GameObject m_Panel;
    TMP_Text m_ScoreLine;
    GameObject m_Confirm;
    TMP_Text m_ConfirmTitle;
    TMP_Text m_ConfirmText;
    Action m_OnYes;

    /// <summary>
    /// True while the menu is showing.
    /// </summary>
    public bool isShowing => m_Panel != null && m_Panel.activeSelf;

    /// <summary>
    /// True while the menu asks whether the player is sure.
    /// </summary>
    public bool isAsking => m_Confirm != null && m_Confirm.activeSelf;

    void Awake()
    {
        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        Build();
    }

    void OnEnable()
    {
        m_Game.stateChanged += OnStateChanged;
        m_Game.playerPauseChanged += OnPlayerPauseChanged;
        Refresh();
    }

    void OnDisable()
    {
        m_Game.stateChanged -= OnStateChanged;
        m_Game.playerPauseChanged -= OnPlayerPauseChanged;
        CloseConfirm();
    }

    void OnStateChanged(GameStateManager.GameState state)
    {
        Refresh();
    }

    void OnPlayerPauseChanged(bool paused)
    {
        Refresh();
    }

    void Refresh()
    {
        bool paused = m_Game.isPausedByPlayer;
        m_PauseButton.SetActive(GameStateManager.IsInRound(m_Game.state) && !paused);

        // Drawn over the HUD, but only when it opens: the settings may be open over it.
        if (paused && !m_Panel.activeSelf)
        {
            m_Panel.transform.SetAsLastSibling();
            m_ScoreLine.text = $"Score {m_Score.score}";
        }

        m_Panel.SetActive(paused);
        if (!paused)
            CloseConfirm();
    }

    void Build()
    {
        // At the right end of the HUD, beside the hearts.
        var slot = UiBuilder.NewRect("Pause Slot", transform, Vector2.one, Vector2.one);
        ((RectTransform)slot.transform).Fix(Vector2.one, Vector2.one, new Vector2(-32f, -24f), new Vector2(112f, 112f));
        UiBuilder.NewIconButton("Pause Button", slot.transform, "Pause", UiBuilder.forest.WithAlpha(0.9f), Color.white, () => m_Game.PauseByPlayer());
        m_PauseButton = slot;

        m_Panel = UiBuilder.NewScreen("Pause Menu", transform, new Vector2(0.10f, 0.24f), new Vector2(0.90f, 0.78f), out var card);
        UiBuilder.NewText("Pause Title", card, new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.96f), "Paused", 96f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_ScoreLine = UiBuilder.NewText("Pause Score Text", card, new Vector2(0.06f, 0.765f), new Vector2(0.94f, 0.84f), "", 50f, UiBuilder.forest.WithAlpha(0.75f), TextAlignmentOptions.Center);
        var settings = FindAnyObjectByType<SettingsPanel>();
        UiBuilder.NewButton("Resume Button", card, new Vector2(0.10f, 0.57f), new Vector2(0.90f, 0.74f), "Resume", UiBuilder.lemon, UiBuilder.forest, 76f, () => m_Game.ResumeByPlayer(), "Play");
        UiBuilder.NewButton("Restart Button Pause", card, new Vector2(0.10f, 0.40f), new Vector2(0.90f, 0.535f), "Restart", UiBuilder.sand, UiBuilder.forest, 60f,
            () => Ask("Start over?", "This round and its score will be lost.", () => m_Game.RestartFromPause()), "Restart");
        UiBuilder.NewButton("Pause Settings Button", card, new Vector2(0.10f, 0.23f), new Vector2(0.90f, 0.365f), "Settings", UiBuilder.sand, UiBuilder.forest, 60f, () => settings.Open(), "Gear");
        UiBuilder.NewButton("Home Button Pause", card, new Vector2(0.10f, 0.06f), new Vector2(0.90f, 0.195f), "Home", UiBuilder.sand, UiBuilder.forest, 60f,
            () => Ask("Leave the round?", "This round and its score will be lost.", () => m_Game.GoHome()), "Home");
        m_Panel.SetActive(false);
        m_PauseButton.SetActive(false);

        m_Confirm = UiBuilder.NewScreen("Confirm", transform, new Vector2(0.10f, 0.36f), new Vector2(0.90f, 0.64f), out var question);
        m_ConfirmTitle = UiBuilder.NewText("Confirm Title", question, new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.93f), "", 76f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_ConfirmText = UiBuilder.NewText("Confirm Text", question, new Vector2(0.08f, 0.44f), new Vector2(0.92f, 0.71f), "", 46f, UiBuilder.forest, TextAlignmentOptions.Center);
        UiBuilder.NewButton("Confirm No Button", question, new Vector2(0.07f, 0.11f), new Vector2(0.48f, 0.38f), "No", UiBuilder.sand, UiBuilder.forest, 64f, CloseConfirm);
        UiBuilder.NewButton("Confirm Yes Button", question, new Vector2(0.52f, 0.11f), new Vector2(0.93f, 0.38f), "Yes", UiBuilder.tomato, Color.white, 64f, OnYes);
        m_Confirm.SetActive(false);
    }

    void Ask(string title, string text, Action onYes)
    {
        m_ConfirmTitle.text = title;
        m_ConfirmText.text = text;
        m_OnYes = onYes;
        m_Confirm.transform.SetAsLastSibling();
        m_Confirm.SetActive(true);
        BackStack.Opened(CloseConfirm);
    }

    void OnYes()
    {
        var onYes = m_OnYes;
        CloseConfirm();
        onYes?.Invoke();
    }

    void CloseConfirm()
    {
        m_OnYes = null;
        if (m_Confirm != null)
            m_Confirm.SetActive(false);

        BackStack.Closed(CloseConfirm);
    }
}
