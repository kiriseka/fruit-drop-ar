using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes fruit types with chosen values for the tests, without touching the real ones in Assets/Data.
/// </summary>
static class TestFruit
{
    public static FruitType Make(int points, int streakBonus = 0, bool isHazard = false, float spawnWeight = 1f, PowerUpType powerUp = PowerUpType.None)
    {
        var fruitType = ScriptableObject.CreateInstance<FruitType>();
        var serialized = new SerializedObject(fruitType);
        serialized.FindProperty("m_Points").intValue = points;
        serialized.FindProperty("m_StreakBonus").intValue = streakBonus;
        serialized.FindProperty("m_IsHazard").boolValue = isHazard;
        serialized.FindProperty("m_SpawnWeight").floatValue = spawnWeight;
        serialized.FindProperty("m_PowerUp").enumValueIndex = (int)powerUp;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return fruitType;
    }
}

/// <summary>
/// The scoring rules: points, the combo multiplier, lives, fruit to avoid, and the end of a round.
/// </summary>
public class ScoreManagerTests
{
    const string k_BestScoreKey = "FruitDropAR.HighScore";

    GameObject m_Object;
    ScoreManager m_Score;
    FruitType m_Red;
    FruitType m_Golden;
    FruitType m_Rotten;
    bool m_HadBestScore;
    int m_BestScore;

    [SetUp]
    public void SetUp()
    {
        // Scoring saves a new best score, so the editor's own one is put back afterwards.
        m_HadBestScore = PlayerPrefs.HasKey(k_BestScoreKey);
        m_BestScore = PlayerPrefs.GetInt(k_BestScoreKey, 0);

        m_Object = new GameObject("Score Test");
        m_Score = m_Object.AddComponent<ScoreManager>();

        // Awake does not run for a component added in Edit mode, so the round is started by hand.
        m_Score.ResetRound();
        m_Red = TestFruit.Make(10);
        m_Golden = TestFruit.Make(100, streakBonus: 2);
        m_Rotten = TestFruit.Make(-20, isHazard: true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Object);
        Object.DestroyImmediate(m_Red);
        Object.DestroyImmediate(m_Golden);
        Object.DestroyImmediate(m_Rotten);
        if (m_HadBestScore)
            PlayerPrefs.SetInt(k_BestScoreKey, m_BestScore);
        else
            PlayerPrefs.DeleteKey(k_BestScoreKey);
    }

    void Catch(FruitType fruitType, int times = 1)
    {
        for (int i = 0; i < times; i++)
            m_Score.Apply(fruitType, true);
    }

    [Test]
    public void TwelveCatchesInARow_ScoreWithARisingMultiplier()
    {
        // 5 at x1, 5 at x2, 2 at x3.
        Catch(m_Red, 12);
        Assert.AreEqual(5 * 10 + 5 * 20 + 2 * 30, m_Score.score);
        Assert.AreEqual(12, m_Score.streak);
        Assert.AreEqual(3, m_Score.multiplier);
    }

    [Test]
    public void TheMultiplier_StopsAtFive()
    {
        // 5 each at x1 to x4, then 10 at x5.
        Catch(m_Red, 30);
        Assert.AreEqual(50 + 100 + 150 + 200 + 10 * 50, m_Score.score);
        Assert.AreEqual(5, m_Score.multiplier);
    }

    [Test]
    public void APerfectCatch_AddsFivePointsBeforeTheMultiplier()
    {
        m_Score.Apply(m_Red, true, isPerfect: true);
        Assert.AreEqual(15, m_Score.score);
        Assert.IsTrue(m_Score.isPerfectCatch);
        Catch(m_Red, 4);
        Assert.IsFalse(m_Score.isPerfectCatch);

        // The sixth in a row scores x2.
        m_Score.Apply(m_Red, true, isPerfect: true);
        Assert.AreEqual(15 + 4 * 10 + 2 * 15, m_Score.score);
        Assert.AreEqual(2, m_Score.perfectCount);
        m_Score.Apply(m_Rotten, true, isPerfect: true);
        Assert.AreEqual(2, m_Score.perfectCount, "there is no perfect way to catch rotten fruit");
        m_Score.ResetRound();
        Assert.AreEqual(0, m_Score.perfectCount);
    }

