using System;
using UnityEngine;

/// <summary>
/// Plays the game's sounds: a cue where each fruit appears, a pop for a catch, a thud for a miss, a buzz for
/// catching fruit to avoid, a jingle at Game Over, and short sounds for buttons, the countdown, combos, power-ups and a
/// Fruit Rush. It only listens to the rest of the game. The music is in <see cref="GameMusic"/>.
/// The cue for a new fruit is placed in the room where the fruit appears, so with headphones the player can hear
/// which side it is on before seeing it. The other sounds are about the round, not a place, and are not placed.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Reports each fruit that appears, is caught or reaches the floor.")]
    FruitSpawner m_Spawner;

    [SerializeField]
    [Tooltip("Reports Game Over.")]
    GameStateManager m_Game;

    [SerializeField]
    [Tooltip("Played where a fruit appears on the rooftop.")]
    AudioClip m_SpawnClip;

    [SerializeField]
    [Tooltip("Played when fruit is caught.")]
    AudioClip m_CatchClip;

    [SerializeField]
    [Tooltip("Optional. Played instead of the catch sound for fruit that adds to the streak, the golden apple.")]
    AudioClip m_GoldenClip;

    [SerializeField]
    [Tooltip("Played when fruit reaches the floor. Not played for fruit to avoid, which is meant to fall.")]
    AudioClip m_MissClip;

    [SerializeField]
    [Tooltip("Played when fruit to avoid is caught.")]
    AudioClip m_HazardClip;

    [SerializeField]
    [Tooltip("Played when the round ends.")]
    AudioClip m_GameOverClip;

    [SerializeField]
    [Tooltip("Played for every button.")]
    AudioClip m_TapClip;

    [SerializeField]
    [Tooltip("Played for each number of the countdown.")]
    AudioClip m_CountBeepClip;

    [SerializeField]
    [Tooltip("Played when the countdown is over.")]
    AudioClip m_CountGoClip;

    [SerializeField]
    [Tooltip("Played when the multiplier goes up.")]
    AudioClip m_ComboUpClip;

    [SerializeField]
    [Tooltip("Played over the catch sound for a perfect catch.")]
    AudioClip m_PerfectClip;

    [SerializeField]
    [Tooltip("Played when a power-up is caught.")]
    AudioClip m_PowerUpClip;

    [SerializeField]
    [Tooltip("Played when a power-up has run out.")]
    AudioClip m_PowerUpEndClip;

    [SerializeField]
    [Tooltip("Played when the shield blocks a mistake.")]
    AudioClip m_ShieldClip;

    [SerializeField]
    [Tooltip("Played when a Fruit Rush starts.")]
    AudioClip m_RushClip;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Loudness of the catch, miss, buzz and Game Over sounds.")]
    float m_Volume = 1f;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Loudness of the cue for a new fruit. Lower than the rest, because late in a round it plays often.")]
    float m_CueVolume = 0.5f;

    [SerializeField]
    [Tooltip("How many cues can sound at once. Late in a round fruit appears faster than one cue ends.")]
    int m_CueVoices = 4;

    [SerializeField]
    [Tooltip("Seconds between the last miss and the Game Over jingle, so the jingle does not cover the thud.")]
    float m_GameOverDelay = 0.4f;

    [SerializeField]
    [Tooltip("Gives the streak, which the catch sound rises with. Found in the scene when left empty.")]
    ScoreManager m_Score;

    [SerializeField]
    [Tooltip("Reports power-ups. Found in the scene when left empty.")]
    PowerUpManager m_PowerUps;

    // Semitones above the plain catch sound for each catch on the way to the next multiplier: a pentatonic scale,
    // which sounds right with any note before it.
    static readonly int[] s_CatchNotes = { 0, 2, 4, 7, 9 };

    AudioSource m_Source;
    AudioSource[] m_CueSources;
    AudioSource[] m_CatchSources;
    int m_NextCatch;
    int m_StreakBeforeCatch;
    int m_NextCue;
    int m_LastMultiplier = 1;
    int m_LastCount;

    /// <summary>
    /// Called with the clip each time a sound starts.
    /// </summary>
    public event Action<AudioClip> played;

    void Awake()
    {
        // The player's sound setting from the last session.
        GameSettings.ApplySound();

        m_Source = gameObject.AddComponent<AudioSource>();
        m_Source.playOnAwake = false;
        m_Source.spatialBlend = 0f;

        if (m_Score == null)
            m_Score = FindAnyObjectByType<ScoreManager>();

        if (m_PowerUps == null)
            m_PowerUps = FindAnyObjectByType<PowerUpManager>();

        // Their own sources, because the pitch belongs to the source and quick catches overlap.
        m_CatchSources = new AudioSource[3];
        for (int i = 0; i < m_CatchSources.Length; i++)
        {
            m_CatchSources[i] = gameObject.AddComponent<AudioSource>();
            m_CatchSources[i].playOnAwake = false;
            m_CatchSources[i].spatialBlend = 0f;
        }

        m_CueSources = new AudioSource[Mathf.Max(1, m_CueVoices)];
        for (int i = 0; i < m_CueSources.Length; i++)
        {
            var cue = new GameObject($"Spawn Cue {i}");
            cue.transform.SetParent(transform, false);
            var source = cue.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;

            // Fruit appears 2 to 4 m from the phone, so the cue stays clearly audible over that range.
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 10f;
            m_CueSources[i] = source;
        }
    }

    void OnEnable()
    {
        if (m_Spawner != null)
        {
            m_Spawner.fruitSpawned += OnFruitSpawned;
            m_Spawner.fruitLanded += OnFruitLanded;
            m_Spawner.rushChanged += OnRushChanged;
        }

        if (m_Game != null)
            m_Game.stateChanged += OnStateChanged;

        if (m_Score != null)
        {
            m_Score.changed += OnScoreChanged;
            m_Score.fruitScored += OnFruitScored;
            m_Score.shieldUsed += OnShieldUsed;
        }

        if (m_PowerUps != null)
        {
            m_PowerUps.activated += OnPowerUp;
            m_PowerUps.ended += OnPowerUpEnded;
        }

        UiButton.tapped += OnTapped;
    }

    void OnDisable()
    {
        if (m_Spawner != null)
        {
            m_Spawner.fruitSpawned -= OnFruitSpawned;
            m_Spawner.fruitLanded -= OnFruitLanded;
            m_Spawner.rushChanged -= OnRushChanged;
        }

        if (m_Game != null)
            m_Game.stateChanged -= OnStateChanged;

        if (m_Score != null)
        {
            m_Score.changed -= OnScoreChanged;
            m_Score.fruitScored -= OnFruitScored;
            m_Score.shieldUsed -= OnShieldUsed;
        }

        if (m_PowerUps != null)
        {
            m_PowerUps.activated -= OnPowerUp;
            m_PowerUps.ended -= OnPowerUpEnded;
        }

        UiButton.tapped -= OnTapped;

        CancelInvoke();
    }

    void OnFruitSpawned(Fruit fruit)
    {
        if (m_SpawnClip == null)
            return;

        var source = m_CueSources[m_NextCue];
        m_NextCue = (m_NextCue + 1) % m_CueSources.Length;
        source.transform.position = fruit.transform.position;
        source.clip = m_SpawnClip;
        source.volume = m_CueVolume;
        source.Play();
        played?.Invoke(m_SpawnClip);
    }

    void OnFruitLanded(Fruit fruit, bool caught)
    {
        // A power-up has its own sound when it starts to work.
        if (fruit.type.isPowerUp)
            return;

        bool isHazard = fruit.type.isHazard;
        bool isSpecial = fruit.type.streakBonus > 0 && m_GoldenClip != null;
        if (caught && !isHazard && !isSpecial)
            PlayCatch();
        else if (caught)
            Play(isHazard ? m_HazardClip : m_GoldenClip);
        else if (!isHazard && !fruit.isBonus)
            Play(m_MissClip);
    }

    /// <summary>
    /// Pitch of the last catch sound: 1 for the first catch of a streak, higher as the streak grows.
    /// </summary>
    public float lastCatchPitch { get; private set; } = 1f;

    /// <summary>
    /// Pitch of the catch sound after <paramref name="streak"/> catches in a row: up a scale on the way to the next
    /// multiplier, and each multiplier starts the scale a semitone higher.
    /// </summary>
    public static float CatchPitch(int streak)
    {
        streak = Mathf.Clamp(streak, 0, 24);
        int semitones = s_CatchNotes[streak % s_CatchNotes.Length] + streak / s_CatchNotes.Length;
        return Mathf.Pow(2f, semitones / 12f);
    }

    // The streak may already include this catch, depending on which listener hears of it first, so the sound goes by
    // the one counted at the last change of the score.
    void PlayCatch()
    {
        if (m_CatchClip == null)
            return;

        var source = m_CatchSources[m_NextCatch];
        m_NextCatch = (m_NextCatch + 1) % m_CatchSources.Length;
        lastCatchPitch = CatchPitch(m_StreakBeforeCatch);
        source.pitch = lastCatchPitch;
        source.PlayOneShot(m_CatchClip, m_Volume);
        played?.Invoke(m_CatchClip);
    }

    void OnTapped() => Play(m_TapClip);

    void OnShieldUsed() => Play(m_ShieldClip);

    void OnPowerUp(FruitType type) => Play(m_PowerUpClip);

    void OnRushChanged(bool on)
    {
        if (on)
            Play(m_RushClip);
    }

    void OnPowerUpEnded(PowerUpType powerUp)
    {
        // Not for those that the end of the round cut off.
        if (m_Game.state == GameStateManager.GameState.Playing)
            Play(m_PowerUpEndClip);
    }

    void OnFruitScored(FruitType type, int points)
    {
        if (m_Score.isPerfectCatch)
            Play(m_PerfectClip);
    }

    void OnScoreChanged()
    {
        if (m_Score.multiplier > m_LastMultiplier)
            Play(m_ComboUpClip);

        m_LastMultiplier = m_Score.multiplier;
    }

    void Update()
    {
        // The countdown has no event for each number. It also stands still at times, which makes no sound.
        int count = m_Game != null ? Mathf.CeilToInt(m_Game.countdownRemaining) : 0;
        if (count != m_LastCount && count > 0)
            Play(m_CountBeepClip);

        m_LastCount = count;
    }

    void LateUpdate()
    {
        m_StreakBeforeCatch = m_Score != null ? m_Score.streak : 0;
    }

    void OnStateChanged(GameStateManager.GameState state)
    {
        if (state == GameStateManager.GameState.GameOver)
            Invoke(nameof(PlayGameOver), m_GameOverDelay);
        else if (state == GameStateManager.GameState.Playing)
            Play(m_CountGoClip);
    }

    void PlayGameOver()
    {
        Play(m_GameOverClip);
    }

    void Play(AudioClip clip)
    {
        if (clip == null)
            return;

        m_Source.PlayOneShot(clip, m_Volume);
        played?.Invoke(clip);
    }
}
