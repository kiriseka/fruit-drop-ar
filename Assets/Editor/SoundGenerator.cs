using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Makes the game's sound effects from formulas and writes them as WAV
/// files to Assets/Audio, so the project needs no recorded or downloaded sounds. Run it again after changing a
/// formula; the files keep their names, so nothing has to be wired again.
/// </summary>
public static class SoundGenerator
{
    const int k_SampleRate = 44100;
    public const string folder = "Assets/Audio";

    [MenuItem("Fruit Drop/Generate Sounds")]
    public static void Generate()
    {
        Directory.CreateDirectory(folder);
        Write("CatchPop", CatchPop());
        Write("MissThud", MissThud());
        Write("SpawnCue", SpawnCue());
        Write("RottenBuzz", RottenBuzz());
        Write("GameOver", GameOver());
        Write("GoldenChime", GoldenChime());
        Write("ButtonTap", ButtonTap());
        Write("CountBeep", Notes(0.16f, 0.5f, 0.05f, (0f, 659.3f)));
        Write("CountGo", Notes(0.45f, 0.6f, 0.14f, (0f, 1046.5f), (0f, 1318.5f)));
        Write("ComboUp", Notes(0.5f, 0.5f, 0.10f, (0f, 784f), (0.06f, 1046.5f), (0.12f, 1318.5f)));
        Write("Perfect", Notes(0.35f, 0.4f, 0.09f, (0f, 2093f), (0.05f, 3136f)));
        Write("PowerUp", Notes(0.7f, 0.6f, 0.13f, (0f, 523.3f), (0.07f, 659.3f), (0.14f, 784f), (0.21f, 1046.5f)));
        Write("PowerUpEnd", Notes(0.4f, 0.4f, 0.09f, (0f, 784f), (0.09f, 587.3f)));
        Write("ShieldBlock", ShieldBlock());
        Write("RushStart", RushStart());
        AssetDatabase.Refresh();
        Debug.Log($"[SoundGenerator] Wrote 15 sounds to {folder}");
    }

    // A short rising chirp: bright and quick, so many catches in a row stay pleasant.
    static float[] CatchPop()
    {
        return Tone(0.12f, t => Mathf.Lerp(500f, 950f, t / 0.12f), t => Attack(t, 0.004f) * Mathf.Exp(-t / 0.035f), Sine, 0.8f);
    }

    // Two bell-like notes going up (E6, then B6), for the rare golden apple: brighter and longer than the pop.
    static float[] GoldenChime()
    {
        float[] starts = { 0f, 0.09f };
        float[] frequencies = { 1318.5f, 1975.5f };
        var samples = new float[(int)(0.6f * k_SampleRate)];
        for (int note = 0; note < starts.Length; note++)
        {
            int first = (int)(starts[note] * k_SampleRate);
            for (int i = first; i < samples.Length; i++)
            {
                float t = (i - first) / (float)k_SampleRate;
                float x = 2f * Mathf.PI * frequencies[note] * t;

                // A bell's overtones sit above the note and die away faster than it.
                samples[i] += Attack(t, 0.003f) * (Mathf.Exp(-t / 0.22f) * Mathf.Sin(x) + 0.35f * Mathf.Exp(-t / 0.08f) * Mathf.Sin(2.76f * x));
            }
        }

        return Normalize(samples, 0.6f);
    }

