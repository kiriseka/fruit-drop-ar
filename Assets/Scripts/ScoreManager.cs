using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps score for a round: points for each catch times the combo multiplier, the streak of catches in a row,
/// the lives left, and the best score on this phone.
/// The multiplier for a catch comes from the streak before it, so catches 1-5 score ×1, catches 6-10 score ×2,
/// and so on up to the cap. A miss, or catching fruit to avoid, ends the streak and costs a life.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    const string k_HighScoreKey = "FruitDropAR.HighScore";

    [SerializeField]
    [Tooltip("Reports each fruit that is caught or reaches the floor.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Lives at the start of a round.")]
    int m_StartingLives = 3;

    [SerializeField]
    [Tooltip("Catches in a row needed for each step up in the combo multiplier.")]
    int m_CatchesPerMultiplierStep = 5;

    [SerializeField]
    [Tooltip("Highest combo multiplier.")]
    int m_MaxMultiplier = 5;

    [SerializeField]
    [Tooltip("Extra points for a perfect catch, before the multiplier.")]
    int m_PerfectBonus = 5;

    int m_Score;
    int m_PerfectCount;
    int m_Streak;
    int m_Lives;
    int m_HighScore;
    int m_HighScoreAtRoundStart;
    int m_CaughtCount;
    int m_BestStreak;
    readonly Dictionary<FruitType, int> m_CaughtByType = new Dictionary<FruitType, int>();

    /// <summary>
    /// Called whenever the score, streak or lives change.
    /// </summary>
    public event Action changed;

    /// <summary>
    /// Called once when the last life is lost.
    /// </summary>
    public event Action outOfLives;

    /// <summary>
    /// Called for each caught fruit with how much the score changed: the points times the multiplier, or the
    /// points that fruit to avoid took away (less when the score was already near 0).
    /// </summary>
    public event Action<FruitType, int> fruitScored;

    public int score => m_Score;
    public int streak => m_Streak;
    public int lives => m_Lives;
    public int highScore => m_HighScore;

    /// <summary>
    /// Good fruit caught this round. Fruit to avoid does not count.
    /// </summary>
    public int caughtCount => m_CaughtCount;

    /// <summary>
    /// How often this kind of fruit was caught this round.
    /// </summary>
    public int CaughtOf(FruitType fruitType)
    {
        return m_CaughtByType.TryGetValue(fruitType, out int count) ? count : 0;
    }

    /// <summary>
    /// Perfect catches this round.
    /// </summary>
    public int perfectCount => m_PerfectCount;

    /// <summary>
    /// Lives at the start of a round, which is also the most a player can have.
    /// </summary>
    public int startingLives => m_StartingLives;

    /// <summary>
    /// What every catch's points are multiplied by on top of the combo: 2 during double points.
    /// </summary>
    public int pointsFactor { get; set; } = 1;

    /// <summary>
    /// True while a shield waits to block the next mistake.
    /// </summary>
    public bool hasShield { get; private set; }

    /// <summary>
    /// Called when the shield has blocked a mistake and is gone.
    /// </summary>
    public event Action shieldUsed;

    /// <summary>
    /// Protects the player from the next mistake: no life, no streak and no points are lost.
    /// </summary>
    public void GiveShield()
    {
        hasShield = true;
        changed?.Invoke();
    }

    /// <summary>
    /// Gives back one lost life. Nothing happens with full lives, or once the round is over.
    /// </summary>
    public void AddLife()
    {
        if (m_Lives <= 0 || m_Lives >= m_StartingLives)
            return;

        m_Lives++;
        changed?.Invoke();
    }

    /// <summary>
    /// True while <see cref="fruitScored"/> reports a perfect catch.
    /// </summary>
    public bool isPerfectCatch { get; private set; }

    /// <summary>
    /// Development switch: false scores perfect catches like any other, for scripted rounds whose score has to be
    /// known beforehand.
    /// </summary>
    public bool perfectEnabled { get; set; } = true;

    /// <summary>
    /// Longest streak this round, golden apples' extra catches included.
    /// </summary>
    public int bestStreak => m_BestStreak;

    /// <summary>
    /// True once this round has beaten the best score from before it started.
    /// </summary>
    public bool isNewHighScore => m_Score > m_HighScoreAtRoundStart;

    /// <summary>
    /// Best score from before this round, which is the one to beat. 0 in the very first round.
    /// </summary>
    public int highScoreAtRoundStart => m_HighScoreAtRoundStart;

    /// <summary>
    /// How far the streak is on the way to the next multiplier, from 0 to 1. Stays at 1 at the highest multiplier.
    /// </summary>
    public float comboProgress => multiplier >= m_MaxMultiplier ? 1f : m_Streak % Mathf.Max(1, m_CatchesPerMultiplierStep) / (float)Mathf.Max(1, m_CatchesPerMultiplierStep);

    /// <summary>
    /// Multiplier the next catch will score with.
    /// </summary>
    public int multiplier => Mathf.Min(m_MaxMultiplier, 1 + m_Streak / Mathf.Max(1, m_CatchesPerMultiplierStep));

    void Awake()
    {
        m_HighScore = PlayerPrefs.GetInt(k_HighScoreKey, 0);
        ResetRound();
    }

    void OnEnable()
    {
        if (m_Spawner != null)
            m_Spawner.fruitLanded += OnFruitLanded;
    }

    void OnDisable()
    {
        if (m_Spawner != null)
            m_Spawner.fruitLanded -= OnFruitLanded;

        PlayerPrefs.Save();
    }

    /// <summary>
    /// Clears the score and streak and refills the lives for a new round. The best score is kept.
    /// </summary>
    public void ResetRound()
    {
        m_Score = 0;
        m_Streak = 0;
        m_Lives = m_StartingLives;
        m_CaughtCount = 0;
        m_CaughtByType.Clear();
        m_PerfectCount = 0;
        pointsFactor = 1;
        hasShield = false;
        m_BestStreak = 0;
        m_HighScoreAtRoundStart = m_HighScore;
        changed?.Invoke();
    }

    void OnFruitLanded(Fruit fruit, bool caught)
    {
        Apply(fruit.type, caught, fruit.isBonus, fruit.isPerfect);
    }

    /// <summary>
    /// Scores one fruit that was caught or reached the floor. Missing <paramref name="isBonus"/> fruit, as in a
    /// Fruit Rush, costs neither a life nor the streak. A perfect catch scores a few points more.
    /// </summary>
    public void Apply(FruitType fruitType, bool caught, bool isBonus = false, bool isPerfect = false)
    {
        if (m_Lives <= 0)
            return;

        // What a power-up does is up to the PowerUpManager; missing one costs nothing.
        if (fruitType.isPowerUp || (isBonus && !caught))
            return;

        // A mistake is catching fruit to avoid or missing any other.
        if (caught == fruitType.isHazard && hasShield)
        {
            hasShield = false;
            shieldUsed?.Invoke();
            changed?.Invoke();
            return;
        }

        int scoreBefore = m_Score;
        isPerfectCatch = isPerfect && perfectEnabled && caught && !fruitType.isHazard;
        if (fruitType.isHazard)
        {
            // Letting fruit to avoid fall is the right move, so it costs nothing.
            if (!caught)
                return;

            m_Score = Mathf.Max(0, m_Score + fruitType.points);
            m_Streak = 0;
            LoseLife();
        }
        else if (caught)
        {
            m_Score += (fruitType.points + (isPerfectCatch ? m_PerfectBonus : 0)) * multiplier * pointsFactor;
            m_PerfectCount += isPerfectCatch ? 1 : 0;
            m_Streak += 1 + fruitType.streakBonus;
            m_CaughtCount++;
            m_CaughtByType[fruitType] = CaughtOf(fruitType) + 1;
            m_BestStreak = Mathf.Max(m_BestStreak, m_Streak);
        }
        else
        {
            m_Streak = 0;
            LoseLife();
        }

        if (m_Score > m_HighScore)
        {
            m_HighScore = m_Score;
            PlayerPrefs.SetInt(k_HighScoreKey, m_HighScore);
        }

        if (caught)
            fruitScored?.Invoke(fruitType, m_Score - scoreBefore);

        changed?.Invoke();
        if (m_Lives == 0)
        {
            PlayerPrefs.Save();
            outOfLives?.Invoke();
        }
    }

    void LoseLife()
    {
        m_Lives = Mathf.Max(0, m_Lives - 1);
    }
}
