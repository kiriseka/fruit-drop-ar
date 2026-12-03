using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What the player sees after a round: the score counting up, how it compares with the best, how the round went, and
/// which fruit was caught, with a way to play again or go home. The parts come in one after another, but the buttons
/// work at once. Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class GameOverScreen : MonoBehaviour
{
    class FruitCount
    {
        public FruitType type;
        public GameObject root;
        public TMP_Text text;
    }

    [SerializeField]
    [Tooltip("The game flow; the screen shows at Game Over. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("The round's results. Found in the scene when left empty.")]
    ScoreManager m_Score;

    [SerializeField]
    [Tooltip("The kinds of fruit, and how long the round lasted. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Seconds between losing the last life and the screen, so the player sees what ended the round.")]
    float m_ShowDelay = 0.6f;

    [SerializeField]
    [Tooltip("Seconds the score takes to count up.")]
    float m_CountSeconds = 0.9f;

    readonly List<RectTransform> m_Parts = new List<RectTransform>();
    readonly List<FruitCount> m_Fruit = new List<FruitCount>();
    GameObject m_Panel;
    TMP_Text m_Title;
    TMP_Text m_FinalScore;
    TMP_Text m_Best;
    TMP_Text m_Caught;
    TMP_Text m_Perfect;
    TMP_Text m_Streak;
    TMP_Text m_Time;
    GameObject m_Stars;
    GameObject m_NoFruit;
    float m_Wait = -1f;
    float m_Age;

    /// <summary>
    /// True while the screen is showing.
    /// </summary>
    public bool isShowing => m_Panel != null && m_Panel.activeSelf;

    void Awake()
    {
        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        Build();
    }

    void OnEnable()
    {
        m_Game.stateChanged += OnStateChanged;
    }

    void OnDisable()
    {
        m_Game.stateChanged -= OnStateChanged;
    }

    void Build()
    {
        m_Panel = UiBuilder.NewScreen("Game Over Panel", transform, new Vector2(0.06f, 0.13f), new Vector2(0.94f, 0.87f), out var card);
        m_Title = UiBuilder.NewText("Title", card, new Vector2(0.06f, 0.885f), new Vector2(0.94f, 0.965f), "", 88f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_FinalScore = UiBuilder.NewText("Final Score Text", card, new Vector2(0.21f, 0.735f), new Vector2(0.79f, 0.885f), "", 190f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_Stars = UiBuilder.NewRect("Stars", card, new Vector2(0.06f, 0.75f), new Vector2(0.94f, 0.87f));
        UiBuilder.NewIcon("Star Left", m_Stars.transform, Vector2.zero, new Vector2(0.14f, 1f), "Star", UiBuilder.lemon);
        UiBuilder.NewIcon("Star Right", m_Stars.transform, new Vector2(0.86f, 0f), Vector2.one, "Star", UiBuilder.lemon);
        m_Best = UiBuilder.NewText("Best Text", card, new Vector2(0.06f, 0.675f), new Vector2(0.94f, 0.735f), "", 48f, UiBuilder.forest.WithAlpha(0.75f), TextAlignmentOptions.Center);

        m_Caught = NewStat(card, 0, "Caught");
        m_Perfect = NewStat(card, 1, "Perfect");
        m_Streak = NewStat(card, 2, "Streak");
        m_Time = NewStat(card, 3, "Time");

        // The fruit of the round: a picture of each kind that was caught and how many.
        var fruit = UiBuilder.NewPanel("Fruit Caught", card, new Vector2(0.06f, 0.335f), new Vector2(0.94f, 0.495f), UiBuilder.sand);
        m_Parts.Add(fruit.rectTransform);
        m_NoFruit = UiBuilder.NewText("No Fruit Text", fruit.transform, new Vector2(0.05f, 0.1f), new Vector2(0.95f, 0.9f), "Follow the ring on the floor: that is where the fruit lands.", 42f, UiBuilder.forest, TextAlignmentOptions.Center).gameObject;
        foreach (var type in m_Spawner.fruitTypes)
        {
            if (type.isHazard)
                continue;

            var root = UiBuilder.NewRect($"Fruit {type.name}", fruit.transform, Vector2.zero, Vector2.one);
            var picture = UiBuilder.NewImage("Picture", root.transform, new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.94f), Color.white);
            picture.sprite = type.picture;
            picture.preserveAspect = true;
            var text = UiBuilder.NewText("Count", root.transform, new Vector2(0f, 0.04f), new Vector2(1f, 0.36f), "", 46f, UiBuilder.forest, TextAlignmentOptions.Center);
            m_Fruit.Add(new FruitCount { type = type, root = root, text = text });
        }

        var again = UiBuilder.NewButton("Restart Button", card, new Vector2(0.08f, 0.175f), new Vector2(0.92f, 0.30f), "Play again", UiBuilder.lemon, UiBuilder.forest, 76f, () => m_Game.Restart(), "Restart");
        var home = UiBuilder.NewButton("Home Button", card, new Vector2(0.20f, 0.05f), new Vector2(0.80f, 0.145f), "Home", UiBuilder.sand, UiBuilder.forest, 56f, () => m_Game.GoHome(), "Home");
        m_Parts.Add((RectTransform)again.transform);
        m_Parts.Add((RectTransform)home.transform);
        m_Panel.SetActive(false);
    }

    TMP_Text NewStat(Transform card, int column, string label)
    {
        const float gap = 0.02f;
        float width = (0.88f - 3f * gap) / 4f;
        float left = 0.06f + column * (width + gap);
        var tile = UiBuilder.NewPanel($"Stat {label}", card, new Vector2(left, 0.52f), new Vector2(left + width, 0.65f), UiBuilder.sand, false, 0.7f);
        m_Parts.Add(tile.rectTransform);
        UiBuilder.NewText("Label", tile.transform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.40f), label, 36f, UiBuilder.forest.WithAlpha(0.75f), TextAlignmentOptions.Center);
        return UiBuilder.NewText($"{label} Value", tile.transform, new Vector2(0.06f, 0.38f), new Vector2(0.94f, 0.94f), "", 68f, UiBuilder.forest, TextAlignmentOptions.Center);
    }

    void OnStateChanged(GameStateManager.GameState state)
    {
        bool over = state == GameStateManager.GameState.GameOver;
        m_Wait = over ? m_ShowDelay : -1f;
        if (!over)
            m_Panel.SetActive(false);
    }

    void Update()
    {
        if (m_Wait >= 0f)
        {
            m_Wait -= Time.deltaTime;
            if (m_Wait < 0f)
                Show();
        }

        if (!m_Panel.activeSelf)
            return;

        m_Age += Time.deltaTime;
        float count = Mathf.Clamp01((m_Age - 0.2f) / Mathf.Max(0.01f, m_CountSeconds));

        // Fast at first and slower to the end, so the last digits can be followed.
        float eased = 1f - (1f - count) * (1f - count);
        m_FinalScore.text = Mathf.RoundToInt(m_Score.score * eased).ToString();
        float settle = Mathf.Clamp01((m_Age - 0.2f - m_CountSeconds) / 0.3f);
        m_FinalScore.rectTransform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(settle * Mathf.PI));
        m_Stars.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(m_Age * 5f));
        for (int i = 0; i < m_Parts.Count; i++)
            m_Parts[i].localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, UiBuilder.Spring((m_Age - 0.25f - i * 0.07f) / 0.3f));
    }

    void Show()
    {
        bool newBest = m_Score.isNewHighScore;
        int bestBefore = m_Score.highScoreAtRoundStart;
        m_Title.text = newBest ? "New best!" : "Game over";
        m_Stars.SetActive(newBest);
        m_Best.text = BestLine(m_Score.score, bestBefore);
        m_Caught.text = m_Score.caughtCount.ToString();
        m_Perfect.text = m_Score.perfectCount.ToString();
        m_Streak.text = m_Score.bestStreak.ToString();

        // The clock of the round stops while it is paused, so this is the time actually played.
        int seconds = Mathf.FloorToInt(m_Spawner.playTime);
        m_Time.text = $"{seconds / 60}:{seconds % 60:00}";
        ShowFruit();

        m_Age = 0f;
        m_FinalScore.text = "0";
        foreach (var part in m_Parts)
            part.localScale = Vector3.zero;

        m_Panel.transform.SetAsLastSibling();
        m_Panel.SetActive(true);
    }

    /// <summary>
    /// The line under the score: by how much the best was beaten, how close it was, or what it is.
    /// </summary>
    public static string BestLine(int score, int bestBefore)
    {
        if (score > bestBefore)
            return bestBefore > 0 ? $"{score - bestBefore} more than your old best" : "Your first score to beat";

        int gap = bestBefore - score;
        if (gap == 0)
            return score > 0 ? "Level with your best!" : "No points this time";

        return gap <= bestBefore / 4 ? $"Only {gap} short of your best, {bestBefore}" : $"Best {bestBefore}";
    }

    // The kinds that were caught share the width.
    void ShowFruit()
    {
        int kinds = 0;
        foreach (var fruit in m_Fruit)
            kinds += m_Score.CaughtOf(fruit.type) > 0 ? 1 : 0;

        m_NoFruit.SetActive(kinds == 0);
        const float width = 0.19f;
        float left = 0.5f - kinds * width * 0.5f;
        foreach (var fruit in m_Fruit)
        {
            int count = m_Score.CaughtOf(fruit.type);
            fruit.root.SetActive(count > 0);
            if (count == 0)
                continue;

            fruit.text.text = $"×{count}";
            var rect = (RectTransform)fruit.root.transform;
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(left + width, 1f);
            left += width;
        }
    }
}
