using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Draws the interface's shapes and icons from formulas and writes them as
/// white PNG sprites to Assets/Textures/UI, so each one takes its colour from the image that shows it and the
/// project needs no downloaded artwork. Run it again after changing a shape; the files keep their names.
/// Every shape is a signed distance: negative inside, positive outside, in a square from -1 to 1 with y up.
/// </summary>
public static class UiSpriteGenerator
{
    public const string folder = "Assets/Textures/UI";
    const int k_IconSize = 128;

    [MenuItem("Fruit Drop/Generate UI Sprites")]
    public static void Generate()
    {
        Directory.CreateDirectory(folder);

        // Frames that stretch: their corners keep their shape and only the middle grows.
        Write("Panel", 128, p => RoundBox(p, Vector2.zero, Vector2.one * 0.98f, 0.62f), 44);
        Write("Pill", 128, p => Circle(p, Vector2.zero, 0.98f), 62);
        Write("Circle", 128, p => Circle(p, Vector2.zero, 0.98f), 0);
        Write("Ring", 128, p => Mathf.Abs(p.magnitude - 0.86f) - 0.12f, 0);
        WriteSoft("Shadow", 128, p => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, RoundBox(p, Vector2.zero, Vector2.one * 0.45f, 0.45f) / 0.55f + 0.15f)), 60);
        WriteSoft("EdgeGlow", 256, p =>
        {
            // Clear in the middle, solid at the edge: for a colour that closes in from the sides of the screen.
            float edge = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float corner = p.magnitude / 1.42f;
            return Mathf.Pow(Mathf.Clamp01(Mathf.Max(Mathf.InverseLerp(0.55f, 1f, edge), Mathf.InverseLerp(0.6f, 1f, corner))), 2f);
        }, 100);

        foreach (var icon in Icons())
            Write(icon.Key, k_IconSize, icon.Value, 0);

        AssetDatabase.Refresh();
        Debug.Log($"[UiSpriteGenerator] Wrote the interface sprites to {folder}");
    }

    static Dictionary<string, Func<Vector2, float>> Icons()
    {
        return new Dictionary<string, Func<Vector2, float>>
        {
            ["IconPlay"] = p => Polygon(p, V(-0.45f, 0.62f), V(0.68f, 0f), V(-0.45f, -0.62f)) - 0.12f,
            ["IconPause"] = p => Mathf.Min(RoundBox(p, V(-0.32f, 0f), V(0.17f, 0.65f), 0.1f), RoundBox(p, V(0.32f, 0f), V(0.17f, 0.65f), 0.1f)),
            ["IconHome"] = p => Mathf.Max(
                Mathf.Min(Polygon(p, V(0f, 0.72f), V(0.78f, 0.05f), V(-0.78f, 0.05f)) - 0.08f, RoundBox(p, V(0f, -0.32f), V(0.55f, 0.45f), 0.1f)),
                -RoundBox(p, V(0f, -0.5f), V(0.16f, 0.3f), 0.06f)),
            ["IconGear"] = Gear,
            ["IconHelp"] = p => Mathf.Min(
                Mathf.Min(Arc(p, V(0f, 0.32f), 0.36f, 0.13f, -60f, 185f), Segment(p, V(0.17f, 0f), V(0f, -0.2f), 0.13f)),
                Mathf.Min(Segment(p, V(0f, -0.2f), V(0f, -0.28f), 0.13f), Circle(p, V(0f, -0.68f), 0.16f))),
            ["IconSound"] = p => Mathf.Min(
                Polygon(p, V(-0.75f, 0.22f), V(-0.45f, 0.22f), V(-0.05f, 0.58f), V(-0.05f, -0.58f), V(-0.45f, -0.22f), V(-0.75f, -0.22f)) - 0.07f,
                Mathf.Min(Arc(p, V(-0.05f, 0f), 0.4f, 0.08f, -45f, 45f), Arc(p, V(-0.05f, 0f), 0.75f, 0.08f, -45f, 45f))),
            ["IconMusic"] = p => Mathf.Min(
                Mathf.Min(Circle(Squash(p, V(-0.42f, -0.55f), 0.78f), Vector2.zero, 0.26f), Circle(Squash(p, V(0.45f, -0.4f), 0.78f), Vector2.zero, 0.26f)),
                Mathf.Min(Mathf.Min(Segment(p, V(-0.22f, -0.5f), V(-0.22f, 0.5f), 0.07f), Segment(p, V(0.65f, -0.35f), V(0.65f, 0.66f), 0.07f)),
                    Polygon(p, V(-0.22f, 0.55f), V(0.65f, 0.72f), V(0.65f, 0.48f), V(-0.22f, 0.31f)) - 0.06f)),
            ["IconVibration"] = p => Mathf.Min(
                Outline(RoundBox(p, Vector2.zero, V(0.32f, 0.62f), 0.12f), 0.07f),
                Mathf.Min(Mathf.Min(Segment(p, V(-0.6f, 0.3f), V(-0.6f, -0.3f), 0.07f), Segment(p, V(0.6f, 0.3f), V(0.6f, -0.3f), 0.07f)),
                    Mathf.Min(Segment(p, V(-0.84f, 0.15f), V(-0.84f, -0.15f), 0.07f), Segment(p, V(0.84f, 0.15f), V(0.84f, -0.15f), 0.07f)))),
            ["IconArrow"] = p => Polygon(p, V(0f, 0.72f), V(0.6f, -0.6f), V(0f, -0.28f), V(-0.6f, -0.6f)) - 0.09f,
            ["IconNext"] = p => Mathf.Min(Segment(p, V(-0.22f, 0.5f), V(0.28f, 0f), 0.14f), Segment(p, V(0.28f, 0f), V(-0.22f, -0.5f), 0.14f)),
            ["IconRestart"] = p => Mathf.Min(Arc(p, V(0f, -0.03f), 0.58f, 0.11f, 110f, 385f), Polygon(p, V(0.22f, 0.64f), V(-0.31f, 0.84f), V(-0.1f, 0.2f)) - 0.05f),
            ["IconClose"] = p => Mathf.Min(Segment(p, V(-0.45f, -0.45f), V(0.45f, 0.45f), 0.14f), Segment(p, V(-0.45f, 0.45f), V(0.45f, -0.45f), 0.14f)),
            ["IconCheck"] = p => Mathf.Min(Segment(p, V(-0.55f, 0f), V(-0.15f, -0.42f), 0.14f), Segment(p, V(-0.15f, -0.42f), V(0.6f, 0.42f), 0.14f)),
            ["IconPhone"] = p => Mathf.Min(Outline(RoundBox(p, Vector2.zero, V(0.46f, 0.84f), 0.14f), 0.07f), Segment(p, V(-0.1f, -0.64f), V(0.1f, -0.64f), 0.045f)),
            ["IconCamera"] = p => Mathf.Min(
                Mathf.Max(Mathf.Min(RoundBox(p, V(0f, -0.08f), V(0.78f, 0.5f), 0.14f), RoundBox(p, V(0f, 0.42f), V(0.3f, 0.2f), 0.08f)), -Circle(p, V(0f, -0.08f), 0.36f)),
                Circle(p, V(0f, -0.08f), 0.22f)),
            ["IconStar"] = p => Star(p, 0.8f, 0.4f) - 0.07f,
            ["IconFlame"] = p => Mathf.Max(
                Polygon(p, V(0.05f, 0.85f), V(0.3f, 0.45f), V(0.42f, 0.5f), V(0.58f, 0.05f), V(0.52f, -0.4f), V(0.25f, -0.7f), V(-0.25f, -0.7f), V(-0.52f, -0.4f), V(-0.55f, 0f), V(-0.35f, 0.3f), V(-0.25f, 0.15f), V(-0.1f, 0.45f)) - 0.06f,
                -(Polygon(p, V(0.03f, 0.05f), V(0.22f, -0.35f), V(0.1f, -0.6f), V(-0.12f, -0.6f), V(-0.22f, -0.35f)) - 0.05f)),
            ["IconMagnet"] = p => Mathf.Max(
                Mathf.Min(Arc(p, V(0f, -0.12f), 0.48f, 0.2f, 180f, 360f, false),
                    Mathf.Min(RoundBox(p, V(-0.48f, 0.3f), V(0.2f, 0.44f), 0.03f), RoundBox(p, V(0.48f, 0.3f), V(0.2f, 0.44f), 0.03f))),
                -RoundBox(p, V(0f, 0.36f), V(1f, 0.055f), 0f)),
            ["IconSlow"] = p => Mathf.Min(Mathf.Abs(p.magnitude - 0.68f) - 0.11f,
                Mathf.Min(Segment(p, Vector2.zero, V(0f, 0.42f), 0.09f), Segment(p, Vector2.zero, V(0.28f, -0.14f), 0.09f))),
            ["IconDouble"] = p => Mathf.Min(
                Mathf.Min(Segment(p, V(-0.78f, 0.16f), V(-0.3f, -0.36f), 0.1f), Segment(p, V(-0.78f, -0.36f), V(-0.3f, 0.16f), 0.1f)),
                Mathf.Min(Arc(p, V(0.38f, 0.26f), 0.34f, 0.12f, -35f, 170f),
                    Mathf.Min(Segment(p, V(0.66f, 0.07f), V(0.04f, -0.58f), 0.12f), Segment(p, V(0.04f, -0.58f), V(0.74f, -0.58f), 0.12f)))),
            ["IconShield"] = p => Polygon(p, V(0f, 0.76f), V(0.6f, 0.52f), V(0.6f, 0.05f), V(0.46f, -0.32f), V(0.24f, -0.58f), V(0f, -0.74f), V(-0.24f, -0.58f), V(-0.46f, -0.32f), V(-0.6f, 0.05f), V(-0.6f, 0.52f)) - 0.1f,
            ["IconHeart"] = Heart,
            ["IconHeartPlus"] = p => Mathf.Max(Heart(p), -Mathf.Min(RoundBox(p, V(0f, 0.06f), V(0.32f, 0.09f), 0.05f), RoundBox(p, V(0f, 0.06f), V(0.09f, 0.32f), 0.05f))),
        };
    }

    static Vector2 V(float x, float y) => new Vector2(x, y);

    static float Circle(Vector2 p, Vector2 center, float radius) => (p - center).magnitude - radius;

    static float Outline(float distance, float halfWidth) => Mathf.Abs(distance) - halfWidth;

    // Makes a circle drawn afterwards a little flatter than it is wide, as the head of a note is.
    static Vector2 Squash(Vector2 p, Vector2 center, float amount) => new Vector2(p.x - center.x, (p.y - center.y) / amount);

    static float RoundBox(Vector2 p, Vector2 center, Vector2 halfSize, float radius)
    {
        var q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - halfSize + Vector2.one * radius;
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }

    static float Segment(Vector2 p, Vector2 a, Vector2 b, float halfWidth)
    {
        var edge = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, edge) / Mathf.Max(edge.sqrMagnitude, 0.0001f));
        return (p - a - edge * t).magnitude - halfWidth;
    }

    // Part of a ring from one angle to another, in degrees counter-clockwise from the right.
    static float Arc(Vector2 p, Vector2 center, float radius, float halfWidth, float from, float to, bool roundEnds = true)
    {
        var offset = p - center;
        float angle = Mathf.Repeat(Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg - from, 360f);
        if (angle <= to - from)
            return Mathf.Abs(offset.magnitude - radius) - halfWidth;

        if (!roundEnds)
            return 1f;

        Vector2 End(float degrees) => center + new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * radius;
        return Mathf.Min((p - End(from)).magnitude, (p - End(to)).magnitude) - halfWidth;
    }

    static float Polygon(Vector2 p, params Vector2[] points)
    {
        float distance = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            distance = Mathf.Min(distance, Segment(p, points[j], points[i], 0f));
            if ((points[i].y > p.y) != (points[j].y > p.y) &&
                p.x < (points[j].x - points[i].x) * (p.y - points[i].y) / (points[j].y - points[i].y) + points[i].x)
                inside = !inside;
        }

        return inside ? -distance : distance;
    }

    static float Star(Vector2 p, float outer, float inner)
    {
        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? outer : inner);
        }

        return Polygon(p, points);
    }

    static float Gear(Vector2 p)
    {
        float distance = Circle(p, Vector2.zero, 0.56f);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * 45f * Mathf.Deg2Rad;
            var turned = new Vector2(p.x * Mathf.Cos(angle) + p.y * Mathf.Sin(angle), -p.x * Mathf.Sin(angle) + p.y * Mathf.Cos(angle));
            distance = Mathf.Min(distance, RoundBox(turned, Vector2.zero, new Vector2(0.15f, 0.8f), 0.07f));
        }

        return Mathf.Max(distance, -Circle(p, Vector2.zero, 0.25f));
    }

    // Two round lobes over a point whose sides touch them without a corner.
    static float Heart(Vector2 p)
    {
        float lobes = Mathf.Min(Circle(p, V(-0.36f, 0.26f), 0.42f), Circle(p, V(0.36f, 0.26f), 0.42f));
        return Mathf.Min(lobes, Polygon(p, V(0f, 0.45f), V(0.675f, -0.018f), V(0f, -0.78f), V(-0.675f, -0.018f)));
    }

    // One pixel of soft edge on either side of the outline.
    static void Write(string name, int size, Func<Vector2, float> distance, int border)
    {
        WriteSoft(name, size, p => Mathf.Clamp01(0.5f - distance(p) * size * 0.5f), border);
    }

    static void WriteSoft(string name, int size, Func<Vector2, float> alpha, int border)
    {
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(alpha(p))));
            }
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        string path = $"{folder}/{name}.png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = Vector4.one * border;
        importer.spritePixelsPerUnit = 100f;
        importer.alphaIsTransparency = true;

        // Icons also appear on power-ups in the room, where they are often drawn much smaller than they are.
        importer.mipmapEnabled = border == 0;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // A full rectangle, so a stretched frame has no mesh of its own to distort.
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }
}
