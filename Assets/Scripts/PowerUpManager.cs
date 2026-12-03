using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drops power-ups now and then during a round and runs the one that is caught until its time is up.
/// A power-up falls in the place of a fruit and is caught like one; missing it costs nothing. What it does to the score and the lives
/// is up to <see cref="ScoreManager"/>, and slow time is a factor on the spawner, never <c>Time.timeScale</c>.
/// Every timer here counts play time, so a pause uses nothing up, and slow time does not stretch the others.
/// </summary>
public class PowerUpManager : MonoBehaviour
{
    [SerializeField]
    [Tooltip("The power-ups that can drop.")]
    FruitType[] m_Types;

    [SerializeField]
    [Tooltip("Drops the power-ups among the fruit. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Lives, shield and points factor. Found in the scene when left empty.")]
    ScoreManager m_Score;

    [SerializeField]
    [Tooltip("Tells when a round is being played. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Gives the basket, which the magnet pulls fruit to. Found in the scene when left empty.")]
    FloorBasketFollower m_Floor;

    [Header("When they drop")]
    [SerializeField]
    [Tooltip("Seconds of play until the first power-up.")]
    float m_FirstDropSeconds = 20f;

    [SerializeField]
    [Tooltip("Shortest and longest time from one power-up to the next, in seconds of play.")]
    Vector2 m_DropInterval = new Vector2(18f, 28f);

    [Header("What they do")]
    [SerializeField]
    [Tooltip("Seconds the magnet lasts.")]
    float m_MagnetSeconds = 6f;

    [SerializeField]
    [Tooltip("Fruit landing this close to the basket, in meters, is pulled into it.")]
    float m_MagnetRadius = 0.45f;

    [SerializeField]
    [Tooltip("How fast the magnet moves fruit sideways, in meters per second.")]
    float m_MagnetSpeed = 1.3f;

    [SerializeField]
    [Tooltip("The magnet takes hold of fruit this many seconds before it lands.")]
    float m_MagnetReachSeconds = 0.9f;

    [SerializeField]
    [Tooltip("Seconds slow time lasts.")]
    float m_SlowSeconds = 6f;

    [SerializeField]
    [Tooltip("Speed of the fruit and the round during slow time, compared with normal.")]
    float m_SlowFactor = 0.5f;

    [SerializeField]
    [Tooltip("Seconds double points last.")]
    float m_DoubleSeconds = 8f;

    readonly Dictionary<PowerUpType, float> m_Remaining = new Dictionary<PowerUpType, float>();
    readonly List<PowerUpType> m_Ended = new List<PowerUpType>();
    float m_TimeUntilDrop;

    /// <summary>
    /// Called with the power-up each time one is caught and starts to work.
    /// </summary>
    public event Action<FruitType> activated;

    /// <summary>
    /// Called when the time of a power-up is up.
    /// </summary>
    public event Action<PowerUpType> ended;

    /// <summary>
    /// Development switch: false drops none, for scripted rounds whose fruit has to be known beforehand.
    /// </summary>
    public bool dropsEnabled { get; set; } = true;

    /// <summary>
    /// The power-ups that can drop, in the order the HUD shows them.
    /// </summary>
    public IReadOnlyList<FruitType> types => m_Types;

    /// <summary>
    /// How close fruit has to land for the magnet to pull it in, in meters.
    /// </summary>
    public float magnetRadius => m_MagnetRadius;

    /// <summary>
    /// Seconds of play until the next power-up drops.
    /// </summary>
    public float timeUntilDrop => m_TimeUntilDrop;