    // A low falling note with a puff of muffled noise, like fruit hitting the floor.
    static float[] MissThud()
    {
        var samples = Tone(0.28f, t => Mathf.Lerp(120f, 50f, t / 0.28f), t => Mathf.Exp(-t / 0.07f), Sine, 1f);
        var random = new System.Random(7);
        float filtered = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)k_SampleRate;
            filtered += 0.1f * ((float)random.NextDouble() * 2f - 1f - filtered);
            samples[i] += 1.2f * filtered * Mathf.Exp(-t / 0.03f);
        }

        return Normalize(samples, 0.85f);
    }

    // A soft falling blip. It is the one sound placed in the room, so it is kept short and gentle.
    static float[] SpawnCue()
    {
        return Tone(0.16f, t => Mathf.Lerp(1400f, 1000f, t / 0.16f), t => Attack(t, 0.015f) * Mathf.Exp(-t / 0.05f),
            x => Mathf.Sin(x) + 0.2f * Mathf.Sin(2f * x), 0.5f);
    }

    // A rough, wobbling low tone: clearly a mistake, and nothing like the catch.
    static float[] RottenBuzz()
    {
        const float length = 0.32f;
        return Tone(length, t => Mathf.Lerp(150f, 110f, t / length),
            t => Attack(t, 0.005f) * Mathf.Clamp01((length - t) / 0.06f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 28f * t)),
            x => (float)Math.Tanh(4.0 * Math.Sin(x)), 0.5f);
    }

    // Three notes going down (G, E, C), the last one held.
    static float[] GameOver()
    {
        float[] starts = { 0f, 0.22f, 0.44f };
        float[] frequencies = { 392f, 329.63f, 261.63f };
        float[] decays = { 0.18f, 0.18f, 0.30f };
        var samples = new float[(int)(1.1f * k_SampleRate)];
        for (int note = 0; note < starts.Length; note++)
        {
            int first = (int)(starts[note] * k_SampleRate);
            for (int i = first; i < samples.Length; i++)
            {
                float t = (i - first) / (float)k_SampleRate;
                float x = 2f * Mathf.PI * frequencies[note] * t;
                samples[i] += Attack(t, 0.008f) * Mathf.Exp(-t / decays[note]) * (Mathf.Sin(x) + 0.3f * Mathf.Sin(3f * x) + 0.1f * Mathf.Sin(5f * x));
            }
        }

        return Normalize(samples, 0.6f);
    }

    // A soft wooden tick.
    static float[] ButtonTap()
    {
        return Tone(0.07f, t => Mathf.Lerp(900f, 600f, t / 0.07f), t => Attack(t, 0.002f) * Mathf.Exp(-t / 0.014f), Sine, 0.45f);
    }

    // Bell-like notes at their own moments, each ringing for about ringSeconds.
    static float[] Notes(float seconds, float peak, float ringSeconds, params (float start, float frequency)[] notes)
    {
        var samples = new float[(int)(seconds * k_SampleRate)];
        foreach (var (start, frequency) in notes)
        {
            int first = (int)(start * k_SampleRate);
            for (int i = first; i < samples.Length; i++)
            {
                float t = (i - first) / (float)k_SampleRate;
                float x = 2f * Mathf.PI * frequency * t;
                float fadeOut = Mathf.Clamp01((samples.Length - i) / (0.02f * k_SampleRate));
                samples[i] += fadeOut * Attack(t, 0.003f) * (Mathf.Exp(-t / ringSeconds) * Mathf.Sin(x) + 0.25f * Mathf.Exp(-t / (ringSeconds * 0.4f)) * Mathf.Sin(2f * x));
            }
        }

        return Normalize(samples, peak);
    }

    // A metal clang that dies quickly: partials that are not multiples of each other.
    static float[] ShieldBlock()
    {
        float[] partials = { 523f, 1187f, 1741f, 2663f };
        var samples = new float[(int)(0.45f * k_SampleRate)];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)k_SampleRate;
            for (int p = 0; p < partials.Length; p++)
                samples[i] += Attack(t, 0.002f) * Mathf.Exp(-t / (0.14f / (p + 1))) * Mathf.Sin(2f * Mathf.PI * partials[p] * t) / (p + 1);
        }

        return Normalize(samples, 0.6f);
    }

    // A rising sweep into a bright chord.
    static float[] RushStart()
    {
        var samples = Notes(0.9f, 1f, 0.2f, (0.32f, 784f), (0.32f, 1046.5f), (0.32f, 1318.5f), (0.44f, 1568f));
        float phase = 0f;
        for (int i = 0; i < 0.34f * k_SampleRate; i++)
        {
            float t = i / (float)k_SampleRate;
            phase += 2f * Mathf.PI * Mathf.Lerp(260f, 1046f, t / 0.34f) / k_SampleRate;
            samples[i] += 0.5f * Attack(t, 0.05f) * Mathf.Clamp01((0.34f - t) / 0.03f) * (Mathf.Sin(phase) + 0.3f * Mathf.Sin(2f * phase));
        }

        return Normalize(samples, 0.6f);
    }

    static float Sine(float x) => Mathf.Sin(x);

    static float Attack(float t, float seconds) => Mathf.Clamp01(t / seconds);

    // The phase is added up sample by sample, so a changing frequency glides instead of clicking.
    static float[] Tone(float seconds, Func<float, float> frequency, Func<float, float> envelope, Func<float, float> wave, float peak)
    {
        var samples = new float[(int)(seconds * k_SampleRate)];
        float phase = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)k_SampleRate;
            phase += 2f * Mathf.PI * frequency(t) / k_SampleRate;
            samples[i] = envelope(t) * wave(phase);
        }

        return Normalize(samples, peak);
    }

    public static float[] Normalize(float[] samples, float peak, bool fadeEnd = true)
    {
        float max = 0.0001f;
        foreach (float sample in samples)
            max = Mathf.Max(max, Mathf.Abs(sample));

        // Fade the last 5 ms to zero so the end never clicks. A loop goes on at its start instead.
        int fade = fadeEnd ? (int)(0.005f * k_SampleRate) : 0;
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] *= peak / max;
            if (i >= samples.Length - fade)
                samples[i] *= (samples.Length - 1 - i) / (float)fade;
        }

        return samples;
    }

    // 16-bit mono PCM.
    public static void Write(string name, float[] samples)
    {
        using var writer = new BinaryWriter(File.Create($"{folder}/{name}.wav"));
        int dataBytes = samples.Length * 2;
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataBytes);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(k_SampleRate);
        writer.Write(k_SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(dataBytes);
        foreach (float sample in samples)
            writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
    }
}
