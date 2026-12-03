using UnityEngine;

/// <summary>
/// The music: two layers of the same length that run together, so one can be faded in and out without losing the beat.
/// The calm layer plays on the home screen, the beat joins it for a round, and both step back for a pause and at
/// Game Over. Slow time slows the music a little too.
/// </summary>
public class GameMusic : MonoBehaviour
{
    [SerializeField]
    [Tooltip("The game flow. Found in the scene when left empty.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Tells about slow time. Found in the scene when left empty.")]
    PowerUpManager m_PowerUps;

    [SerializeField]
    [Tooltip("Soft chords, always there.")]
    AudioClip m_CalmClip;

    [SerializeField]
    [Tooltip("Bass, drums and tune, for a round. As long as the calm layer to the sample.")]
    AudioClip m_BeatClip;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Loudness of the calm layer. Well under the effects, which tell the player what happened.")]
    float m_CalmVolume = 0.4f;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Loudness of the beat during a round.")]
    float m_BeatVolume = 0.4f;

    [SerializeField]
    [Tooltip("Share of its loudness the calm layer keeps in a pause and at Game Over.")]
    float m_QuietShare = 0.4f;

    [SerializeField]
    [Tooltip("Speed of the music during slow time.")]
    float m_SlowPitch = 0.85f;

    [SerializeField]
    [Tooltip("Seconds from silence to full loudness.")]
    float m_FadeSeconds = 0.8f;

    AudioSource m_Calm;
    AudioSource m_Beat;

    /// <summary>
    /// Loudness of the two layers now.
    /// </summary>
    public float calmVolume => m_Calm.volume;
    public float beatVolume => m_Beat.volume;

    /// <summary>
    /// How many samples the two layers are apart; 0 while they run together.
    /// </summary>
    public int drift => Mathf.Abs(m_Calm.timeSamples - m_Beat.timeSamples);

    /// <summary>
    /// True while the music runs, heard or not.
    /// </summary>
    public bool isRunning => m_Calm.isPlaying && m_Beat.isPlaying;

    void Awake()
    {
        if (m_Game == null)
            m_Game = FindAnyObjectByType<GameStateManager>();

        if (m_PowerUps == null)
            m_PowerUps = FindAnyObjectByType<PowerUpManager>();

        m_Calm = NewLayer(m_CalmClip);
        m_Beat = NewLayer(m_BeatClip);
    }

    AudioSource NewLayer(AudioClip clip)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;

        // Never the sound that is dropped when many play at once.
        source.priority = 0;
        return source;
    }

    void Update()
    {
        bool on = GameSettings.musicOn && GameSettings.soundOn;
        if (on && !m_Calm.isPlaying)
        {
            // Both at one moment a little ahead, which is the only way to start two sources to the sample.
            double start = AudioSettings.dspTime + 0.1;
            m_Calm.timeSamples = 0;
            m_Beat.timeSamples = 0;
            m_Calm.PlayScheduled(start);
            m_Beat.PlayScheduled(start);
        }

        var state = m_Game.state;
        bool playing = state == GameStateManager.GameState.Playing || state == GameStateManager.GameState.Countdown || state == GameStateManager.GameState.Resuming;
        bool quiet = m_Game.isPaused || m_Game.isPausedByPlayer || state == GameStateManager.GameState.GameOver;
        Fade(m_Calm, !on ? 0f : quiet ? m_CalmVolume * m_QuietShare : m_CalmVolume, m_CalmVolume);
        Fade(m_Beat, on && playing && !quiet ? m_BeatVolume : 0f, m_BeatVolume);

        float pitch = !quiet && m_PowerUps.IsActive(PowerUpType.SlowTime) ? m_SlowPitch : 1f;
        m_Calm.pitch = Mathf.MoveTowards(m_Calm.pitch, pitch, Time.unscaledDeltaTime * 0.5f);
        m_Beat.pitch = m_Calm.pitch;

        // Switched off and faded out: stopped, so it costs nothing.
        if (!on && m_Calm.isPlaying && m_Calm.volume <= 0f && m_Beat.volume <= 0f)
        {
            m_Calm.Stop();
            m_Beat.Stop();
        }
    }

    void Fade(AudioSource source, float target, float full)
    {
        source.volume = Mathf.MoveTowards(source.volume, target, full * Time.unscaledDeltaTime / Mathf.Max(0.01f, m_FadeSeconds));
    }
}