    void Awake()
    {
        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Floor == null)
            m_Floor = FindAnyObjectByType<FloorBasketFollower>();
    }

    void OnEnable()
    {
        m_Spawner.fruitLanded += OnFruitLanded;
        m_Game.stateChanged += OnStateChanged;
    }

    void OnDisable()
    {
        m_Spawner.fruitLanded -= OnFruitLanded;
        m_Game.stateChanged -= OnStateChanged;
    }

    /// <summary>
    /// Seconds a power-up still works, or 0 when it does not. The shield has no time limit and is not counted here.
    /// </summary>
    public float Remaining(PowerUpType powerUp)
    {
        return m_Remaining.TryGetValue(powerUp, out float seconds) ? seconds : 0f;
    }

    /// <summary>
    /// Seconds a power-up works from the moment it is caught, or 0 for one that has no time limit.
    /// </summary>
    public float Duration(PowerUpType powerUp)
    {
        return powerUp switch
        {
            PowerUpType.Magnet => m_MagnetSeconds,
            PowerUpType.SlowTime => m_SlowSeconds,
            PowerUpType.DoublePoints => m_DoubleSeconds,
            _ => 0f,
        };
    }

    /// <summary>
    /// True while a power-up works; for the shield, until it has blocked something.
    /// </summary>
    public bool IsActive(PowerUpType powerUp)
    {
        return powerUp == PowerUpType.Shield ? m_Score.hasShield : Remaining(powerUp) > 0f;
    }

    void OnStateChanged(GameStateManager.GameState state)
    {
        if (state != GameStateManager.GameState.Countdown && state != GameStateManager.GameState.GameOver && state != GameStateManager.GameState.Scanning)
            return;

        // A new round, or the end of one: nothing carries over.
        m_TimeUntilDrop = m_FirstDropSeconds;
        foreach (var powerUp in new List<PowerUpType>(m_Remaining.Keys))
            End(powerUp);
    }

    void Update()
    {
        if (m_Game.state != GameStateManager.GameState.Playing || !m_Spawner.isSpawning || m_Spawner.isPaused)
            return;

        CountDown();
        if (Remaining(PowerUpType.Magnet) > 0f)
            PullFruit();

        // A Fruit Rush is a treat of its own, so the next power-up waits until it is over.
        if (!dropsEnabled || m_Spawner.isRush)
            return;

        m_TimeUntilDrop -= Time.deltaTime;
        if (m_TimeUntilDrop > 0f)
            return;

        var next = Pick(m_Types, m_Score.lives < m_Score.startingLives, IsActive, UnityEngine.Random.value);

        // It takes the place of the next drop. With nothing to offer it is tried again a moment later.
        if (next != null)
            m_Spawner.nextPowerUp = next;

        m_TimeUntilDrop = next != null ? UnityEngine.Random.Range(m_DropInterval.x, m_DropInterval.y) : 0.5f;
    }

    /// <summary>
    /// Picks the next power-up by spawn weight: never one that is working already, and the extra heart only when a
    /// heart is missing. <paramref name="roll"/> is a random number from 0 to 1, passed in so the pick can be tested.
    /// </summary>
    public static FruitType Pick(IReadOnlyList<FruitType> types, bool heartMissing, Func<PowerUpType, bool> isActive, float roll)
    {
        bool CanDrop(FruitType type) => type != null && type.spawnWeight > 0f && !isActive(type.powerUp) && (type.powerUp != PowerUpType.ExtraHeart || heartMissing);
        float total = 0f;
        foreach (var type in types)
            total += CanDrop(type) ? type.spawnWeight : 0f;

        FruitType last = null;
        float cumulative = 0f;
        foreach (var type in types)
        {
            if (!CanDrop(type))
                continue;

            cumulative += type.spawnWeight;
            last = type;
            if (roll * total < cumulative)
                return type;
        }

        return last;
    }

    void OnFruitLanded(Fruit fruit, bool caught)
    {
        if (caught && fruit.type.isPowerUp)
            Activate(fruit.type);
    }

    /// <summary>
    /// Starts a power-up as if it had been caught. Catching one that is working already starts its time again.
    /// </summary>
    public void Activate(FruitType type)
    {
        var powerUp = type.powerUp;
        switch (powerUp)
        {
            case PowerUpType.Shield:
                m_Score.GiveShield();
                break;

            case PowerUpType.ExtraHeart:
                m_Score.AddLife();
                break;

            case PowerUpType.SlowTime:
                m_Spawner.timeFactor = m_SlowFactor;
                break;

            case PowerUpType.DoublePoints:
                m_Score.pointsFactor = 2;
                break;
        }

        if (Duration(powerUp) > 0f)
            m_Remaining[powerUp] = Duration(powerUp);

        Debug.Log($"[PowerUpManager] {type.displayName} caught");
        activated?.Invoke(type);
    }

    void CountDown()
    {
        m_Ended.Clear();
        foreach (var powerUp in new List<PowerUpType>(m_Remaining.Keys))
        {
            m_Remaining[powerUp] -= Time.deltaTime;
            if (m_Remaining[powerUp] <= 0f)
                m_Ended.Add(powerUp);
        }

        foreach (var powerUp in m_Ended)
            End(powerUp);
    }

    void End(PowerUpType powerUp)
    {
        m_Remaining.Remove(powerUp);
        if (powerUp == PowerUpType.SlowTime)
            m_Spawner.timeFactor = 1f;
        else if (powerUp == PowerUpType.DoublePoints)
            m_Score.pointsFactor = 1;

        Debug.Log($"[PowerUpManager] {powerUp} over");
        ended?.Invoke(powerUp);
    }

    // Fruit about to land near the basket slides over to it. The landing ring goes with it, so it is clear why.
    void PullFruit()
    {
        if (m_Floor.basket == null || !m_Floor.isBasketVisible)
            return;

        var basket = m_Floor.basket.transform.position;
        foreach (var fruit in m_Spawner.activeFruit)
        {
            if (fruit.type.isHazard || fruit.type.isPowerUp || fruit.secondsToLand > m_MagnetReachSeconds)
                continue;

            var away = fruit.landingSpot - basket;
            away.y = 0f;
            if (away.magnitude <= m_MagnetRadius)
                fruit.MoveSideways(basket, m_MagnetSpeed * Time.deltaTime);
        }
    }
}
