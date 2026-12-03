using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Covers the game while something outside it keeps it from working, says what that is, and offers the way out: the
/// camera is not allowed, Google Play Services for AR is missing, or the phone cannot do AR at all. It goes away by
/// itself once the problem is solved. Put this on the object with the safe area; it builds its parts there.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ProblemScreen : MonoBehaviour
{
    public enum Problem
    {
        None,
        CameraRefused,
        ArNotInstalled,
        ArNotSupported,
    }

    [SerializeField]
    [Tooltip("Seconds the camera has to be missing, with the game in front, before the screen shows. The phone's own " +
        "question comes first, and takes the focus while it is up.")]
    float m_CameraGraceSeconds = 2f;

    ARSession m_Session;
    ARCameraManager m_Camera;
    GameObject m_Panel;
    Image m_Icon;
    TMP_Text m_Title;
    TMP_Text m_Text;
    Button m_Button;
    TMP_Text m_ButtonLabel;
    float m_CameraMissingSeconds;
    bool m_HadNoCamera;
    bool m_IsInstalling;

    /// <summary>
    /// The problem on screen now.
    /// </summary>
    public Problem shown { get; private set; }

    /// <summary>
    /// Development switch: a problem to show as if the phone had it, because the simulation has none of them.
    /// </summary>
    public Problem simulated { get; set; }

    void Awake()
    {
        m_Session = FindAnyObjectByType<ARSession>();
        m_Camera = FindAnyObjectByType<ARCameraManager>();
        m_Panel = UiBuilder.NewScreen("Problem", transform, new Vector2(0.08f, 0.26f), new Vector2(0.92f, 0.74f), out var card);
        m_Icon = UiBuilder.NewIcon("Problem Icon", card, new Vector2(0.35f, 0.74f), new Vector2(0.65f, 0.95f), "Camera", UiBuilder.leaf);
        m_Title = UiBuilder.NewText("Problem Title", card, new Vector2(0.06f, 0.60f), new Vector2(0.94f, 0.73f), "", 72f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_Text = UiBuilder.NewText("Problem Text", card, new Vector2(0.07f, 0.27f), new Vector2(0.93f, 0.59f), "", 46f, UiBuilder.forest, TextAlignmentOptions.Center);
        m_Button = UiBuilder.NewButton("Problem Button", card, new Vector2(0.12f, 0.07f), new Vector2(0.88f, 0.23f), "", UiBuilder.lemon, UiBuilder.forest, 60f, OnButton);
        m_ButtonLabel = m_Button.GetComponentInChildren<TMP_Text>();
        m_Panel.SetActive(false);
    }

    void Update()
    {
        var problem = simulated != Problem.None ? simulated : Find();
        if (problem == shown)
            return;

        shown = problem;
        Show();
    }

    Problem Find()
    {
        switch (ARSession.state)
        {
            case ARSessionState.Unsupported:
                return Problem.ArNotSupported;
            case ARSessionState.NeedsInstall:
            case ARSessionState.Installing:
                return Problem.ArNotInstalled;
        }

        if (HasCamera())
        {
            // The AR session gave up on the camera when it was refused, so it is started again.
            if (m_HadNoCamera && m_Session != null)
            {
                Debug.Log("[ProblemScreen] The camera is allowed now, restarting the AR session");
                m_Session.enabled = false;
                m_Session.enabled = true;
            }

            m_HadNoCamera = false;
            m_CameraMissingSeconds = 0f;
            return Problem.None;
        }

        if (Application.isFocused)
            m_CameraMissingSeconds += Time.unscaledDeltaTime;

        if (m_CameraMissingSeconds < m_CameraGraceSeconds)
            return Problem.None;

        m_HadNoCamera = true;
        return Problem.CameraRefused;
    }

    // The simulation has no camera to ask for.
    bool HasCamera()
    {
        return Application.isEditor || m_Camera == null || m_Camera.permissionGranted;
    }

    void Show()
    {
        if (shown == Problem.None)
        {
            m_Panel.SetActive(false);
            return;
        }

        Debug.Log($"[ProblemScreen] {shown}");
        bool hasButton = true;
        switch (shown)
        {
            case Problem.CameraRefused:
                m_Title.text = "The camera is off";
                m_Text.text = "The fruit falls in your own room, so the game needs to see it. Allow the camera in the phone's settings. No pictures are saved or sent.";
                m_ButtonLabel.text = "Open settings";
                break;

            case Problem.ArNotInstalled:
                m_Title.text = "One thing is missing";
                m_Text.text = "The game needs Google Play Services for AR, a free part of Android that finds your floor.";
                m_ButtonLabel.text = "Install";
                break;

            case Problem.ArNotSupported:
                m_Title.text = "No AR on this phone";
                m_Text.text = "Fruit Drop AR needs a phone that supports augmented reality, and this one does not. Sorry!";
                hasButton = false;
                break;
        }

        m_Icon.sprite = UiTheme.current.Icon(shown == Problem.CameraRefused ? "Camera" : "Phone");
        m_Button.gameObject.SetActive(hasButton);
        m_Panel.transform.SetAsLastSibling();
        m_Panel.SetActive(true);
    }

    void OnButton()
    {
        if (shown == Problem.CameraRefused)
            OpenPhoneSettings();
        else if (shown == Problem.ArNotInstalled && !m_IsInstalling)
            StartCoroutine(Install());
    }

    System.Collections.IEnumerator Install()
    {
        // The phone's own installer takes over from here and comes back to the game when it is done.
        m_IsInstalling = true;
        yield return ARSession.Install();
        m_IsInstalling = false;
    }

    static void OpenPhoneSettings()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        using var uriClass = new AndroidJavaClass("android.net.Uri");
        using var uri = uriClass.CallStatic<AndroidJavaObject>("fromParts", "package", Application.identifier, null);
        using var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri);
        activity.Call("startActivity", intent);
#elif UNITY_IOS && !UNITY_EDITOR
        Application.OpenURL("app-settings:");
#else
        Debug.Log("[ProblemScreen] Would open the phone's settings for the game");
#endif
    }
}
