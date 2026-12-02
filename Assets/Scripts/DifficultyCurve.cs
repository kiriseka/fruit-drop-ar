using UnityEngine;

/// <summary>
/// How a round gets harder the longer it lasts. Every value is a plain function of the round time in seconds,
/// so the curve can be checked without playing a round. The numbers come from the proposed difficulty table,
/// with the late part eased for V1.0 (shortest gap 0.85 s instead of 0.7 s, top speed ×1.45 instead of ×1.6)
/// after a modelled human player lasted a median 56 s on the original. V2.0 starts double drops and the wide
/// spread later, keeps landings within a comfortable turn of each other, and adds the Fruit Rush.
/// Meant to be tuned in playtests.
/// </summary>
[CreateAssetMenu(fileName = "DifficultyCurve", menuName = "Fruit Drop AR/Difficulty Curve")]
public class DifficultyCurve : ScriptableObject
{
    [Header("Pace")]
    [SerializeField]
    [Tooltip("Seconds between drops at the start of a round.")]
    float m_StartInterval = 2f;

    [SerializeField]
    [Tooltip("Seconds the gap between drops shrinks by for every second of the round.")]
    float m_IntervalDropPerSecond = 0.015f;

    [SerializeField]
    [Tooltip("Shortest gap between drops, in seconds.")]
    float m_MinInterval = 0.85f;

    [SerializeField]
    [Tooltip("How much the fall speed factor grows for every second of the round. The factor starts at 1.")]
    float m_SpeedGainPerSecond = 0.008f;

    [SerializeField]
    [Tooltip("Highest fall speed factor.")]
    float m_MaxSpeedFactor = 1.45f;

    [Header("Spread")]
    [SerializeField]
    [Tooltip("How far to either side of straight ahead, in degrees, fruit lands at the start of a round.")]
    float m_StartHalfAngle = 20f;

    [SerializeField]
    [Tooltip("Seconds into the round at which landing spots reach the edges of the phone's view.")]
    float m_HalfAngleRampSeconds = 90f;

    [Header("Double drops")]
    [SerializeField]
    [Tooltip("Seconds into the round from which a drop can be two fruits at once.")]
    float m_DoubleDropStartSeconds = 45f;

    [SerializeField]
    [Tooltip("Chance, from 0 to 1, that a drop is a double when doubles start.")]
    float m_StartDoubleDropChance = 0.10f;

    [SerializeField]
    [Tooltip("Chance, from 0 to 1, that a drop is a double once the ramp is over.")]
    float m_DoubleDropChance = 0.25f;

    [SerializeField]
    [Tooltip("Seconds from the first doubles until they are at their most frequent.")]
    float m_DoubleDropRampSeconds = 60f;

    [SerializeField]
    [Tooltip("Least distance, in meters, between the two landing spots of a double drop.")]
    float m_DoubleDropMinSeparation = 0.5f;

    [SerializeField]
    [Tooltip("Seconds between the two fruits of a double drop reaching the floor. " +
        "Two fruits half a meter apart that land together cannot both be caught, so the second starts higher.")]
    float m_DoubleDropLandingGap = 0.7f;

    [Header("Reach")]
    [SerializeField]
    [Tooltip("How fast, in degrees per second, a player turns the phone from one landing spot to the next without " +
        "rushing. Spots are picked so that no turn has to be faster.")]
    float m_ComfortableTurnSpeed = 90f;

    [SerializeField]
    [Tooltip("Seconds of each turn left for noticing the next fruit.")]
    float m_ReactionSeconds = 0.2f;

    [Header("Fruit Rush")]
    [SerializeField]
    [Tooltip("Seconds from one Fruit Rush to the next. The first comes this long into the round. 0 for none.")]
    float m_RushPeriod = 45f;

    [SerializeField]
    [Tooltip("Seconds a Fruit Rush lasts: good fruit only, and a miss costs nothing.")]
    float m_RushSeconds = 6f;

    [SerializeField]
    [Tooltip("Seconds between drops during a Fruit Rush.")]
    float m_RushInterval = 0.45f;

    [SerializeField]
    [Tooltip("Seconds without a drop after a Fruit Rush, to catch one's breath.")]
    float m_BreatherSeconds = 2.5f;

    [Header("Fruit to avoid")]
    [SerializeField]
    [Tooltip("Share of drops that are fruit to avoid at the start of a round, from 0 to 1.")]
    float m_StartHazardShare = 0.02f;

    [SerializeField]
    [Tooltip("Share of drops that are fruit to avoid once the ramp is over, from 0 to 1.")]
    float m_EndHazardShare = 0.10f;

    [SerializeField]
    [Tooltip("Seconds into the round at which the share of fruit to avoid stops rising.")]
    float m_HazardRampSeconds = 120f;

