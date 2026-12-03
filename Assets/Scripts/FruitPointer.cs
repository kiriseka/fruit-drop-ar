using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// An arrow at the edge of the screen that points to the next fruit to catch when it will land out of view.
/// A phone held upright sees only a narrow slice of the floor, so without it a fruit can land unseen.
/// The arrow has the fruit's colour and grows as the landing comes closer. Put this on the object that holds the
/// rest of the HUD; it builds its arrow there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class FruitPointer : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Gives the fruit in the air. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("How far from the edge of the screen a landing spot has to be to count as in view, as a share of the screen.")]
    float m_ViewMargin = 0.04f;

    [SerializeField]
    [Tooltip("Size of the arrow, in canvas units, when the landing is close.")]
    float m_Size = 150f;

    [SerializeField]
    [Tooltip("Room kept between the arrow and the sides of the screen, in canvas units.")]
    float m_SideInset = 100f;

    [SerializeField]
    [Tooltip("Room kept free at the top for the score, and at the bottom, in canvas units.")]
    Vector2 m_TopAndBottomInset = new Vector2(380f, 300f);

    RectTransform m_Rect;
    RectTransform m_Arrow;
    RectTransform m_Head;
    Image m_HeadImage;
    Camera m_Camera;

    /// <summary>
    /// The fruit the arrow points to, or null while it is hidden.
    /// </summary>
    public Fruit target { get; private set; }

    /// <summary>
    /// Direction the arrow points in on the screen, in degrees counter-clockwise from straight up.
    /// </summary>
    public float angle => m_Head.localEulerAngles.z;

    void Awake()
    {
        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        m_Rect = GetComponent<RectTransform>();
        var back = UiBuilder.NewImage("Fruit Pointer", transform, Vector2.one * 0.5f, Vector2.one * 0.5f, UiBuilder.forest.WithAlpha(0.85f));
        back.sprite = UiTheme.current.circle;
        m_Arrow = back.rectTransform;
        m_Arrow.sizeDelta = Vector2.one * m_Size;
        m_HeadImage = UiBuilder.NewIcon("Head", back.transform, Vector2.one * 0.16f, Vector2.one * 0.84f, "Arrow", Color.white);
        m_Head = m_HeadImage.rectTransform;
        back.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (m_Camera == null)
            m_Camera = Camera.main;

        target = m_Camera != null && m_Spawner != null && m_Spawner.isSpawning ? FindTarget() : null;
        if (m_Arrow.gameObject.activeSelf != (target != null))
            m_Arrow.gameObject.SetActive(target != null);

        if (target != null)
            Place();
    }

    // The first good fruit to land out of view, unless one in view lands well before it.
    Fruit FindTarget()
    {
        Fruit next = null;
        float nextSeconds = float.MaxValue;
        foreach (var fruit in m_Spawner.activeFruit)
        {
            if (fruit.type.isHazard || IsInView(fruit.landingSpot))
                continue;

            float seconds = fruit.secondsToLand;
            if (seconds < nextSeconds)
            {
                next = fruit;
                nextSeconds = seconds;
            }
        }

        return next;
    }

    bool IsInView(Vector3 point)
    {
        var view = m_Camera.WorldToViewportPoint(point);
        return view.z > 0f && view.x > m_ViewMargin && view.x < 1f - m_ViewMargin && view.y > m_ViewMargin && view.y < 1f - m_ViewMargin;
    }

    void Place()
    {
        // How far to turn and how far to tilt, rather than a point on the screen: for a fruit behind the player the
        // straight way on the screen leads down past their feet, when what they should do is turn round.
        var toSpot = target.landingSpot - m_Camera.transform.position;
        var forward = m_Camera.transform.forward;
        float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(forward, Vector3.up), Vector3.ProjectOnPlane(toSpot, Vector3.up), Vector3.up);
        float tilt = Vector3.Angle(forward, Vector3.up) - Vector3.Angle(toSpot, Vector3.up);
        var direction = new Vector2(turn, tilt);
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.down;

        direction.Normalize();
        m_Head.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, direction));

        // Out along that direction until it meets the inset frame.
        var half = m_Rect.rect.size * 0.5f;
        float right = half.x - m_SideInset;
        float up = half.y - (direction.y > 0f ? m_TopAndBottomInset.x : m_TopAndBottomInset.y);
        float reach = Mathf.Min(
            Mathf.Abs(direction.x) > 0.001f ? right / Mathf.Abs(direction.x) : float.MaxValue,
            Mathf.Abs(direction.y) > 0.001f ? up / Mathf.Abs(direction.y) : float.MaxValue);
        m_Arrow.anchoredPosition = direction * reach;

        // Larger and beating as the landing comes closer.
        float urgency = 1f - Mathf.Clamp01(target.secondsToLand / 2f);
        float beat = 1f + 0.08f * urgency * Mathf.Sin(Time.time * 14f);
        m_Arrow.localScale = Vector3.one * (Mathf.Lerp(0.7f, 1f, urgency) * beat);
        m_HeadImage.color = target.type.isPowerUp ? UiBuilder.sky : Color.Lerp(target.type.color, Color.white, 0.15f).WithAlpha(1f);
    }
}
