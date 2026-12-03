using UnityEngine;

/// <summary>
/// Ring on the floor under a falling fruit, so the player can see where it will land without looking up.
/// It is a child of the fruit and stays flat on the floor however high the fruit is.
/// The ring starts wide and closes in as the fruit comes down, so its size shows how long is left. When the
/// fruit arrives the ring matches the basket's catch radius: a basket whose centre is inside it catches the fruit.
/// Under fruit to avoid the ring is red and crossed out, so it does not take an eye for colour to tell.
/// Under a power-up it is blue.
/// </summary>
public class LandingMarker : MonoBehaviour
{
    // Just above the basket's shadow (2 mm) so the two never flicker against each other.
    const float k_HeightAboveFloor = 0.004f;

    static readonly int k_BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField]
    [Tooltip("Size of the ring when the fruit starts to fall, compared with its size when the fruit lands.")]
    float m_StartScale = 2f;

    [SerializeField]
    [Tooltip("Colour of the ring under fruit to avoid.")]
    Color m_HazardColor = new Color(0.90f, 0.22f, 0.21f, 1f);

    [SerializeField]
    [Tooltip("Colour of the ring under a power-up.")]
    Color m_PowerUpColor = new Color(0.247f, 0.757f, 0.878f, 1f);

    [SerializeField]
    [Tooltip("Ring with a cross, for fruit to avoid.")]
    Texture2D m_HazardTexture;

    Fruit m_Fruit;
    Renderer m_Renderer;
    MaterialPropertyBlock m_Block;
    Vector3 m_LandedScale;
    FruitType m_ShownType;

    void Awake()
    {
        m_Fruit = GetComponentInParent<Fruit>();
        m_Renderer = GetComponent<Renderer>();
        m_LandedScale = transform.localScale;
    }

    void LateUpdate()
    {
        if (m_Fruit == null || m_Fruit.floor == null)
            return;

        // Nothing is going to land any more once the fruit is in the basket.
        if (m_Renderer != null && m_Renderer.enabled != m_Fruit.isFalling)
            m_Renderer.enabled = m_Fruit.isFalling;

        var position = m_Fruit.transform.position;
        transform.SetPositionAndRotation(
            new Vector3(position.x, m_Fruit.floor.floorHeight + k_HeightAboveFloor, position.z),
            Quaternion.Euler(90f, 0f, 0f));
        transform.localScale = m_LandedScale * Mathf.Lerp(m_StartScale, 1f, m_Fruit.fallProgress);

        if (m_Fruit.type != m_ShownType)
            ShowType(m_Fruit.type);
    }

    // The colour goes through a property block, so every ring keeps sharing the one material.
    void ShowType(FruitType fruitType)
    {
        m_ShownType = fruitType;
        if (m_Renderer == null)
            return;

        if (fruitType != null && fruitType.isHazard)
        {
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor(k_BaseColor, m_HazardColor);
            if (m_HazardTexture != null)
                m_Block.SetTexture(k_BaseMap, m_HazardTexture);

            m_Renderer.SetPropertyBlock(m_Block);
        }
        else if (fruitType != null && fruitType.isPowerUp)
        {
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor(k_BaseColor, m_PowerUpColor);
            m_Renderer.SetPropertyBlock(m_Block);
        }
        else
        {
            m_Renderer.SetPropertyBlock(null);
        }
    }
}
