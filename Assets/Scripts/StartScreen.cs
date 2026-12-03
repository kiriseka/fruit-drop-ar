using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// The home screen, over the camera picture: the title with bobbing fruit, the best score, How to play and Settings,
/// and the Play button. Until there is enough floor, a guide stands in its place: a phone that shows how to move,
/// what to do, and how far along it is. Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class StartScreen : MonoBehaviour
{
    // Square meters of floor at which the guide's bar is nearly full. The rest comes with the Ready state.
    const float k_EnoughFloor = 2f;

    [SerializeField]
    [Tooltip("The game flow; the screen shows while scanning and when ready. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Gives the best score. Found in the scene when left empty.")]
    ScoreManager m_Score;

    [SerializeField]
    [Tooltip("The floor found so far. Found in the scene when left empty.")]
    FloorBasketFollower m_Floor;

    [SerializeField]
    [Tooltip("Gives the pictures of the fruit. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Seconds for one pulse of the Play button.")]
    float m_PulseSeconds = 1.2f;

    [SerializeField]
    [Tooltip("How much bigger the Play button gets at the top of a pulse, as a share of its size.")]
    float m_PulseAmount = 0.05f;

    ARStatusText m_Status;
    ARPlaneManager m_Planes;
    GameObject m_Home;
    RectTransform m_Play;
    GameObject m_Guide;
    RectTransform m_GuidePhone;
    RectTransform m_GuideFill;
    TMP_Text m_GuideText;
    GameObject m_Best;
    TMP_Text m_BestText;
    readonly RectTransform[] m_Fruit = new RectTransform[3];
    readonly Vector2[] m_FruitRest = new Vector2[3];
    float m_PulseAge;
    float m_Progress;

    /// <summary>
    /// True while the home screen is showing.
    /// </summary>
    public bool isShowing => m_Home != null && m_Home.activeSelf;

    /// <summary>
    /// How far the search for floor has got, from 0 to 1, as the guide shows it.
    /// </summary>
    public float scanProgress => m_Progress;

    void Awake()
    {
        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        if (m_Floor == null)
            m_Floor = FindAnyObjectByType<FloorBasketFollower>();

        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        m_Status = FindAnyObjectByType<ARStatusText>();
        m_Planes = FindAnyObjectByType<ARPlaneManager>();
        Build();
    }

    void Build()
    {
        m_Home = UiBuilder.NewRect("Home Screen", transform, Vector2.zero, Vector2.one);
        BuildTitle();

        // Above the bottom buttons: the guide, or the Play button once there is floor.
        var bottom = new Vector2(0.5f, 0f);
        var play = UiBuilder.NewButton("Start Button", m_Home.transform, bottom, bottom, "Play", UiBuilder.lemon, UiBuilder.forest, 104f, () => m_Game.StartRound(), "Play");
        m_Play = (RectTransform)play.Fix(bottom, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(620f, 190f)).transform;

        var guide = UiBuilder.NewPanel("Scan Guide", m_Home.transform, bottom, bottom, UiBuilder.cream, false, 1.2f).Fix(bottom, bottom, new Vector2(0f, 290f), new Vector2(880f, 270f));
        m_Guide = guide.gameObject;
        var phoneBox = UiBuilder.NewRect("Phone Box", guide.transform, new Vector2(0.02f, 0.12f), new Vector2(0.28f, 0.92f));
        UiBuilder.NewPill("Floor Line", phoneBox.transform, new Vector2(0.08f, 0f), new Vector2(0.92f, 0.07f), UiBuilder.sand);
        m_GuidePhone = UiBuilder.NewIcon("Phone", phoneBox.transform, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), "Phone", UiBuilder.leaf).rectTransform;
        m_GuidePhone.sizeDelta = Vector2.one * 130f;
        m_GuideText = UiBuilder.NewText("Guide Text", guide.transform, new Vector2(0.30f, 0.36f), new Vector2(0.95f, 0.92f), "", 50f, UiBuilder.forest, TextAlignmentOptions.Left);
        var track = UiBuilder.NewPill("Guide Track", guide.transform, new Vector2(0.30f, 0.16f), new Vector2(0.95f, 0.28f), UiBuilder.sand);
        m_GuideFill = UiBuilder.NewPill("Guide Fill", track.transform, Vector2.zero, Vector2.one, UiBuilder.leaf).rectTransform;

        var help = FindAnyObjectByType<HowToPlayPanel>();
        var settings = FindAnyObjectByType<SettingsPanel>();
        UiBuilder.NewButton("How To Button", m_Home.transform, bottom, bottom, "How to play", UiBuilder.cream, UiBuilder.forest, 48f, () => help.Open(), "Help")
            .Fix(bottom, new Vector2(1f, 0f), new Vector2(-12f, 130f), new Vector2(428f, 124f));
        UiBuilder.NewButton("Settings Button", m_Home.transform, bottom, bottom, "Settings", UiBuilder.cream, UiBuilder.forest, 48f, () => settings.Open(), "Gear")
            .Fix(bottom, new Vector2(0f, 0f), new Vector2(12f, 130f), new Vector2(428f, 124f));
        UiBuilder.NewText("Version Text", m_Home.transform, bottom, bottom, $"v{Application.version}", 34f, Color.white, TextAlignmentOptions.Center).Outlined()
            .Fix(bottom, bottom, new Vector2(0f, 44f), new Vector2(400f, 56f));
        m_Home.SetActive(false);
    }

    void BuildTitle()
    {
        var top = new Vector2(0.5f, 1f);
        var box = UiBuilder.NewRect("Game Title", m_Home.transform, top, top).transform.Fix(top, top, new Vector2(0f, -70f), new Vector2(900f, 560f));

        // Three fruit over the letters, the middle one higher.
        string[] names = { "GreenApple", "RedApple", "Orange" };
        for (int i = 0; i < m_Fruit.Length; i++)
        {
            var picture = UiBuilder.NewImage($"Fruit {i}", box, top, top, Color.white);
            picture.preserveAspect = true;
            foreach (var type in m_Spawner.fruitTypes)
            {
                if (type.name == names[i])
                    picture.sprite = type.picture;
            }

            m_FruitRest[i] = new Vector2((i - 1) * 210f, i == 1 ? -80f : -120f);
            m_Fruit[i] = picture.rectTransform;
            picture.Fix(top, Vector2.one * 0.5f, m_FruitRest[i], Vector2.one * (i == 1 ? 170f : 140f));
        }

        UiBuilder.NewText("Title Text", box, new Vector2(0f, 0.31f), new Vector2(1f, 0.68f), "Fruit Drop AR", 136f, UiBuilder.lemon, TextAlignmentOptions.Center).Outlined();

        // On a pill, because thin white letters are lost in front of a white wall, outlined or not.
        var tagline = UiBuilder.NewPill("Tagline Pill", box, new Vector2(0.02f, 0.18f), new Vector2(0.98f, 0.305f), UiBuilder.forest.WithAlpha(0.9f));
        UiBuilder.NewText("Tagline Text", tagline.transform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.92f), "Catch the fruit falling onto your floor", 46f, Color.white, TextAlignmentOptions.Center);
        var best = UiBuilder.NewPill("Best Pill", box, Vector2.zero, Vector2.zero, UiBuilder.forest.WithAlpha(0.9f)).Fix(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(380f, 88f));
        m_Best = best.gameObject;
        UiBuilder.NewIcon("Star", best.transform, new Vector2(0.06f, 0.16f), new Vector2(0.26f, 0.84f), "Star", UiBuilder.lemon);
        m_BestText = UiBuilder.NewText("Home Best Text", best.transform, new Vector2(0.27f, 0.12f), new Vector2(0.93f, 0.88f), "", 52f, Color.white, TextAlignmentOptions.Center);
    }

    void OnEnable()
    {
        m_Game.stateChanged += OnStateChanged;
        Refresh();
    }

    void OnDisable()
    {
        m_Game.stateChanged -= OnStateChanged;
    }

    void OnStateChanged(GameStateManager.GameState state)
    {
        Refresh();
    }

    void Refresh()
    {
        bool ready = m_Game.state == GameStateManager.GameState.Ready;
        m_Home.SetActive(ready || m_Game.state == GameStateManager.GameState.Scanning);
        m_Play.gameObject.SetActive(ready);
        m_Guide.SetActive(!ready);
        m_Play.localScale = Vector3.one;
        m_PulseAge = 0f;
        m_Best.SetActive(m_Score.highScore > 0);
        m_BestText.text = $"Best {m_Score.highScore}";
        if (ready)
            m_Progress = 1f;
    }

    void Update()
    {
        if (!m_Home.activeSelf)
            return;

        for (int i = 0; i < m_Fruit.Length; i++)
            m_Fruit[i].anchoredPosition = m_FruitRest[i] + Vector2.up * (14f * Mathf.Sin(Time.time * 2.2f + i * 1.3f));

        if (m_Guide.activeSelf)
        {
            UpdateGuide();
            return;
        }

        // A smooth swell and back, starting from the button's normal size.
        m_PulseAge += Time.deltaTime;
        float wave = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * m_PulseAge / Mathf.Max(0.1f, m_PulseSeconds));
        m_Play.localScale = Vector3.one * (1f + m_PulseAmount * wave);
    }

    void UpdateGuide()
    {
        // The phone sweeps over the floor as the player should, tipping a little into each turn.
        float sweep = Mathf.Sin(Time.time * 1.8f);
        m_GuidePhone.anchoredPosition = new Vector2(sweep * 52f, 0f);
        m_GuidePhone.localRotation = Quaternion.Euler(0f, 0f, -14f * sweep);
        m_GuideText.text = m_Status != null && m_Status.hint.Length > 0 ? m_Status.hint : "Point the phone at the floor and move it slowly";
        m_Progress = Mathf.MoveTowards(m_Progress, ScanTarget(), Time.deltaTime * 0.6f);
        m_GuideFill.anchorMax = new Vector2(Mathf.Lerp(0.06f, 1f, m_Progress), 1f);
    }

    // Each better source of the floor is a step, and from the first plane on it goes by how much floor there is.
    float ScanTarget()
    {
        switch (m_Floor.floorSource)
        {
            case FloorBasketFollower.FloorSource.None:
                return 0.05f;
            case FloorBasketFollower.FloorSource.Plane:
                break;
            default:
                return 0.3f;
        }

        float area = 0f;
        if (m_Planes != null)
        {
            foreach (var plane in m_Planes.trackables)
            {
                if (plane.alignment == PlaneAlignment.HorizontalUp && plane.subsumedBy == null)
                    area += plane.size.x * plane.size.y;
            }
        }

        return Mathf.Lerp(0.45f, 0.95f, area / k_EnoughFloor);
    }
}