    [Test]
    public void TheCatchSound_RisesThroughAScale_AndAgainWithEachMultiplier()
    {
        Assert.AreEqual(1f, GameAudio.CatchPitch(0), 0.0001f);
        Assert.AreEqual(Mathf.Pow(2f, 9f / 12f), GameAudio.CatchPitch(4), 0.0001f);
        Assert.AreEqual(Mathf.Pow(2f, 1f / 12f), GameAudio.CatchPitch(5), 0.0001f);
        Assert.AreEqual(GameAudio.CatchPitch(24), GameAudio.CatchPitch(500), 0.0001f, "it stops rising");
    }

    [Test]
    public void AMissInAFruitRush_CostsNothing()
    {
        Catch(m_Red, 6);
        m_Score.Apply(m_Red, false, isBonus: true);
        Assert.AreEqual(6, m_Score.streak);
        Assert.AreEqual(3, m_Score.lives);
        m_Score.Apply(m_Red, true, isBonus: true);
        Assert.AreEqual(50 + 2 * 20, m_Score.score, "a catch counts as always");
    }

    [Test]
    public void AMiss_EndsTheStreakAndCostsALife()
    {
        Catch(m_Red, 6);
        m_Score.Apply(m_Red, false);
        Assert.AreEqual(70, m_Score.score);
        Assert.AreEqual(0, m_Score.streak);
        Assert.AreEqual(1, m_Score.multiplier);
        Assert.AreEqual(2, m_Score.lives);
    }

    [Test]
    public void AGoldenApple_AddsTwoExtraCatchesToTheStreak()
    {
        Catch(m_Red, 2);
        Catch(m_Golden);
        Assert.AreEqual(120, m_Score.score);
        Assert.AreEqual(5, m_Score.streak);

        // The streak of 5 means the next catch already scores double.
        Catch(m_Red);
        Assert.AreEqual(140, m_Score.score);
    }

    [Test]
    public void ARottenApple_LeftToFall_ChangesNothing()
    {
        Catch(m_Red, 3);
        m_Score.Apply(m_Rotten, false);
        Assert.AreEqual(30, m_Score.score);
        Assert.AreEqual(3, m_Score.streak);
        Assert.AreEqual(3, m_Score.lives);
    }

    [Test]
    public void ARottenApple_Caught_CostsPointsTheStreakAndALife()
    {
        Catch(m_Red, 3);
        Catch(m_Rotten);
        Assert.AreEqual(10, m_Score.score);
        Assert.AreEqual(0, m_Score.streak);
        Assert.AreEqual(2, m_Score.lives);
    }

    [Test]
    public void TheScore_NeverGoesBelowZero()
    {
        Catch(m_Red);
        Catch(m_Rotten);
        Assert.AreEqual(0, m_Score.score);
    }

    [Test]
    public void TheThirdLostLife_EndsTheRoundOnce_AndLaterFruitIsIgnored()
    {
        int ended = 0;
        m_Score.outOfLives += () => ended++;
        Catch(m_Red);
        m_Score.Apply(m_Red, false);
        m_Score.Apply(m_Red, false);
        Assert.AreEqual(0, ended);
        m_Score.Apply(m_Red, false);
        Assert.AreEqual(1, ended);
        Assert.AreEqual(0, m_Score.lives);

        // Fruit still in the air when the round ends must not change the result.
        Catch(m_Red);
        m_Score.Apply(m_Red, false);
        Assert.AreEqual(10, m_Score.score);
        Assert.AreEqual(1, ended);
    }

