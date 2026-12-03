using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Draws what lies on the floor from formulas: the crossed-out landing ring
/// for fruit to avoid and the splat of a missed fruit. Also makes the splat's material and puts the crossed ring on
/// the landing marker. Run it again after changing a formula; nothing has to be wired again.
/// </summary>
public static class FloorArtGenerator
{
    public const string splatMaterialPath = "Assets/Materials/Splat.mat";
    const string k_HazardRingPath = "Assets/Textures/LandingRingHazard.png";
    const string k_SplatPath = "Assets/Textures/Splat.png";
    const string k_MarkerPath = "Assets/Prefabs/Fruit/LandingMarker.prefab";
    const int k_Size = 256;

    [MenuItem("Fruit Drop/Generate Floor Art")]
    public static void Generate()
    {
        Write(k_HazardRingPath, HazardRing);
        Write(k_SplatPath, Splat);

        var material = AssetDatabase.LoadAssetAtPath<Material>(splatMaterialPath);
        if (material == null)
        {
            AssetDatabase.CopyAsset("Assets/Materials/LandingMarker.mat", splatMaterialPath);
            material = AssetDatabase.LoadAssetAtPath<Material>(splatMaterialPath);
        }

        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(k_SplatPath));
        material.SetColor("_BaseColor", Color.white);

        var marker = PrefabUtility.LoadPrefabContents(k_MarkerPath);
        var serialized = new SerializedObject(marker.GetComponent<LandingMarker>());
        serialized.FindProperty("m_HazardTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(k_HazardRingPath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(marker, k_MarkerPath);
        PrefabUtility.UnloadPrefabContents(marker);
        AssetDatabase.SaveAssets();
        Debug.Log("[FloorArtGenerator] Wrote the floor art");
    }

    // The same ring as LandingRing.png: white from 0.80 to 0.93 with dark outlines and a light fill. The cross has the
    // same dark outline, so it shows on a light floor as well.
    static Color HazardRing(Vector2 p)
    {
        float r = p.magnitude;
        float shape = Mathf.Min(Mathf.Abs(r - 0.865f) - 0.065f, Mathf.Min(Arm(p, 1f), Arm(p, -1f)));
        float white = Cover(shape);
        float dark = Cover(shape - 0.045f);
        float fill = Cover(r - 0.8f) * 0.15f;

        // White where the shape is, dark in the outline around it, and the light fill elsewhere inside the ring.
        float shade = dark > 0f ? Mathf.Lerp(0.05f, 1f, white) : 1f;
        return new Color(shade, shade, shade, Mathf.Max(fill, dark * 0.75f, white));
    }

    static float Arm(Vector2 p, float side)
    {
        var direction = new Vector2(1f, side).normalized;
        float along = Mathf.Clamp(Vector2.Dot(p, direction), -0.42f, 0.42f);
        return (p - direction * along).magnitude - 0.085f;
    }

    // A round blot with uneven edges and a few drops around it.
    static Color Splat(Vector2 p)
    {
        float angle = Mathf.Atan2(p.y, p.x);
        float edge = 0.52f + 0.09f * Mathf.Sin(angle * 5f + 0.6f) + 0.06f * Mathf.Sin(angle * 8f + 2f) + 0.03f * Mathf.Sin(angle * 13f);
        float distance = p.magnitude - edge;
        for (int i = 0; i < 7; i++)
        {
            float at = i * 0.9f + 0.4f;
            float away = 0.72f + 0.13f * Mathf.Sin(i * 2.3f);
            float size = 0.045f + 0.03f * Mathf.Abs(Mathf.Sin(i * 1.7f));
            distance = Mathf.Min(distance, (p - new Vector2(Mathf.Cos(at), Mathf.Sin(at)) * away).magnitude - size);
        }

        // Darker toward the rim, as liquid is.
        float shade = Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(-0.18f, 0f, distance));
        return new Color(shade, shade, shade, Cover(distance));
    }

    static float Cover(float distance) => Mathf.Clamp01(0.5f - distance * k_Size * 0.5f);

    static void Write(string path, Func<Vector2, Color> colour)
    {
        var texture = new Texture2D(k_Size, k_Size, TextureFormat.RGBA32, false);
        for (int y = 0; y < k_Size; y++)
        {
            for (int x = 0; x < k_Size; x++)
                texture.SetPixel(x, y, colour(new Vector2((x + 0.5f) / k_Size * 2f - 1f, (y + 0.5f) / k_Size * 2f - 1f)));
        }

        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
    }
}
