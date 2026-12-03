using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The scoring rules of the power-ups (double points, shield, extra heart) and which one drops next.
/// </summary>
public class PowerUpTests
{
    const string k_BestScoreKey = "FruitDropAR.HighScore";

    GameObject m_Object;
    ScoreManager m_Score;
    FruitType m_Red;
    FruitType m_Rotten;
    FruitType m_Magnet;
    FruitType m_Shield;
    FruitType m_Heart;
    bool m_HadBestScore;
    int m_BestScore;

    [SetUp]
    public void SetUp()
    {
        m_HadBestScore = PlayerPrefs.HasKey(k_BestScoreKey);
        m_BestScore = PlayerPrefs.GetInt(k_BestScoreKey, 0);
        m_Object = new GameObject("Power-up Test");
        m_Score = m_Object.AddComponent<ScoreManager>();
        m_Score.ResetRound();
        m_Red = TestFruit.Make(10);
        m_Rotten = TestFruit.Make(-20, isHazard: true);
        m_Magnet = TestFruit.Make(0, powerUp: PowerUpType.Magnet);
        m_Shield = TestFruit.Make(0, powerUp: PowerUpType.Shield);
        m_Heart = TestFruit.Make(0, spawnWeight: 2f, powerUp: PowerUpType.ExtraHeart);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Object);
        foreach (var type in new[] { m_Red, m_Rotten, m_Magnet, m_Shield, m_Heart })
            Object.DestroyImmediate(type);

        if (m_HadBestScore)
            PlayerPrefs.SetInt(k_BestScoreKey, m_BestScore);
        else
            PlayerPrefs.DeleteKey(k_BestScoreKey);
    }

    [Test]
    public void DoublePoints_GoOnTopOfTheCombo()
    {
        for (int i = 0; i < 5; i++)
            m_Score.Apply(m_Red, true);

        m_Score.pointsFactor = 2;
        m_Score.Apply(m_Red, true);

        // Five at x1, then one at x2 doubled.
        Assert.AreEqual(50 + 40, m_Score.score);
    }

    [Test]
    public void DoublePoints_DoNotDoubleWhatARottenCatchTakes()
    {
        for (int i = 0; i < 3; i++)
            m_Score.Apply(m_Red, true);

        m_Score.pointsFactor = 2;
        m_Score.Apply(m_Rotten, true);
        Assert.AreEqual(30 - 20, m_Score.score);
    }

    [Test]
    public void AShield_BlocksOneMissAndKeepsTheStreak()
    {
        int used = 0;
        m_Score.shieldUsed += () => used++;
        m_Score.Apply(m_Red, true);
        m_Score.Apply(m_Red, true);
        m_Score.GiveShield();
        m_Score.Apply(m_Red, false);
        Assert.AreEqual(3, m_Score.lives);
        Assert.AreEqual(2, m_Score.streak);
        Assert.AreEqual(1, used);

        m_Score.Apply(m_Red, false);
        Assert.AreEqual(2, m_Score.lives);
        Assert.AreEqual(0, m_Score.streak);
        Assert.AreEqual(1, used);
    }

    [Test]
    public void AShield_BlocksARottenCatch()
    {
        m_Score.Apply(m_Red, true);
        m_Score.GiveShield();
        m_Score.Apply(m_Rotten, true);
        Assert.AreEqual(10, m_Score.score);
        Assert.AreEqual(3, m_Score.lives);
        Assert.AreEqual(1, m_Score.streak);
        Assert.IsFalse(m_Score.hasShield);
    }

    [Test]
    public void AShield_IsKeptWhenNothingGoesWrong()
    {
        m_Score.GiveShield();
        m_Score.Apply(m_Red, true);
        m_Score.Apply(m_Rotten, false);
        m_Score.Apply(m_Red, false, isBonus: true);
        Assert.IsTrue(m_Score.hasShield);
    }

    [Test]
    public void AnExtraHeart_GivesBackALifeButNeverAFourth()
    {
        m_Score.Apply(m_Red, false);
        m_Score.AddLife();
        Assert.AreEqual(3, m_Score.lives);
        m_Score.AddLife();
        Assert.AreEqual(3, m_Score.lives);
    }

    [Test]
    public void AnExtraHeart_DoesNotBringBackAnEndedRound()
    {
        for (int i = 0; i < 3; i++)
            m_Score.Apply(m_Red, false);

        m_Score.AddLife();
        Assert.AreEqual(0, m_Score.lives);
    }

    [Test]
    public void APowerUp_ChangesNothingByItself()
    {
        m_Score.Apply(m_Red, true);
        m_Score.Apply(m_Magnet, false);
        m_Score.Apply(m_Magnet, true);
        Assert.AreEqual(10, m_Score.score);
        Assert.AreEqual(3, m_Score.lives);
        Assert.AreEqual(1, m_Score.streak);
        Assert.AreEqual(1, m_Score.caughtCount);
    }

    [Test]
    public void ANewRound_StartsWithoutPowerUps()
    {
        m_Score.GiveShield();
        m_Score.pointsFactor = 2;
        m_Score.ResetRound();
        Assert.IsFalse(m_Score.hasShield);
        Assert.AreEqual(1, m_Score.pointsFactor);
    }

    [Test]
    public void EverythingThatFalls_PassesTheRimBeforeItTouchesTheFloor()
    {
        var basket = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" });
        float rim = 0f;
        foreach (string guid in basket)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (prefab.TryGetComponent(out CatchDetector catcher))
                rim = catcher.rimHeight;
        }

        Assert.Greater(rim, 0f, "no basket prefab");
        string[] types = UnityEditor.AssetDatabase.FindAssets("t:FruitType", new[] { "Assets/Data" });
        Assert.AreEqual(11, types.Length);
        foreach (string guid in types)
        {
            var type = UnityEditor.AssetDatabase.LoadAssetAtPath<FruitType>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            Assert.Less(type.radius, rim, type.displayName);
        }
    }

    [Test]
    public void TheNextPowerUp_GoesByWeight()
    {
        // 1, 1 and 2: a quarter, a quarter and a half.
        var types = new List<FruitType> { m_Magnet, m_Shield, m_Heart };
        Assert.AreSame(m_Magnet, PowerUpManager.Pick(types, true, p => false, 0.2f));
        Assert.AreSame(m_Shield, PowerUpManager.Pick(types, true, p => false, 0.3f));
        Assert.AreSame(m_Heart, PowerUpManager.Pick(types, true, p => false, 0.6f));
        Assert.AreSame(m_Heart, PowerUpManager.Pick(types, true, p => false, 1f));
    }

    [Test]
    public void TheHeart_OnlyDropsWhenOneIsMissing()
    {
        var types = new List<FruitType> { m_Magnet, m_Shield, m_Heart };
        for (float roll = 0f; roll <= 1f; roll += 0.1f)
            Assert.AreNotSame(m_Heart, PowerUpManager.Pick(types, false, p => false, roll));
    }

    [Test]
    public void APowerUpThatIsWorking_DoesNotDropAgain()
    {
        var types = new List<FruitType> { m_Magnet, m_Shield, m_Heart };
        for (float roll = 0f; roll <= 1f; roll += 0.1f)
            Assert.AreSame(m_Shield, PowerUpManager.Pick(types, false, p => p == PowerUpType.Magnet, roll));

        Assert.IsNull(PowerUpManager.Pick(types, false, p => true, 0.5f));
    }
}
