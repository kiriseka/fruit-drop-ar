using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Makes the music from formulas, like <see cref="SoundGenerator"/> does the
/// sounds: 16 bars in C major, in two layers of the same length that are played together. "MusicCalm" is soft chords
/// and a plucked figure; "MusicBeat" adds bass, drums and a tune for a round. Notes that ring past the end go on at the
/// start, so the loop has no seam.
/// </summary>
public static class MusicGenerator
{
    const int k_SampleRate = 44100;
    const float k_BeatsPerMinute = 112f;
    const int k_Bars = 16;
    const int k_StepsPerBar = 8;

    static readonly float s_StepSeconds = 60f / k_BeatsPerMinute / 2f;

    // MIDI notes of the chord of each bar: C, Am, F, G, twice, then C, Em, F, G and F, G, C, G back to the start.
    static readonly int[][] s_Chords =
    {
        C, Am, F, G, C, Am, F, G, C, Em, F, G, F, G, C, G,
    };

    static int[] C => new[] { 60, 64, 67 };
    static int[] Em => new[] { 59, 64, 67 };
    static int[] F => new[] { 60, 65, 69 };
    static int[] G => new[] { 59, 62, 67 };
    static int[] Am => new[] { 60, 64, 69 };

    static readonly int[] s_Roots = { 36, 33, 29, 31, 36, 33, 29, 31, 36, 40, 29, 31, 29, 31, 36, 31 };

    // The tune in eighth notes, 0 for a rest. It leaves room in the second half of most bars for the catch sounds.
    static readonly int[] s_Tune =
    {
        76, 0, 79, 76, 0, 0, 74, 0,   72, 0, 76, 72, 0, 0, 0, 0,
        72, 0, 77, 76, 0, 0, 74, 0,   74, 0, 79, 0, 0, 0, 0, 0,
        76, 0, 79, 76, 0, 0, 84, 0,   81, 0, 79, 76, 0, 0, 0, 0,
        77, 0, 76, 74, 0, 0, 72, 0,   74, 0, 71, 0, 67, 0, 0, 0,
        79, 0, 0, 76, 0, 79, 0, 0,    79, 0, 0, 76, 0, 71, 0, 0,
        77, 0, 0, 81, 0, 77, 0, 0,    79, 0, 74, 0, 0, 0, 0, 0,
        77, 0, 81, 77, 0, 0, 84, 0,   79, 0, 83, 79, 0, 0, 86, 0,
        84, 0, 79, 76, 72, 0, 0, 0,   0, 0, 67, 0, 71, 0, 74, 0,
    };

    [MenuItem("Fruit Drop/Generate Music")]
    public static void Generate()
    {
        Save("MusicCalm", Calm(), 0.55f);
        Save("MusicBeat", Beat(), 0.75f);
        Debug.Log($"[MusicGenerator] Wrote 2 layers of {Length / (float)k_SampleRate:F2} s");
    }

    static int Length => Mathf.RoundToInt(k_Bars * k_StepsPerBar * s_StepSeconds * k_SampleRate);

    static float[] Calm()
    {
        var samples = new float[Length];
        for (int bar = 0; bar < k_Bars; bar++)
        {
            float barStart = bar * k_StepsPerBar * s_StepSeconds;
            float barSeconds = k_StepsPerBar * s_StepSeconds;
            foreach (int note in s_Chords[bar])
            {
                // A chord that swells and fades under the next one. Two slightly different pitches make it warm.
                Add(samples, barStart, barSeconds * 1.25f, note, 0.16f, (t, x) =>
                {
                    float envelope = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((barSeconds * 1.25f - t) / 0.5f);
                    return envelope * (Mathf.Sin(x) + Mathf.Sin(x * 1.004f) + 0.25f * Mathf.Sin(2f * x));
                });
            }

            // The plucked figure runs up and down the chord an octave higher.
            int[] order = { 0, 1, 2, 1, 2, 0, 2, 1 };
            for (int step = 0; step < k_StepsPerBar; step++)
            {
                int note = s_Chords[bar][order[step]] + 12;
                float level = step % 4 == 0 ? 0.30f : 0.20f;
                Add(samples, barStart + step * s_StepSeconds, 0.9f, note, level, Pluck);
            }
        }

        return samples;
    }

