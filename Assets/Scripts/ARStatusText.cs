using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Tells the player what the phone needs, such as more light or a slower hand. During a round it is a toast at the
/// bottom of the screen that only shows while there is something to do; before a round the home screen shows
/// <see cref="hint"/> in its own place. Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ARStatusText : MonoBehaviour
{
    [SerializeField]
    [Tooltip("The floor and the basket. Found in the scene when left empty.")]
    FloorBasketFollower m_Basket;

    [SerializeField]
    [Tooltip("Where the game is in its flow. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Adds the round's catches and misses to the debug lines. Found in the scene when left empty.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Also show session state, feature point and plane counts, and the phone's height above the floor. Always on in the Editor.")]
    bool m_ShowDebug;

    [SerializeField]
    [Tooltip("Seconds between looks at what to say.")]
    float m_UpdateInterval = 0.25f;

    [SerializeField]
    [Tooltip("Seconds a hint has to hold before the toast shows it, so a moment's shake does not flash one up.")]
    float m_ToastDelay = 0.5f;

    ARPlaneManager m_PlaneManager;
    ARPointCloudManager m_PointCloudManager;
    GameObject m_Toast;
    TMP_Text m_Text;
    TMP_Text m_DebugText;
    float m_NextUpdateTime;
    float m_HintSince;

    /// <summary>
    /// Development switch: false hides the debug lines in the Editor too, so a capture shows what a phone shows.
    /// </summary>
    public static bool showDebugInEditor = true;

    /// <summary>
    /// What the player should do now, or an empty text when there is nothing.
    /// </summary>
    public string hint { get; private set; } = "";

    /// <summary>
    /// True while the toast is on screen.
    /// </summary>
    public bool isToastShown => m_Toast != null && m_Toast.activeSelf;

    void Awake()
    {
        if (m_Basket == null)
            m_Basket = FindAnyObjectByType<FloorBasketFollower>();

        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_Spawner == null)
            m_Spawner = FindAnyObjectByType<FruitSpawner>();

        m_PlaneManager = FindAnyObjectByType<ARPlaneManager>();
        m_PointCloudManager = FindAnyObjectByType<ARPointCloudManager>();

        var bottom = new Vector2(0.5f, 0f);
        var toast = UiBuilder.NewPill("Toast", transform, bottom, bottom, UiBuilder.cream).Fix(bottom, bottom, new Vector2(0f, 130f), new Vector2(880f, 116f));
        m_Toast = toast.gameObject;
        UiBuilder.NewIcon("Icon", toast.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), "Phone", UiBuilder.forest).Fix(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(72f, 72f));
        m_Text = UiBuilder.NewText("Toast Text", toast.transform, new Vector2(0.14f, 0.1f), new Vector2(0.95f, 0.9f), "", 44f, UiBuilder.forest, TextAlignmentOptions.Left);
        m_Toast.AddComponent<CanvasGroup>().blocksRaycasts = false;
        m_Toast.AddComponent<UiPanel>().SetCard(toast.rectTransform);
        m_Toast.SetActive(false);

        m_DebugText = UiBuilder.NewText("Debug Text", transform, Vector2.zero, new Vector2(1f, 0f), "", 26f, Color.white, TextAlignmentOptions.BottomLeft).Outlined();
        m_DebugText.rectTransform.pivot = Vector2.zero;
        m_DebugText.rectTransform.anchoredPosition = new Vector2(20f, 10f);
        m_DebugText.rectTransform.sizeDelta = new Vector2(-40f, 110f);
    }

    void Update()
    {
        if (Time.unscaledTime < m_NextUpdateTime)
            return;

        m_NextUpdateTime = Time.unscaledTime + m_UpdateInterval;
        string next = GetHint(m_Basket, m_Game);
        if (next != hint)
        {
            hint = next;
            m_HintSince = Time.unscaledTime;
        }

        // The pause menu says enough by itself, and the other screens have their own place for the hint.
        bool show = hint.Length > 0 && GameStateManager.IsInRound(m_Game.state) && !m_Game.isPausedByPlayer && Time.unscaledTime - m_HintSince >= m_ToastDelay;
        if (show)
            m_Text.text = hint;

        if (m_Toast.activeSelf != show)
            m_Toast.SetActive(show);

        bool debug = m_ShowDebug || (Application.isEditor && showDebugInEditor);
        m_DebugText.text = debug ? DebugLines() : "";
    }

    string DebugLines()
    {
        // Feature points are what ARCore builds planes from; zero means the camera sees nothing trackable.
        int pointCount = 0;
        if (m_PointCloudManager != null)
        {
            foreach (var cloud in m_PointCloudManager.trackables)
            {
                if (cloud.positions.HasValue)
                    pointCount += cloud.positions.Value.Length;
            }
        }

        // Compare this with a tape measure from the floor to the phone to check the floor estimate.
        string floorText = m_Basket.floorSource.ToString();
        var camera = Camera.main;
        if (m_Basket.floorSource != FloorBasketFollower.FloorSource.None && camera != null)
            floorText += $", phone {camera.transform.position.y - m_Basket.floorHeight:F2} m above it";

        var lines = new List<string>
        {
            $"Session: {ARSession.state} ({ARSession.notTrackingReason})   Points: {pointCount}   Planes: {(m_PlaneManager != null ? m_PlaneManager.trackables.count : 0)}",
            $"Floor: {floorText}",
            $"Game: {m_Game.state}{(m_Game.isPaused ? " (paused)" : "")}   Round: {m_Spawner.roundTime:F0} s   Caught: {m_Spawner.caughtCount}   Missed: {m_Spawner.missedCount}",
        };
        return string.Join("\n", lines);
    }

    static string GetHint(FloorBasketFollower basket, GameStateManager game)
    {
        switch (ARSession.notTrackingReason)
        {
            case NotTrackingReason.InsufficientFeatures:
                return "Point at a surface with more pattern or texture";
            case NotTrackingReason.ExcessiveMotion:
                return "Move the phone more slowly";
            case NotTrackingReason.InsufficientLight:
                return "Need more light";
        }

        switch (game.state)
        {
            case GameStateManager.GameState.Countdown when game.isPaused:
            case GameStateManager.GameState.Paused:
                return "Point the phone at the floor to carry on";

            case GameStateManager.GameState.Scanning:
                if (!basket.isBasketVisible)
                    return "Point the phone at the floor and move it slowly";

                // A plane floor but no Play yet means too little floor has been found ahead for fruit to land on.
                return basket.floorSource == FloorBasketFollower.FloorSource.Plane
                    ? "Scan more of the floor ahead of you"
                    : "Finding the floor... move the phone slowly";

            default:
                return "";
        }
    }
}
