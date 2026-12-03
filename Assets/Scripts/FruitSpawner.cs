using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Drops fruit from a virtual rooftop above the detected floor while a round is running.
/// Every fruit gets a landing spot the player can reach: on the detected floor, ahead of the phone and inside
/// the band the basket covers, and within a comfortable turn of the fruit that lands just before and after it.
/// Every so often a Fruit Rush pours down good fruit only. Fruit is reused from a pool instead of being created
/// for every drop.
/// </summary>
public class FruitSpawner : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Keeps the basket on the floor. Gives the floor height and which spots are on the detected floor.")]
    FloorBasketFollower m_Floor;

    [SerializeField]
    [Tooltip("Kinds of fruit to drop. Each drop picks one at random by its spawn weight.")]
    FruitType[] m_FruitTypes;

    [SerializeField]
    [Tooltip("How the round gets harder over time. Without it the pace, spread and fall speed stay as set below, " +
        "and fruit to avoid keeps the share its weight gives it.")]
    DifficultyCurve m_Difficulty;

    [SerializeField]
    [Tooltip("Height of the rooftop above the floor, in meters, where fruit appears. " +
        "Above the phone, so fruit falls into view rather than appearing in it.")]
    float m_RooftopHeight = 2.5f;

    [SerializeField]
    [Tooltip("Seconds between drops when there is no difficulty curve.")]
    float m_SpawnInterval = 2f;

    [SerializeField]
    [Tooltip("Seconds from the start of a round to the first drop.")]
    float m_FirstSpawnDelay = 0.5f;

    [SerializeField]
    [Tooltip("Closest a landing spot can be to the player, in meters, measured along the floor.")]
    float m_MinLandingDistance = 0.8f;

    [SerializeField]
    [Tooltip("Farthest a landing spot can be from the player, in meters, measured along the floor.")]
    float m_MaxLandingDistance = 2.5f;

    [SerializeField]
    [Tooltip("How far to either side of straight ahead, in degrees, a landing spot can be when there is no difficulty curve.")]
    float m_LandingHalfAngle = 20f;

    [SerializeField]
    [Tooltip("Random spots tried for each drop before skipping it, for when little floor has been detected.")]
    int m_LandingAttempts = 10;

    [SerializeField]
    [Tooltip("Seconds until a drop skipped for lack of floor is tried again.")]
    float m_SkippedRetrySeconds = 0.3f;

    [SerializeField]
    [Tooltip("Longest a fruit's landing is put off, in seconds, to give the player time to get there.")]
    float m_MaxDelaySeconds = 0.8f;

    [SerializeField]
    [Tooltip("The second fruit of a double drop is left out if it would take a turn this many degrees past a comfortable one.")]
    float m_MaxDoubleExcessTurn = 8f;

    [SerializeField]
    [Tooltip("Fruit to avoid keeps at least this far, in meters, from fruit to catch that lands at about the same time.")]
    float m_HazardClearDistance = 0.45f;

    [SerializeField]
    [Tooltip("How close in time, in seconds, two landings have to be for that distance to matter.")]
    float m_HazardClearSeconds = 0.6f;

    readonly List<Fruit> m_ActiveFruit = new List<Fruit>();
    readonly List<Fruit> m_SettlingFruit = new List<Fruit>();
    readonly Dictionary<FruitType, Stack<Fruit>> m_Pools = new Dictionary<FruitType, Stack<Fruit>>();
    readonly Queue<FruitType> m_ScriptedTypes = new Queue<FruitType>();
    Camera m_Camera;
    bool m_IsSpawning;
    bool m_IsPaused;
    bool m_IsRush;
    Vector3 m_LastLandingSpot;
    float m_LastLandingTime = float.NegativeInfinity;
    float m_RoundTime;
    float m_PlayTime;
    float m_TimeFactor = 1f;
    float m_TimeUntilSpawn;
    int m_CaughtCount;
    int m_MissedCount;

    /// <summary>
    /// Called when a fruit is caught (true) or reaches the floor (false).
    /// </summary>
    public event Action<Fruit, bool> fruitLanded;

    /// <summary>
    /// Called when a fruit appears on the rooftop and starts to fall.
    /// </summary>
    public event Action<Fruit> fruitSpawned;

    /// <summary>
    /// Called with true when a Fruit Rush starts and false when it ends.
    /// </summary>
    public event Action<bool> rushChanged;

    /// <summary>
    /// True during a Fruit Rush.
    /// </summary>
    public bool isRush => m_IsRush;

    /// <summary>
    /// Development switch: false leaves out the Fruit Rush, for scripted rounds whose score has to be known beforehand.
    /// </summary>
    public bool rushEnabled { get; set; } = true;

    /// <summary>
    /// The fruit in the air at the moment.
    /// </summary>
    public IReadOnlyList<Fruit> activeFruit => m_ActiveFruit;

    /// <summary>
    /// True between <see cref="StartSpawning"/> and <see cref="StopSpawning"/>.
    /// </summary>
    public bool isSpawning => m_IsSpawning;

    /// <summary>
    /// Fruit caught since the round started.
    /// </summary>
    public int caughtCount => m_CaughtCount;

    /// <summary>
    /// Fruit that reached the floor since the round started.
    /// </summary>
    public int missedCount => m_MissedCount;

    /// <summary>
    /// Seconds of play since the round started. The clock stops while the round is paused,
    /// so a pause never makes the round harder.
    /// </summary>
    public float roundTime => m_RoundTime;

    /// <summary>
    /// Seconds the round has been played, slow time counted in full. For showing; the difficulty goes by
    /// <see cref="roundTime"/>.
    /// </summary>
    public float playTime => m_PlayTime;

    /// <summary>
    /// How fast time passes in the round: 1 normally, less during slow time. It slows the falling fruit, the gap
    /// between drops and the clock the difficulty goes by, all together. Back to 1 with every new round.
    /// </summary>
    public float timeFactor
    {
        get => m_TimeFactor;
        set
        {
            m_TimeFactor = value;
            foreach (var fruit in m_ActiveFruit)
                fruit.timeFactor = value;
        }
    }

    /// <summary>
    /// The kinds of fruit that can drop, power-ups aside.
    /// </summary>
    public IReadOnlyList<FruitType> fruitTypes => m_FruitTypes;

    /// <summary>
    /// A power-up that takes the place of the next regular drop, so that it never adds to what there is to catch.
    /// Null once it has dropped.
    /// </summary>
    public FruitType nextPowerUp { get; set; }

    /// <summary>
    /// While true, no fruit is dropped and fruit already falling hangs in the air.
    /// </summary>
    public bool isPaused
    {
        get => m_IsPaused;
        set
        {
            m_IsPaused = value;
            foreach (var fruit in m_ActiveFruit)
                fruit.isPaused = value;
        }
    }

    void Awake()
    {
        if (m_Floor != null)
            m_Camera = m_Floor.GetComponent<XROrigin>().Camera;
    }

    /// <summary>
    /// Starts a round: counts reset and the first fruit drops shortly after.
    /// </summary>
    public void StartSpawning()
    {
        m_IsSpawning = true;
        m_CaughtCount = 0;
        m_MissedCount = 0;
        m_RoundTime = 0f;
        m_PlayTime = 0f;
        timeFactor = 1f;
        nextPowerUp = null;
        m_TimeUntilSpawn = m_FirstSpawnDelay;
        m_LastLandingTime = float.NegativeInfinity;
        isPaused = false;
    }

    /// <summary>
    /// Lines up fruit types to drop next, in this order, ahead of the random picks. For scripted rounds such as
    /// tests, where the outcome has to be known beforehand. Whatever is left is dropped when the round ends.
    /// </summary>
    public void QueueTypes(IEnumerable<FruitType> fruitTypes)
    {
        foreach (var fruitType in fruitTypes)
            m_ScriptedTypes.Enqueue(fruitType);
    }

    /// <summary>
    /// Ends a round and clears away any fruit still falling, without counting it as caught or missed.
    /// </summary>
    public void StopSpawning()
    {
        m_IsSpawning = false;
        SetRush(false);
        m_ScriptedTypes.Clear();

        // Withdrawing a fruit takes it off its list, so the lists are emptied from the end.
        for (int i = m_ActiveFruit.Count - 1; i >= 0; i--)
            m_ActiveFruit[i].Withdraw();

        for (int i = m_SettlingFruit.Count - 1; i >= 0; i--)
            m_SettlingFruit[i].Withdraw();
    }

    void Update()
    {
        if (!m_IsSpawning || m_IsPaused || m_FruitTypes == null || m_FruitTypes.Length == 0 || m_Camera == null)
            return;

        // Counting with deltaTime rather than comparing against Time.time means a pause also stops both clocks.
        m_PlayTime += Time.deltaTime;
        m_RoundTime += Time.deltaTime * m_TimeFactor;
        m_TimeUntilSpawn -= Time.deltaTime * m_TimeFactor;
        bool hasCurve = m_Difficulty != null;
        bool rush = hasCurve && rushEnabled && m_Difficulty.IsRush(m_RoundTime);
        if (rush != m_IsRush)
        {
            // A rush starts at once, and is followed by a moment to catch one's breath.
            m_TimeUntilSpawn = rush ? 0f : m_Difficulty.breatherSeconds;
            SetRush(rush);
        }

        if (m_TimeUntilSpawn > 0f)
            return;

        float halfAngle = !hasCurve ? m_LandingHalfAngle
            : rush ? StartHalfAngle() : m_Difficulty.LandingHalfAngle(m_RoundTime, HalfHorizontalFieldOfView());

        // A power-up lands where fruit lands at the start of a round, which is easy to get to.
        bool isPowerUp = nextPowerUp != null && !rush;
        if (isPowerUp)
            halfAngle = StartHalfAngle();

        float interval = !hasCurve ? m_SpawnInterval : rush ? m_Difficulty.rushInterval : m_Difficulty.SpawnInterval(m_RoundTime);
        if (!TryPickLandingSpot(halfAngle, out var spot))
        {
            // The player may be looking away from the floor for a moment only, so this is tried again soon
            // rather than leaving a hole of a whole interval.
            m_TimeUntilSpawn = Mathf.Min(m_SkippedRetrySeconds, interval);
            Debug.Log("[FruitSpawner] No reachable spot on the detected floor, skipping this drop");
            return;
        }

        m_TimeUntilSpawn += interval;
        var fruitType = isPowerUp ? nextPowerUp : NextType(rush);
        if (isPowerUp)
            nextPowerUp = null;

        if (fruitType == null)
            return;

        float speedFactor = hasCurve ? m_Difficulty.SpeedFactor(m_RoundTime) : 1f;
        float height = m_RooftopHeight;
        if (hasCurve)
            spot = MakeReachable(fruitType, spot, halfAngle, speedFactor, ref height);

        var first = Spawn(fruitType, spot, height, speedFactor, rush);
        if (hasCurve && !rush && !isPowerUp && m_ScriptedTypes.Count == 0 && UnityEngine.Random.value < m_Difficulty.DoubleDropChance(m_RoundTime))
            SpawnSecond(first, halfAngle, speedFactor);
    }

    void SetRush(bool rush)
    {
        if (rush == m_IsRush)
            return;

        m_IsRush = rush;
        Debug.Log($"[FruitSpawner] Fruit Rush {(rush ? "starts" : "over")} at {m_RoundTime:F1} s");
        rushChanged?.Invoke(rush);
    }

    // Looks for a spot the player can be at in time, given the fruit landing around the same moment. If chance
    // offers none, the best one found is used and the fruit starts a little higher, so that it lands later.
    Vector3 MakeReachable(FruitType fruitType, Vector3 spot, float halfAngle, float speedFactor, ref float height)
    {
        float seconds = (height - fruitType.radius) / (fruitType.fallSpeed * speedFactor);
        var best = spot;
        float bestExcess = ExcessTurn(fruitType, spot, seconds);
        for (int i = 0; i < m_LandingAttempts && bestExcess > 0f; i++)
        {
            if (!TryPickLandingSpot(halfAngle, out var candidate))
                break;

            float excess = ExcessTurn(fruitType, candidate, seconds);
            if (excess < bestExcess)
            {
                best = candidate;
                bestExcess = excess;
            }
        }

        if (bestExcess > 0f)
            height += Mathf.Min(m_MaxDelaySeconds, m_Difficulty.SecondsToTurn(bestExcess)) * fruitType.fallSpeed * speedFactor;

        return best;
    }

    // The hardest turn this landing would ask for, in degrees past a comfortable one: from the last fruit that
    // landed and to or from every fruit still in the air. Fruit to avoid needs no turn; it only must not land on
    // the same spot at the same moment as fruit to catch.
    float ExcessTurn(FruitType fruitType, Vector3 spot, float secondsToLand)
    {
        var eye = m_Camera.transform.position;
        float worst = 0f;
        if (!fruitType.isHazard && !float.IsNegativeInfinity(m_LastLandingTime))
            worst = m_Difficulty.ExcessTurn(eye, m_LastLandingSpot, spot, m_RoundTime + secondsToLand - m_LastLandingTime);

        foreach (var other in m_ActiveFruit)
        {
            float gap = secondsToLand - other.secondsToLand * m_TimeFactor;
            if (other.type.isHazard == fruitType.isHazard)
            {
                if (!fruitType.isHazard)
                    worst = Mathf.Max(worst, m_Difficulty.ExcessTurn(eye, other.landingSpot, spot, gap));
            }
            else if (Mathf.Abs(gap) < m_HazardClearSeconds)
            {
                float distance = Vector3.Distance(other.landingSpot, spot);
                if (distance < m_HazardClearDistance)
                    worst = Mathf.Max(worst, 45f * (1f - distance / m_HazardClearDistance));
            }
        }

        return worst;
    }

    // Half the angle the phone sees from side to side, in degrees. Read from the projection matrix, because
    // on a phone AR sets that matrix from the real camera and leaves Camera.fieldOfView as it was.
    float HalfHorizontalFieldOfView()
    {
        return Mathf.Atan(1f / m_Camera.projectionMatrix.m00) * Mathf.Rad2Deg;
    }

    // The second fruit of a double drop: on its own spot, well away from the first, and from high enough
    // that it reaches the floor a moment after the first, so the basket has time to get from one to the other.
    void SpawnSecond(Fruit first, float halfAngle, float speedFactor)
    {
        var fruitType = NextType(false);
        if (fruitType == null)
            return;

        float speed = fruitType.fallSpeed * speedFactor;
        float seconds = first.secondsToLand * m_TimeFactor + m_Difficulty.doubleDropLandingGap;
        float minSeparation = m_Difficulty.doubleDropMinSeparation;
        bool found = false;
        var best = Vector3.zero;
        float bestExcess = float.MaxValue;
        for (int i = 0; i < m_LandingAttempts && bestExcess > 0f; i++)
        {
            if (!TryPickLandingSpot(halfAngle, out var spot))
                return;

            if ((spot - first.landingSpot).sqrMagnitude < minSeparation * minSeparation)
                continue;

            float excess = ExcessTurn(fruitType, spot, seconds);
            if (excess < bestExcess)
            {
                found = true;
                best = spot;
                bestExcess = excess;
            }
        }

        // A double that would take a rushed turn is left out: the single drop is there already.
        if (!found || bestExcess > m_MaxDoubleExcessTurn)
            return;

        // A slower second fruit keeps the gap from the rooftop itself; no fruit starts below the rooftop.
        Spawn(fruitType, best, Mathf.Max(m_RooftopHeight, fruitType.radius + speed * seconds), speedFactor, false);
    }

    // A scripted type if any are lined up, otherwise a random pick with the share of fruit to avoid
    // that the difficulty curve gives for this moment of the round.
    FruitType NextType(bool rush)
    {
        if (m_ScriptedTypes.Count > 0)
            return m_ScriptedTypes.Dequeue();

        // Nothing to look out for in a rush.
        if (rush)
            return PickType(m_FruitTypes, 0f, UnityEngine.Random.value);

        float hazardShare = m_Difficulty != null ? m_Difficulty.HazardShare(m_RoundTime) : -1f;
        return PickType(m_FruitTypes, hazardShare, UnityEngine.Random.value);
    }

    /// <summary>
    /// Picks a fruit type by spawn weight. Fruit to avoid gets <paramref name="hazardShare"/> of the drops between
    /// its types, and the other types split the rest by weight; a negative share leaves it all to the weights.
    /// <paramref name="roll"/> is a random number from 0 to 1, passed in so that the pick can be tested.
    /// </summary>
    public static FruitType PickType(IReadOnlyList<FruitType> fruitTypes, float hazardShare, float roll)
    {
        float hazardWeight = 0f;
        float otherWeight = 0f;
        foreach (var fruitType in fruitTypes)
        {
            if (fruitType == null || fruitType.spawnWeight <= 0f)
                continue;

            if (fruitType.isHazard)
                hazardWeight += fruitType.spawnWeight;
            else
                otherWeight += fruitType.spawnWeight;
        }

        if (hazardWeight + otherWeight <= 0f)
            return null;

        // A share only means something when both groups are there to share the drops.
        if (hazardShare < 0f || hazardWeight <= 0f || otherWeight <= 0f)
            hazardShare = hazardWeight / (hazardWeight + otherWeight);

        hazardShare = Mathf.Clamp01(hazardShare);
        FruitType last = null;
        float cumulative = 0f;
        foreach (var fruitType in fruitTypes)
        {
            if (fruitType == null || fruitType.spawnWeight <= 0f)
                continue;

            cumulative += fruitType.isHazard
                ? hazardShare * fruitType.spawnWeight / hazardWeight
                : (1f - hazardShare) * fruitType.spawnWeight / otherWeight;
            last = fruitType;
            if (roll < cumulative)
                return fruitType;
        }

        // Only reached when rounding leaves the total a hair under a roll close to 1.
        return last;
    }

    /// <summary>
    /// True when enough floor has been detected ahead of the phone to drop fruit on it.
    /// Spots are random, so a single false can be bad luck on a small floor rather than no floor at all.
    /// </summary>
    public bool HasLandingSpot()
    {
        // Checked with the narrow angle a round starts with: that is the floor the first drops need.
        return m_Camera != null && m_Floor.hasPlaneFloor && TryPickLandingSpot(StartHalfAngle(), out _);
    }

    float StartHalfAngle()
    {
        return m_Difficulty != null ? m_Difficulty.LandingHalfAngle(0f, 0f) : m_LandingHalfAngle;
    }

    /// <summary>
    /// Picks a random spot on the detected floor ahead of the phone, within the landing distance band and
    /// <paramref name="halfAngle"/> degrees to either side of straight ahead.
    /// </summary>
    bool TryPickLandingSpot(float halfAngle, out Vector3 spot)
    {
        var cameraTransform = m_Camera.transform;
        var forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);

        // Looking straight down has no forward direction, so use the top of the phone, as the basket does.
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);

        forward.Normalize();
        for (int i = 0; i < m_LandingAttempts; i++)
        {
            var direction = Quaternion.AngleAxis(UnityEngine.Random.Range(-halfAngle, halfAngle), Vector3.up) * forward;
            spot = cameraTransform.position + direction * UnityEngine.Random.Range(m_MinLandingDistance, m_MaxLandingDistance);
            spot.y = m_Floor.floorHeight;
            if (m_Floor.IsOnDetectedFloor(spot))
                return true;
        }

        spot = default;
        return false;
    }

    Fruit Spawn(FruitType fruitType, Vector3 spot, float height, float speedFactor, bool isBonus)
    {
        var pool = GetPool(fruitType);
        var fruit = pool.Count > 0 ? pool.Pop() : Instantiate(fruitType.prefab, transform).GetComponent<Fruit>();
        m_ActiveFruit.Add(fruit);
        fruit.Launch(fruitType, spot + Vector3.up * height, speedFactor, m_Floor, OnFruitLanded, isBonus, OnFruitReleased);
        fruit.timeFactor = m_TimeFactor;
        fruitSpawned?.Invoke(fruit);
        return fruit;
    }

    void OnFruitLanded(Fruit fruit, bool caught)
    {
        m_ActiveFruit.Remove(fruit);
        if (!fruit.type.isHazard)
        {
            m_LastLandingSpot = fruit.landingSpot;
            m_LastLandingTime = m_RoundTime;
        }

        m_SettlingFruit.Add(fruit);
        if (fruit.type.isPowerUp)
        {
            Debug.Log($"[FruitSpawner] Power-up {fruit.type.displayName} {(caught ? "caught" : "let go")}");
            fruitLanded?.Invoke(fruit, caught);
            return;
        }

        if (caught)
            m_CaughtCount++;
        else
            m_MissedCount++;

        Debug.Log($"[FruitSpawner] {fruit.type.displayName} {(caught ? "caught" : "missed")} ({m_CaughtCount} caught, {m_MissedCount} missed)");
        fruitLanded?.Invoke(fruit, caught);
    }

    // Back to the pool only once the fruit is out of sight, so that it is never dropped again while it can be seen.
    void OnFruitReleased(Fruit fruit)
    {
        m_ActiveFruit.Remove(fruit);
        m_SettlingFruit.Remove(fruit);
        GetPool(fruit.type).Push(fruit);
    }

    Stack<Fruit> GetPool(FruitType fruitType)
    {
        if (!m_Pools.TryGetValue(fruitType, out var pool))
        {
            pool = new Stack<Fruit>();
            m_Pools.Add(fruitType, pool);
        }

        return pool;
    }
}
