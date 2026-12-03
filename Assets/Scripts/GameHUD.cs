using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The round on screen: the score with the best score under it, a heart for each life, how far the streak is from the
/// next multiplier, the power-ups that are working with the time they have left, and the 3-2-1 countdown.
/// It only displays; the rules live in <see cref="ScoreManager"/> and the flow in <see cref="GameStateManager"/>.
/// Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class GameHUD : MonoBehaviour
{
    /// <summary>
    /// How far down from the top of the safe area the HUD reaches, in canvas units. Call-outs go below it.
    /// </summary>
    public const float height = 284f;

    const float k_Margin = 32f;
    const float k_ChipSize = 104f;
    const float k_ChipGap = 12f;

    class Chip
    {
        public PowerUpType powerUp;
        public RectTransform rect;
        public Image ring;
        public CanvasGroup group;
        public float age;
    }

    [SerializeField]
    [Tooltip("Where the game is in its flow; decides which parts of the HUD show. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Score, multiplier, lives and best score to show. Found in the scene when left empty.")]
    ScoreManager m_Score;

    [SerializeField]
    [Tooltip("The power-ups that are working. Found in the scene when left empty.")]
    PowerUpManager m_PowerUps;

    [SerializeField]
    [Tooltip("Opacity of the heart for a life that has been lost.")]
    float m_LostHeartAlpha = 0.25f;

    [SerializeField]
    [Tooltip("Seconds the score takes to count up, or down, to a new value.")]
    float m_ScoreCountSeconds = 0.3f;

    [SerializeField]
    [Tooltip("Seconds a lost heart shakes and shrinks before it dims.")]
    float m_HeartLossSeconds = 0.4f;

    [SerializeField]
    [Tooltip("A power-up's chip blinks when it has this many seconds left.")]
    float m_ChipWarningSeconds = 2f;

    GameObject m_RoundBar;
    TMP_Text m_ScoreText;
    TMP_Text m_BestText;
    GameObject m_Combo;
    TMP_Text m_ComboText;
    RectTransform m_ComboFill;
    Image m_ComboFillImage;
    GameObject m_Countdown;
    TMP_Text m_CountdownText;
    readonly List<Chip> m_Chips = new List<Chip>();
    Image[] m_Hearts;

    // Animation state: the score as shown while it counts, the multiplier punch, and each heart's loss or gain.
    float m_ShownScore;
    float m_ScoreRate;
    float m_ShownProgress;
    int m_ShownMultiplier = 1;
    float m_ComboPunchAge = -1f;
    int m_ShownLives = -1;
    int m_ShownCount;
    float m_CountAge;
    float[] m_HeartLossAge;
    float[] m_HeartGainAge;
    Vector2[] m_HeartRestPosition;

    /// <summary>
    /// Power-up chips on screen at the moment.
    /// </summary>
    public int chipCount
    {
        get
        {
            int count = 0;
            foreach (var chip in m_Chips)
                count += chip.rect.gameObject.activeInHierarchy ? 1 : 0;

            return count;
        }
    }

    void Awake()
    {
        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        if (m_PowerUps == null)
            m_PowerUps = FindAnyObjectByType<PowerUpManager>();

        Build();
    }

    void OnEnable()
    {
        m_Score.changed += Refresh;
        m_Game.stateChanged += OnStateChanged;
    }

    void OnDisable()
    {
        m_Score.changed -= Refresh;
        m_Game.stateChanged -= OnStateChanged;
    }

    void Start()
    {
        OnStateChanged(m_Game.state);
    }

    void Build()
    {
        var back = UiBuilder.forest.WithAlpha(0.9f);
        m_RoundBar = UiBuilder.NewRect("Round Bar", transform, new Vector2(0f, 1f), Vector2.one);
        var bar = (RectTransform)m_RoundBar.transform;
        bar.pivot = new Vector2(0.5f, 1f);
        bar.offsetMin = new Vector2(0f, -height);

        // Left: the score, and the best score to beat under it.
        var topLeft = new Vector2(0f, 1f);
        var score = UiBuilder.NewPanel("Score Pill", bar, topLeft, topLeft, back).Fix(topLeft, topLeft, new Vector2(k_Margin, -24f), new Vector2(330f, 138f));
        m_ScoreText = UiBuilder.NewText("Score Text", score.transform, new Vector2(0.09f, 0.36f), new Vector2(0.95f, 0.98f), "0", 84f, Color.white, TextAlignmentOptions.Left);
        m_BestText = UiBuilder.NewText("Round Best Text", score.transform, new Vector2(0.09f, 0.08f), new Vector2(0.95f, 0.36f), "", 36f, UiBuilder.sand, TextAlignmentOptions.Left);

        // Under it: a flame, the way to the next multiplier, and the multiplier.
        var combo = UiBuilder.NewPill("Combo Pill", bar, topLeft, topLeft, back).Fix(topLeft, topLeft, new Vector2(k_Margin, -176f), new Vector2(330f, 72f));
        m_Combo = combo.gameObject;
        UiBuilder.NewIcon("Flame", combo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), "Flame", UiBuilder.lemon).Fix(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(48f, 48f));
        var track = UiBuilder.NewPill("Combo Track", combo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.white.WithAlpha(0.2f)).Fix(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(78f, 0f), new Vector2(144f, 26f));
        m_ComboFillImage = UiBuilder.NewPill("Combo Fill", track.transform, Vector2.zero, Vector2.one, UiBuilder.lemon);
        m_ComboFill = m_ComboFillImage.rectTransform;
        m_ComboText = UiBuilder.NewText("Combo Text", combo.transform, new Vector2(1f, 0f), Vector2.one, "", 56f, UiBuilder.lemon, TextAlignmentOptions.Center)
            .Fix(new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-54f, 0f), new Vector2(88f, 68f));

        // Right: the hearts, beside the pause button, which the PauseMenu makes.
        var lives = UiBuilder.NewPill("Lives Pill", bar, Vector2.one, Vector2.one, back).Fix(Vector2.one, Vector2.one, new Vector2(-k_Margin - 132f, -24f), new Vector2(276f, 112f));
        m_Hearts = new Image[m_Score.startingLives];
        m_HeartLossAge = new float[m_Hearts.Length];
        m_HeartGainAge = new float[m_Hearts.Length];
        m_HeartRestPosition = new Vector2[m_Hearts.Length];
        for (int i = 0; i < m_Hearts.Length; i++)
        {
            m_HeartRestPosition[i] = new Vector2(78f * (i - (m_Hearts.Length - 1) * 0.5f), 0f);
            m_Hearts[i] = UiBuilder.NewIcon($"Heart {i + 1}", lives.transform, Vector2.one * 0.5f, Vector2.one * 0.5f, "Heart", UiBuilder.tomato)
                .Fix(Vector2.one * 0.5f, Vector2.one * 0.5f, m_HeartRestPosition[i], new Vector2(68f, 68f));
            m_HeartLossAge[i] = -1f;
            m_HeartGainAge[i] = -1f;
        }

        foreach (var type in m_PowerUps.types)
        {
            // An extra heart works at once, so it has nothing to show here.
            if (type.powerUp != PowerUpType.ExtraHeart)
                m_Chips.Add(NewChip(type, bar));
        }

        // The countdown, large in the middle, with what is about to happen under it.
        m_Countdown = UiBuilder.NewRect("Countdown", transform, new Vector2(0.1f, 0.57f), new Vector2(0.9f, 0.86f));
        m_CountdownText = UiBuilder.NewText("Countdown Text", m_Countdown.transform, new Vector2(0f, 0.28f), Vector2.one, "", 360f, UiBuilder.lemon, TextAlignmentOptions.Center).Outlined();
        UiBuilder.NewText("Get Ready Text", m_Countdown.transform, Vector2.zero, new Vector2(1f, 0.24f), "Get ready!", 72f, Color.white, TextAlignmentOptions.Center).Outlined();
    }

    Chip NewChip(FruitType type, Transform parent)
    {
        var back = UiBuilder.NewImage($"Chip {type.powerUp}", parent, Vector2.one, Vector2.one, UiBuilder.forest.WithAlpha(0.9f));
        back.sprite = UiTheme.current.circle;

        // Placed by its middle, so it springs from there.
        back.Fix(Vector2.one, Vector2.one * 0.5f, Vector2.zero, Vector2.one * k_ChipSize);
        var disc = UiBuilder.NewImage("Disc", back.transform, Vector2.one * 0.15f, Vector2.one * 0.85f, type.color);
        disc.sprite = UiTheme.current.circle;
        UiBuilder.NewIcon("Icon", back.transform, Vector2.one * 0.26f, Vector2.one * 0.74f, type.icon, Color.white);
        var ring = UiBuilder.NewImage("Ring", back.transform, Vector2.zero, Vector2.one, Color.white);
        ring.sprite = UiTheme.current.ring;

        // A dark edge is left around it, or the white ring could not be seen in front of a white wall.
        ring.rectTransform.offsetMin = Vector2.one * 6f;
        ring.rectTransform.offsetMax = Vector2.one * -6f;
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;

        // Runs out clockwise, as a clock would.
        ring.fillClockwise = false;
        var group = back.gameObject.AddComponent<CanvasGroup>();
        back.gameObject.SetActive(false);
        return new Chip { powerUp = type.powerUp, rect = back.rectTransform, ring = ring, group = group };
    }

    void Update()
    {
        AnimateCountdown();
        if (!m_RoundBar.activeSelf)
            return;

        AnimateScore();
        AnimateCombo();
        AnimateHearts();
        UpdateChips();
    }

    // Each number springs in and fades a little before the next.
    void AnimateCountdown()
    {
        if (!m_Countdown.activeSelf)
            return;

        // The countdown changes every frame without an event, so it is polled here.
        int count = Mathf.CeilToInt(Mathf.Max(0.01f, m_Game.countdownRemaining));
        m_CountAge += Time.deltaTime;
        if (count != m_ShownCount)
        {
            m_ShownCount = count;
            m_CountAge = 0f;
            m_CountdownText.text = count.ToString();
        }

        m_CountdownText.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, UiBuilder.Spring(m_CountAge / 0.25f));
        m_CountdownText.alpha = 1f - 0.7f * Mathf.Clamp01((m_CountAge - 0.65f) / 0.35f);
    }

    void AnimateScore()
    {
        int target = m_Score.score;
        if (Mathf.Approximately(m_ShownScore, target))
            return;

        m_ShownScore = Mathf.MoveTowards(m_ShownScore, target, Mathf.Max(1f, m_ScoreRate) * Time.deltaTime);
        m_ScoreText.text = Mathf.RoundToInt(m_ShownScore).ToString();
    }

    // The bar glides to the new length, and the multiplier swells when it goes up, so the change is noticed.
    void AnimateCombo()
    {
        m_ShownProgress = Mathf.MoveTowards(m_ShownProgress, m_Score.comboProgress, Time.deltaTime * 4f);
        m_ComboFill.anchorMax = new Vector2(Mathf.Lerp(0.18f, 1f, m_ShownProgress), 1f);
        if (m_ComboPunchAge < 0f)
            return;

        m_ComboPunchAge += Time.deltaTime;
        float t = Mathf.Clamp01(m_ComboPunchAge / 0.25f);
        m_ComboText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, t);
        if (t >= 1f)
            m_ComboPunchAge = -1f;
    }

    // A lost heart shakes and shrinks, then dims to show the life is gone. One given back springs in.
    void AnimateHearts()
    {
        for (int i = 0; i < m_Hearts.Length; i++)
        {
            var rect = m_Hearts[i].rectTransform;
            if (m_HeartGainAge[i] >= 0f)
            {
                m_HeartGainAge[i] += Time.deltaTime;
                float gain = Mathf.Clamp01(m_HeartGainAge[i] / 0.4f);
                rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, UiBuilder.Spring(gain));
                if (gain >= 1f)
                    m_HeartGainAge[i] = -1f;
            }

            if (m_HeartLossAge[i] < 0f)
                continue;

            m_HeartLossAge[i] += Time.deltaTime;
            float t = Mathf.Clamp01(m_HeartLossAge[i] / Mathf.Max(0.01f, m_HeartLossSeconds));
            rect.anchoredPosition = m_HeartRestPosition[i] + Vector2.right * (Mathf.Sin(m_HeartLossAge[i] * 60f) * 12f * (1f - t));
            rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, t);
            if (t >= 1f)
            {
                m_HeartLossAge[i] = -1f;
                SetHeartAtRest(i, false);
            }
        }
    }

    void SetHeartAtRest(int index, bool full)
    {
        var rect = m_Hearts[index].rectTransform;
        rect.anchoredPosition = m_HeartRestPosition[index];
        rect.localScale = Vector3.one;
        m_Hearts[index].color = full ? UiBuilder.tomato : Color.white.WithAlpha(m_LostHeartAlpha);
    }

    // The chips stand in a row under the hearts, the first at the right.
    void UpdateChips()
    {
        int place = 0;
        foreach (var chip in m_Chips)
        {
            bool active = m_PowerUps.IsActive(chip.powerUp);
            if (active != chip.rect.gameObject.activeSelf)
            {
                chip.rect.gameObject.SetActive(active);
                chip.age = 0f;
            }

            if (!active)
                continue;

            chip.age += Time.deltaTime;
            chip.rect.anchoredPosition = new Vector2(-k_Margin - k_ChipSize * 0.5f - place * (k_ChipSize + k_ChipGap), -160f - k_ChipSize * 0.5f);
            chip.rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, UiBuilder.Spring(chip.age / 0.3f));
            place++;

            // The shield has no time limit, so its ring stays whole.
            float duration = m_PowerUps.Duration(chip.powerUp);
            float remaining = m_PowerUps.Remaining(chip.powerUp);
            chip.ring.fillAmount = duration > 0f ? remaining / duration : 1f;
            bool ending = duration > 0f && remaining < m_ChipWarningSeconds;
            chip.group.alpha = ending ? 0.65f + 0.35f * Mathf.Cos(remaining * Mathf.PI * 4f) : 1f;
        }
    }

    void OnStateChanged(GameStateManager.GameState state)
    {
        m_RoundBar.SetActive(GameStateManager.IsInRound(state));

        // The 3-2-1 before a round and the one after a pause look the same.
        bool counting = state == GameStateManager.GameState.Countdown || state == GameStateManager.GameState.Resuming;
        m_Countdown.SetActive(counting);
        m_ShownCount = 0;

        // A new round starts from a clean bar rather than counting down from the last score.
        if (state == GameStateManager.GameState.Countdown)
        {
            m_ShownScore = m_Score.score;
            m_ScoreText.text = m_Score.score.ToString();
            m_ShownProgress = 0f;
        }

        Refresh();
    }

    void Refresh()
    {
        // The score text itself counts toward the new score in Update.
        m_ScoreRate = Mathf.Abs(m_Score.score - m_ShownScore) / Mathf.Max(0.01f, m_ScoreCountSeconds);
        bool newBest = m_Score.isNewHighScore && m_Score.highScoreAtRoundStart > 0;
        m_BestText.text = newBest ? "New best!" : m_Score.highScoreAtRoundStart > 0 ? $"Best {m_Score.highScoreAtRoundStart}" : "First round";
        m_BestText.color = newBest ? UiBuilder.lemon : UiBuilder.sand;

        int multiplier = m_Score.multiplier;
        m_Combo.SetActive(m_Score.streak > 0);
        m_ComboText.text = multiplier > 1 ? $"×{multiplier}" : "";
        m_ComboFillImage.color = m_Score.comboProgress >= 1f ? UiBuilder.tomato : UiBuilder.lemon;
        if (multiplier > m_ShownMultiplier)
        {
            // Full to the end and on from the start.
            m_ComboPunchAge = 0f;
            m_ShownProgress = 0f;
        }

        if (multiplier == 1 || m_ComboPunchAge < 0f)
            m_ComboText.rectTransform.localScale = Vector3.one;

        m_ShownMultiplier = multiplier;
        RefreshHearts();
    }

    void RefreshHearts()
    {
        int lives = m_Score.lives;
        bool inRound = m_Game.state == GameStateManager.GameState.Playing;
        for (int i = 0; i < m_Hearts.Length; i++)
        {
            bool full = i < lives;
            if (!full && m_ShownLives >= 0 && i < m_ShownLives)
            {
                // Shown full while it shakes; AnimateHearts dims it at the end.
                m_HeartLossAge[i] = 0f;
                m_HeartGainAge[i] = -1f;
                m_Hearts[i].color = UiBuilder.tomato;
            }
            else if (full && inRound && m_ShownLives >= 0 && i >= m_ShownLives)
            {
                m_HeartLossAge[i] = -1f;
                SetHeartAtRest(i, true);
                m_HeartGainAge[i] = 0f;
            }
            else if (full || m_HeartLossAge[i] < 0f)
            {
                // At rest, or refilled mid-shake for a new round.
                m_HeartLossAge[i] = -1f;
                if (m_HeartGainAge[i] < 0f)
                    SetHeartAtRest(i, full);
            }
        }

        m_ShownLives = lives;
    }
}
