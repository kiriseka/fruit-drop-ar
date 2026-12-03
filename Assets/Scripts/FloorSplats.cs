using UnityEngine;

/// <summary>
/// Leaves a splat in the fruit's colour on the floor where a fruit was missed, which fades after a moment.
/// The splats are a fixed set of flat squares that share one material and are used in turn.
/// </summary>
public class FloorSplats : MonoBehaviour
{
    // Between the basket's shadow (2 mm) and the landing rings (4 mm), so none of them flicker against each other.
    const float k_HeightAboveFloor = 0.003f;

    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField]
    [Tooltip("Reports each fruit that reaches the floor. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Unlit transparent material with the splat texture.")]
    Material m_Material;

    [SerializeField]
    [Tooltip("Size of a splat, in meters.")]
    float m_Size = 0.3f;

    [SerializeField]
    [Tooltip("Seconds a splat stays, the fade included.")]
    float m_Seconds = 2.2f;

    readonly Transform[] m_Splats = new Transform[6];
    readonly Renderer[] m_Renderers = new Renderer[6];
    readonly Color[] m_Colors = new Color[6];
    readonly float[] m_Ages = new float[6];
    MaterialPropertyBlock m_Block;
    int m_Next;

    /// <summary>
    /// Splats on the floor at the moment.
    /// </summary>
    public int visibleCount
    {
        get
        {
            int count = 0;
            foreach (var splat in m_Splats)
                count += splat != null && splat.gameObject.activeSelf ? 1 : 0;

            return count;
        }
    }

    void Awake()
    {
        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        m_Block = new MaterialPropertyBlock();
        for (int i = 0; i < m_Splats.Length; i++)
        {
            var splat = GameObject.CreatePrimitive(PrimitiveType.Quad);
            splat.name = $"Splat {i}";
            Destroy(splat.GetComponent<Collider>());
            splat.transform.SetParent(transform, false);
            m_Splats[i] = splat.transform;
            m_Renderers[i] = splat.GetComponent<Renderer>();
            m_Renderers[i].sharedMaterial = m_Material;
            m_Renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderers[i].receiveShadows = false;
            splat.SetActive(false);
        }
    }

    void OnEnable()
    {
        if (m_Spawner != null)
            m_Spawner.fruitLanded += OnFruitLanded;
    }

    void OnDisable()
    {
        if (m_Spawner != null)
            m_Spawner.fruitLanded -= OnFruitLanded;
    }

    void OnFruitLanded(Fruit fruit, bool caught)
    {
        if (caught || fruit.type.isPowerUp)
            return;

        int i = m_Next;
        m_Next = (m_Next + 1) % m_Splats.Length;
        m_Ages[i] = 0f;
        m_Colors[i] = fruit.type.color;
        m_Splats[i].SetPositionAndRotation(fruit.landingSpot + Vector3.up * k_HeightAboveFloor, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
        m_Splats[i].gameObject.SetActive(true);
        Apply(i);
    }

    void Update()
    {
        for (int i = 0; i < m_Splats.Length; i++)
        {
            if (!m_Splats[i].gameObject.activeSelf)
                continue;

            m_Ages[i] += Time.deltaTime;
            if (m_Ages[i] >= m_Seconds)
                m_Splats[i].gameObject.SetActive(false);
            else
                Apply(i);
        }
    }

    // Bursts out in a tenth of a second, then fades over the second half.
    void Apply(int i)
    {
        float t = m_Ages[i] / Mathf.Max(0.01f, m_Seconds);
        m_Splats[i].localScale = Vector3.one * (m_Size * Mathf.LerpUnclamped(0.5f, 1f, UiBuilder.Spring(m_Ages[i] / 0.12f)));
        m_Block.SetColor(k_BaseColor, m_Colors[i].WithAlpha(0.85f * Mathf.Clamp01((1f - t) * 2f)));
        m_Renderers[i].SetPropertyBlock(m_Block);
    }
}
