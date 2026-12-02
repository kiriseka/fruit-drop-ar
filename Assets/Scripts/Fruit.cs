using System;
using UnityEngine;

/// <summary>
/// A fruit falling from the rooftop. It drops straight down at a steady speed, counts as caught if it passes
/// down through the basket rim, and as missed when it reaches the floor. Either way it hides itself and reports
/// back to whoever launched it, which can reuse it for the next drop.
/// </summary>
public class Fruit : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Degrees per second the fruit turns while it falls.")]
    float m_SpinSpeed = 90f;

    FruitType m_Type;
    FloorBasketFollower m_Floor;
    CatchDetector m_Catcher;
    float m_SpeedFactor;
    float m_StartHeight;
    bool m_IsBonus;
    Action<Fruit, bool> m_Landed;

    /// <summary>
    /// What kind of fruit this is, set at launch.
    /// </summary>
    public FruitType type => m_Type;

    /// <summary>
    /// The floor the fruit falls toward, set at launch.
    /// </summary>
    public FloorBasketFollower floor => m_Floor;

    /// <summary>
    /// How fast the fruit is falling, in meters per second: its type's speed times the round's speed factor.
    /// </summary>
    public float speed => m_Type != null ? m_Type.fallSpeed * m_SpeedFactor : 0f;

    /// <summary>
    /// Fruit of a Fruit Rush: a miss costs nothing. Set at launch.
    /// </summary>
    public bool isBonus => m_IsBonus;

    /// <summary>
    /// Seconds until the fruit touches the floor at its present speed.
    /// </summary>
    public float secondsToLand => m_Type == null || m_Floor == null ? 0f
        : Mathf.Max(0f, transform.position.y - m_Type.radius - m_Floor.floorHeight) / Mathf.Max(0.01f, speed);

    /// <summary>
    /// The point on the floor right under the fruit.
    /// </summary>
    public Vector3 landingSpot
    {
        get
        {
            var spot = transform.position;
            if (m_Floor != null)
                spot.y = m_Floor.floorHeight;

            return spot;
        }
    }

    /// <summary>
    /// How far down the fruit is: 0 where it started on the rooftop, 1 when it touches the floor.
    /// </summary>
    public float fallProgress
    {
        get
        {
            if (m_Type == null || m_Floor == null)
                return 0f;

            return Mathf.InverseLerp(m_StartHeight, m_Type.radius, transform.position.y - m_Floor.floorHeight);
        }
    }

    /// <summary>
    /// While true the fruit hangs where it is, for example while tracking is lost.
    /// Pausing this way rather than with Time.timeScale keeps the basket following the phone.
    /// </summary>
    public bool isPaused { get; set; }

    /// <summary>
    /// Starts a fall from <paramref name="position"/>. <paramref name="landed"/> is called once, with true for a catch
    /// and false for a miss.
    /// </summary>
    public void Launch(FruitType fruitType, Vector3 position, float speedFactor, FloorBasketFollower floor, Action<Fruit, bool> landed, bool isBonus = false)
    {
        m_Type = fruitType;
        m_SpeedFactor = speedFactor;
        m_Floor = floor;
        m_Landed = landed;
        m_IsBonus = isBonus;
        m_StartHeight = floor != null ? position.y - floor.floorHeight : 0f;
        isPaused = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        gameObject.SetActive(true);
    }

    void Update()
    {
        if (isPaused || m_Type == null || m_Floor == null)
            return;

        var from = transform.position;
        var to = from + Vector3.down * (speed * Time.deltaTime);
        transform.position = to;
        transform.Rotate(0f, m_SpinSpeed * Time.deltaTime, 0f, Space.World);

        // The basket is created once tracking starts, so look for its catcher until it exists.
        if (m_Catcher == null && m_Floor.basket != null)
            m_Catcher = m_Floor.basket.GetComponent<CatchDetector>();

        if (m_Catcher != null && m_Floor.isBasketVisible && m_Catcher.IsCatch(from, to))
            Land(true);
        else if (to.y - m_Type.radius <= m_Floor.floorHeight)
            Land(false);
    }

    void Land(bool caught)
    {
        gameObject.SetActive(false);
        var landed = m_Landed;
        m_Landed = null;
        landed?.Invoke(this, caught);
    }
}