    [Test]
    public void ThePlannedRoundOfTheSimTest_Scores205()
    {
        var green = TestFruit.Make(15);
        var orange = TestFruit.Make(20);
        var lemon = TestFruit.Make(30);
        Catch(m_Red, 2);                    // 20
        Catch(m_Golden);                    // 120, streak 5
        Catch(m_Red);                       // 140 (x2)
        m_Score.Apply(m_Rotten, false);     // let fall
        Catch(m_Red);                       // 160 (x2)
        Catch(m_Rotten);                    // 140, 2 lives
        m_Score.Apply(m_Red, false);        // 1 life
        Catch(green);                       // 155
        Catch(orange);                      // 175
        Catch(lemon);                       // 205
        m_Score.Apply(m_Red, false);        // 0 lives
        Assert.AreEqual(205, m_Score.score);
        Assert.AreEqual(0, m_Score.lives);

        // The Game Over stats: 8 good fruit (the rotten catch does not count), best streak 7 before the rotten
        // apple reset it.
        Assert.AreEqual(8, m_Score.caughtCount);
        Assert.AreEqual(7, m_Score.bestStreak);
        Object.DestroyImmediate(green);
        Object.DestroyImmediate(orange);
        Object.DestroyImmediate(lemon);
    }

    [Test]
    public void EachCatch_IsReportedWithWhatItChangedTheScoreBy()
    {
        var reported = new System.Collections.Generic.List<int>();
        m_Score.fruitScored += (fruitType, points) => reported.Add(points);
        Catch(m_Red, 5);
        Catch(m_Red);
        m_Score.Apply(m_Red, false);
        Catch(m_Rotten);
        m_Score.Apply(m_Rotten, false);

        // Five at x1, one at x2, nothing for the miss, -20 for the rotten catch, nothing for a rotten fall.
        CollectionAssert.AreEqual(new[] { 10, 10, 10, 10, 10, 20, -20 }, reported);
    }

    [Test]
    public void ARottenCatchNearZero_IsReportedAsWhatItReallyTook()
    {
        int reported = 0;
        m_Score.fruitScored += (fruitType, points) => reported = points;
        Catch(m_Red);
        Catch(m_Rotten);
        Assert.AreEqual(-10, reported);
    }

    [Test]
    public void ANewRound_ClearsTheScoreAndKeepsTheBest()
    {
        Catch(m_Red, 5);
        Assert.IsTrue(m_Score.isNewHighScore);
        m_Score.ResetRound();
        Assert.AreEqual(0, m_Score.score);
        Assert.AreEqual(0, m_Score.streak);
        Assert.AreEqual(3, m_Score.lives);
        Assert.AreEqual(50, m_Score.highScore);
        Assert.IsFalse(m_Score.isNewHighScore);
        Assert.AreEqual(0, m_Score.caughtCount);
        Assert.AreEqual(0, m_Score.bestStreak);
    }

    [Test]
    public void TheWayToTheNextMultiplier_FillsUpAndStartsAgain()
    {
        Assert.AreEqual(0f, m_Score.comboProgress, 0.001f);
        Catch(m_Red, 4);
        Assert.AreEqual(0.8f, m_Score.comboProgress, 0.001f);
        Catch(m_Red);
        Assert.AreEqual(0f, m_Score.comboProgress, 0.001f);
        Catch(m_Red, 20);
        Assert.AreEqual(1f, m_Score.comboProgress, 0.001f);
    }

    [Test]
    public void CatchesAreCounted_PerKindOfFruit()
    {
        Catch(m_Red, 3);
        Catch(m_Golden);
        Catch(m_Rotten);
        Assert.AreEqual(3, m_Score.CaughtOf(m_Red));
        Assert.AreEqual(1, m_Score.CaughtOf(m_Golden));
        Assert.AreEqual(0, m_Score.CaughtOf(m_Rotten));
        m_Score.ResetRound();
        Assert.AreEqual(0, m_Score.CaughtOf(m_Red));
    }

    [TestCase(300, 0, "Your first score to beat")]
    [TestCase(300, 200, "100 more than your old best")]
    [TestCase(180, 200, "Only 20 short of your best, 200")]
    [TestCase(200, 200, "Level with your best!")]
    [TestCase(50, 200, "Best 200")]
    [TestCase(0, 0, "No points this time")]
    public void TheLineUnderTheFinalScore_ComparesItWithTheBest(int score, int best, string expected)
    {
        Assert.AreEqual(expected, GameOverScreen.BestLine(score, best));
    }
}
