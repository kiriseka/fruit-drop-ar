using System;
using UnityEngine;

/// <summary>
/// A fruit falling from the rooftop. It drops straight down at a steady speed, counts as caught if it passes
/// down through the basket rim, and as missed when it reaches the floor. Either way it reports back at once to
/// whoever launched it. A missed fruit hides itself; a caught one first drops into the basket. After that it is
/// released for the next drop.
/// </summary>
public class Fruit : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Degrees per second the fruit turns while it falls.")]
    float m_SpinSpeed = 90f;

    [SerializeField]
    [Tooltip("Seconds a caught fruit takes to drop into the basket and shrink away among the fruit there.")]
    float m_SettleSeconds = 0.2f;

    FruitType m_Type;
    FloorBasketFollower m_Floor;
    CatchDetector m_Catcher;
    float m_SpeedFactor;
    float m_StartHeight;
    bool m_IsBonus;
    bool m_IsFalling;
    bool m_IsPerfect;
    float m_SettleAge;
    Vector3 m_SettleFrom;
    Vector3 m_FullScale;
    Action<Fruit> m_Released;

    /// <summary>
    /// True from launch until the fruit is caught or reaches the floor. A caught fruit stays visible a moment longer.
    /// </summary>
    public bool isFalling => m_IsFalling;

    /// <summary>
    /// True when the fruit was caught close to the middle of the basket.
    /// </summary>
    public bool isPerfect => m_IsPerfect;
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
    /// How fast the fruit is falling, in meters per second: its type's speed times the round's speed factor,
    /// less during slow time.
    /// </summary>
    public float speed => m_Type != null ? m_Type.fallSpeed * m_SpeedFactor * timeFactor : 0f;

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

    void Awake()
    {
        m_FullScale = transform.localScale;
    }

    /// <summary>
    /// How fast time passes for this fruit: 1 normally, less during slow time.
    /// </summary>
    public float timeFactor { get; set; } = 1f;

    /// <summary>
    /// Moves the fruit over the floor toward a point, at most <paramref name="distance"/> meters, without changing
    /// its height. The landing spot moves with it.
    /// </summary>
    public void MoveSideways(Vector3 target, float distance)
    {
        var position = transform.position;
        target.y = position.y;
        transform.position = Vector3.MoveTowards(position, target, distance);
    }

    /// <summary>
    /// Starts a fall from <paramref name="position"/>. <paramref name="landed"/> is called once, with true for a catch
    /// and false for a miss. <paramref name="released"/> is called when the fruit has hidden itself and can be used again.
    /// </summary>
    public void Launch(FruitType fruitType, Vector3 position, float speedFactor, FloorBasketFollower floor, Action<Fruit, bool> landed, bool isBonus = false, Action<Fruit> released = null)
    {
        m_Type = fruitType;
        m_SpeedFactor = speedFactor;
        m_Floor = floor;
        m_Landed = landed;
        m_IsBonus = isBonus;
        m_Released = released;
        m_IsFalling = true;
        m_IsPerfect = false;
        m_StartHeight = floor != null ? position.y - floor.floorHeight : 0f;
        isPaused = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        gameObject.SetActive(true);
        transform.localScale = m_FullScale;
    }

    void Update()
    {
        if (!m_IsFalling)
        {
            Settle();
            return;
        }

        if (isPaused || m_Type == null || m_Floor == null)
            return;

        var from = transform.position;
        var to = from + Vector3.down * (speed * Time.deltaTime);
        transform.position = to;
        transform.Rotate(0f, m_SpinSpeed * timeFactor * Time.deltaTime, 0f, Space.World);

        // The basket is created once tracking starts, so look for its catcher until it exists.
        if (m_Catcher == null && m_Floor.basket != null)
            m_Catcher = m_Floor.basket.GetComponent<CatchDetector>();

        if (m_Catcher != null && m_Floor.isBasketVisible && m_Catcher.IsCatch(from, to, out float distance))
        {
            m_IsPerfect = !m_Type.isHazard && !m_Type.isPowerUp && distance <= m_Catcher.perfectRadius;
            Land(true);
        }
        else if (to.y - m_Type.radius <= m_Floor.floorHeight)
        {
            Land(false);
        }
    }

    void Land(bool caught)
    {
        m_IsFalling = false;
        m_SettleAge = 0f;
        m_SettleFrom = transform.position;
        if (!caught)
            gameObject.SetActive(false);

        var landed = m_Landed;
        m_Landed = null;
        landed?.Invoke(this, caught);
        if (!caught)
            Release();
    }

    // The score has counted already; this is only for the eye. The fruit goes to the middle of the basket,
    // wherever the basket has moved to meanwhile, and shrinks so that it does not poke through the fruit there.
    void Settle()
    {
        m_SettleAge += Time.deltaTime;
        float t = Mathf.Clamp01(m_SettleAge / Mathf.Max(0.01f, m_SettleSeconds));
        var target = m_Catcher != null ? m_Catcher.transform.position + Vector3.up * 0.03f : m_SettleFrom;
        transform.position = Vector3.Lerp(m_SettleFrom, target, t);
        transform.localScale = m_FullScale * Mathf.Lerp(1f, 0.35f, t * t);
        if (t >= 1f)
        {
            gameObject.SetActive(false);
            Release();
        }
    }

    /// <summary>
    /// Takes the fruit away at once, whatever it is doing, without counting it as caught or missed.
    /// </summary>
    public void Withdraw()
    {
        m_IsFalling = false;
        m_Landed = null;
        gameObject.SetActive(false);
        Release();
    }

    void Release()
    {
        var released = m_Released;
        m_Released = null;
        released?.Invoke(this);
    }
}
