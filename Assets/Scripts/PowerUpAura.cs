using UnityEngine;

/// <summary>
/// Rings on the floor around the basket that show what is protecting or helping it: a steady ring for the shield, and
/// rings closing in from the magnet's reach while it pulls.
/// </summary>
public class PowerUpAura : MonoBehaviour
{
    // Above the landing rings (4 mm).
    const float k_HeightAboveFloor = 0.006f;

    [SerializeField]
    [Tooltip("Tells which power-ups are working. Found in the scene when left empty.")]
    PowerUpManager m_PowerUps;

    [SerializeField]
    [Tooltip("Gives the basket the rings lie around. Found in the scene when left empty.")]
    FloorBasketFollower m_Floor;

    [SerializeField]
    [Tooltip("Size of the shield's ring across, in meters. The basket is 0.26 m wide.")]
    float m_ShieldSize = 0.42f;

    SpriteRenderer m_Shield;
    readonly SpriteRenderer[] m_Magnet = new SpriteRenderer[2];

    void Awake()
    {
        if (m_PowerUps == null)
            m_PowerUps = FindAnyObjectByType<PowerUpManager>();

        if (m_Floor == null)
            m_Floor = FindAnyObjectByType<FloorBasketFollower>();

        m_Shield = NewRing("Shield Ring", PowerUpType.Shield);
        for (int i = 0; i < m_Magnet.Length; i++)
            m_Magnet[i] = NewRing($"Magnet Ring {i}", PowerUpType.Magnet);
    }

    SpriteRenderer NewRing(string name, PowerUpType powerUp)
    {
        var ring = new GameObject(name).AddComponent<SpriteRenderer>();
        ring.transform.SetParent(transform, false);
        ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        ring.sprite = UiTheme.current.ring;
        foreach (var type in m_PowerUps.types)
        {
            if (type.powerUp == powerUp)
                ring.color = type.color;
        }

        ring.enabled = false;
        return ring;
    }

    void LateUpdate()
    {
        bool hasBasket = m_Floor.basket != null && m_Floor.isBasketVisible;
        bool shield = hasBasket && m_PowerUps.IsActive(PowerUpType.Shield);
        bool magnet = hasBasket && m_PowerUps.IsActive(PowerUpType.Magnet);
        m_Shield.enabled = shield;
        if (shield)
            Place(m_Shield, m_ShieldSize * (1f + 0.03f * Mathf.Sin(Time.time * 5f)), 0.9f);

        for (int i = 0; i < m_Magnet.Length; i++)
        {
            m_Magnet[i].enabled = magnet;
            if (!magnet)
                continue;

            // From the edge of its reach to the basket, faint at both ends.
            float t = Mathf.Repeat(Time.time * 1.1f + i / (float)m_Magnet.Length, 1f);
            Place(m_Magnet[i], Mathf.Lerp(m_PowerUps.magnetRadius * 2f, 0.28f, t), 0.8f * Mathf.Sin(t * Mathf.PI));
        }
    }

    void Place(SpriteRenderer ring, float size, float alpha)
    {
        var basket = m_Floor.basket.transform.position;
        ring.transform.position = new Vector3(basket.x, m_Floor.floorHeight + k_HeightAboveFloor, basket.z);
        ring.transform.localScale = Vector3.one * (size / ring.sprite.bounds.size.x);
        ring.color = ring.color.WithAlpha(alpha);
    }
}