    /// <summary>
    /// Least distance, in meters, between the two landing spots of a double drop.
    /// </summary>
    public float doubleDropMinSeparation => m_DoubleDropMinSeparation;

    /// <summary>
    /// Seconds between the two fruits of a double drop reaching the floor.
    /// </summary>
    public float doubleDropLandingGap => m_DoubleDropLandingGap;

    /// <summary>
    /// Seconds from one drop to the next at <paramref name="roundTime"/> seconds into a round.
    /// </summary>
    public float SpawnInterval(float roundTime)
    {
        return Mathf.Max(m_MinInterval, m_StartInterval - m_IntervalDropPerSecond * Mathf.Max(0f, roundTime));
    }

    /// <summary>
    /// What every fruit's fall speed is multiplied by at <paramref name="roundTime"/> seconds into a round.
    /// </summary>
    public float SpeedFactor(float roundTime)
    {
        return Mathf.Min(m_MaxSpeedFactor, 1f + m_SpeedGainPerSecond * Mathf.Max(0f, roundTime));
    }

    /// <summary>
    /// How far to either side of straight ahead, in degrees, fruit can land at <paramref name="roundTime"/> seconds
    /// into a round. It widens to <paramref name="widestHalfAngle"/>, half the phone's horizontal field of view,
    /// and never narrows below the starting angle on a phone with a narrow view.
    /// </summary>
    public float LandingHalfAngle(float roundTime, float widestHalfAngle)
    {
        return Mathf.Lerp(m_StartHalfAngle, Mathf.Max(m_StartHalfAngle, widestHalfAngle), Ramp(roundTime, m_HalfAngleRampSeconds));
    }

    /// <summary>
    /// Chance, from 0 to 1, that a drop at <paramref name="roundTime"/> seconds into a round is two fruits.
    /// </summary>
    public float DoubleDropChance(float roundTime)
    {
        if (roundTime < m_DoubleDropStartSeconds)
            return 0f;

        return Mathf.Lerp(m_StartDoubleDropChance, m_DoubleDropChance, Ramp(roundTime - m_DoubleDropStartSeconds, m_DoubleDropRampSeconds));
    }

    /// <summary>
    /// Seconds between drops during a Fruit Rush.
    /// </summary>
    public float rushInterval => m_RushInterval;

    /// <summary>
    /// Seconds without a drop after a Fruit Rush.
    /// </summary>
    public float breatherSeconds => m_BreatherSeconds;

    /// <summary>
    /// Seconds a Fruit Rush lasts.
    /// </summary>
    public float rushSeconds => m_RushSeconds;

    /// <summary>
    /// True while a Fruit Rush is on, <paramref name="roundTime"/> seconds into a round.
    /// </summary>
    public bool IsRush(float roundTime)
    {
        return m_RushPeriod > 0f && roundTime >= m_RushPeriod && roundTime % m_RushPeriod < m_RushSeconds;
    }

    /// <summary>
    /// How many degrees more than is comfortable a player would have to turn to be at both of two landing spots in
    /// time, seen from <paramref name="eye"/> and landing <paramref name="seconds"/> apart. 0 when it is easy.
    /// </summary>
    public float ExcessTurn(Vector3 eye, Vector3 spotA, Vector3 spotB, float seconds)
    {
        // The basket catches a little before its centre is under the fruit, which shortens every turn.
        const float catchMargin = 0.1f;
        var toA = spotA - eye;
        var toB = spotB - eye;
        float angle = Vector3.Angle(toA, toB) - Mathf.Atan(catchMargin / Mathf.Max(0.1f, Mathf.Min(toA.magnitude, toB.magnitude))) * Mathf.Rad2Deg;
        return Mathf.Max(0f, angle - m_ComfortableTurnSpeed * Mathf.Max(0f, Mathf.Abs(seconds) - m_ReactionSeconds));
    }

    /// <summary>
    /// Seconds it takes to turn this many degrees at a comfortable speed.
    /// </summary>
    public float SecondsToTurn(float degrees)
    {
        return degrees / Mathf.Max(1f, m_ComfortableTurnSpeed);
    }

    /// <summary>
    /// Share of drops, from 0 to 1, that are fruit to avoid at <paramref name="roundTime"/> seconds into a round.
    /// </summary>
    public float HazardShare(float roundTime)
    {
        return Mathf.Lerp(m_StartHazardShare, m_EndHazardShare, Ramp(roundTime, m_HazardRampSeconds));
    }

    // 0 at the start of the round, 1 from rampSeconds on. A ramp of no length is over at once.
    static float Ramp(float roundTime, float rampSeconds)
    {
        return rampSeconds > 0f ? Mathf.Clamp01(roundTime / rampSeconds) : 1f;
    }
}
