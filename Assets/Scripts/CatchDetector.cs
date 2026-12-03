using UnityEngine;

/// <summary>
/// Decides whether falling fruit lands in the basket. A fruit counts as caught when its centre passes down
/// through the rim, close enough to the basket's centre. Testing the path a fruit took since the last frame,
/// rather than using trigger colliders, means a fast fruit or a slow frame can never skip past the rim.
/// </summary>
public class CatchDetector : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Height of the basket rim above the basket's pivot, in meters.")]
    float m_RimHeight = 0.07f;

    [SerializeField]
    [Tooltip("How far from the basket's centre, in meters, a fruit can pass the rim and still count. " +
        "A little wider than the opening keeps catching fair while the basket glides after the phone.")]
    float m_CatchRadius = 0.15f;

    [SerializeField]
    [Tooltip("A fruit that passes the rim this close to the basket's centre, in meters, is a perfect catch.")]
    float m_PerfectRadius = 0.05f;

    /// <summary>
    /// Largest distance from the basket's centre that still counts as a perfect catch.
    /// </summary>
    public float perfectRadius => m_PerfectRadius;

    /// <summary>
    /// Height of the rim above the basket's pivot.
    /// </summary>
    public float rimHeight => m_RimHeight;

    /// <summary>
    /// Largest distance from the basket's centre at which a fruit passing the rim counts as caught.
    /// </summary>
    public float catchRadius => m_CatchRadius;

    /// <summary>
    /// True when something moving from <paramref name="from"/> to <paramref name="to"/> passes down through the rim
    /// within the catch radius.
    /// </summary>
    public bool IsCatch(Vector3 from, Vector3 to)
    {
        return IsCatch(from, to, out _);
    }

    /// <summary>
    /// As <see cref="IsCatch(Vector3, Vector3)"/>, and gives how far from the basket's centre it passed the rim.
    /// </summary>
    public bool IsCatch(Vector3 from, Vector3 to, out float distance)
    {
        distance = float.MaxValue;
        float rimY = transform.position.y + m_RimHeight;
        if (from.y < rimY || to.y >= rimY)
            return false;

        var crossing = Vector3.Lerp(from, to, (from.y - rimY) / (from.y - to.y));
        var offset = crossing - transform.position;
        offset.y = 0f;
        distance = offset.magnitude;
        return distance <= m_CatchRadius;
    }
}