    static float[] Beat()
    {
        var samples = new float[Length];
        var random = new System.Random(112);
        for (int bar = 0; bar < k_Bars; bar++)
        {
            float barStart = bar * k_StepsPerBar * s_StepSeconds;
            for (int step = 0; step < k_StepsPerBar; step++)
            {
                float at = barStart + step * s_StepSeconds;

                // Bass: the root on the beat, the octave between.
                if (step != 3 && step != 7)
                    Add(samples, at, s_StepSeconds * 0.95f, s_Roots[bar] + (step % 2 == 1 ? 12 : 0), step % 2 == 1 ? 0.22f : 0.42f, Bass);

                if (step % 4 == 0)
                    Kick(samples, at, 0.75f);

                if (step % 4 == 2)
                    Clap(samples, at, 0.26f, random);

                Shaker(samples, at, step % 2 == 1 ? 0.10f : 0.05f, random);

                int note = s_Tune[bar * k_StepsPerBar + step];
                if (note > 0)
                    Add(samples, at, 0.8f, note, 0.24f, Marimba);
            }

            // A small fill leads into every fourth bar.
            if (bar % 4 == 3)
            {
                Clap(samples, barStart + 7f * s_StepSeconds, 0.2f, random);
                Clap(samples, barStart + 7.5f * s_StepSeconds, 0.24f, random);
            }
        }

        return samples;
    }

    static float Pluck(float t, float x)
    {
        return Mathf.Clamp01(t / 0.004f) * (Mathf.Exp(-t / 0.22f) * Mathf.Sin(x) + 0.3f * Mathf.Exp(-t / 0.09f) * Mathf.Sin(2f * x) + 0.12f * Mathf.Exp(-t / 0.05f) * Mathf.Sin(3f * x));
    }

    static float Marimba(float t, float x)
    {
        return Mathf.Clamp01(t / 0.003f) * (Mathf.Exp(-t / 0.20f) * Mathf.Sin(x) + 0.35f * Mathf.Exp(-t / 0.04f) * Mathf.Sin(4f * x));
    }

    static float Bass(float t, float x)
    {
        // A little of the overtones, so that it can be heard on a phone's small speaker.
        float envelope = Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t / 0.28f) * Mathf.Clamp01((s_StepSeconds * 0.95f - t) / 0.02f);
        return envelope * (Mathf.Sin(x) + 0.5f * Mathf.Sin(2f * x) + 0.25f * Mathf.Sin(3f * x));
    }

    static void Add(float[] samples, float start, float seconds, int midiNote, float level, Func<float, float, float> voice)
    {
        float radians = 2f * Mathf.PI * 440f * Mathf.Pow(2f, (midiNote - 69) / 12f);
        Add(samples, start, seconds, t => level * voice(t, radians * t));
    }

    static void Add(float[] samples, float start, float seconds, Func<float, float> voice)
    {
        int first = Mathf.RoundToInt(start * k_SampleRate);
        int count = Mathf.RoundToInt(seconds * k_SampleRate);
        for (int i = 0; i < count; i++)
            samples[(first + i) % samples.Length] += voice(i / (float)k_SampleRate);
    }

    static void Kick(float[] samples, float start, float level)
    {
        // The pitch falls from 150 to 48 Hz; the phase is the integral of that.
        Add(samples, start, 0.25f, t => level * Mathf.Exp(-t / 0.08f) * Mathf.Sin(2f * Mathf.PI * (48f * t + 102f * 0.03f * (1f - Mathf.Exp(-t / 0.03f)))));
    }

    static void Clap(float[] samples, float start, float level, System.Random random)
    {
        float low = 0f;
        Add(samples, start, 0.16f, t =>
        {
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += 0.25f * (noise - low);
            return level * Mathf.Exp(-t / 0.045f) * (noise - low);
        });
    }

    static void Shaker(float[] samples, float start, float level, System.Random random)
    {
        float low = 0f;
        Add(samples, start, 0.07f, t =>
        {
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += 0.5f * (noise - low);
            return level * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t / 0.02f) * (noise - low);
        });
    }

    static void Save(string name, float[] samples, float peak)
    {
        SoundGenerator.Write(name, SoundGenerator.Normalize(samples, peak, false));
        string path = $"{SoundGenerator.folder}/{name}.wav";
        AssetDatabase.ImportAsset(path);

        // Kept compressed in memory: half a minute of plain samples would take 3 MB a layer.
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.6f;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }
}
