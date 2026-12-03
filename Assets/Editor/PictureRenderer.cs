using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Photographs the fruit, the power-ups and the basket from their prefabs, for
/// the screens that show them flat, and puts each picture in its <see cref="FruitType"/>. Run it again after changing
/// a prefab.
/// </summary>
public static class PictureRenderer
{
    public const string folder = "Assets/Textures/Pictures";
    const int k_Size = 256;

    [MenuItem("Fruit Drop/Render Pictures")]
    public static void Render()
    {
        Directory.CreateDirectory(folder);

        // Waits for shaders rather than drawing things in cyan, or not at all, while they compile.
        bool asyncBefore = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:FruitType", new[] { "Assets/Data" }))
        {
            var type = AssetDatabase.LoadAssetAtPath<FruitType>(AssetDatabase.GUIDToAssetPath(guid));
            var picture = Photograph(type.prefab, type.name, type.isPowerUp ? 0f : 12f);
            var serialized = new SerializedObject(type);
            serialized.FindProperty("m_Picture").objectReferenceValue = picture;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            count++;
        }

        Photograph(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FruitBasket.prefab"), "Basket", 32f);
        ShaderUtil.allowAsyncCompilation = asyncBefore;
        AssetDatabase.SaveAssets();
        Debug.Log($"[PictureRenderer] Rendered {count + 1} pictures");
    }

    static Sprite Photograph(GameObject prefab, string name, float tilt)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var instance = preview.InstantiatePrefabInScene(prefab);
            instance.transform.position = Vector3.zero;

            // The lemon lies along the line of sight; it is shown from the side.
            if (name == "Lemon")
                instance.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            // The landing ring, the shadow under the basket and the golden apple's sparkle are not part of the thing.
            foreach (var marker in instance.GetComponentsInChildren<LandingMarker>())
                marker.gameObject.SetActive(false);

            foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>())
                particles.gameObject.SetActive(false);

            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (renderer.name.Contains("Shadow"))
                {
                    renderer.enabled = false;
                    continue;
                }

                if (hasBounds)
                    bounds.Encapsulate(renderer.bounds);
                else
                    bounds = renderer.bounds;

                hasBounds = true;
            }

            var camera = preview.camera;
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * (tilt > 20f ? 1.12f : 1.06f);
            camera.transform.rotation = Quaternion.Euler(tilt, 0f, 0f);
            camera.transform.position = bounds.center - camera.transform.forward * 2f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            preview.lights[0].intensity = 1.3f;
            preview.lights[0].transform.rotation = Quaternion.Euler(42f, -30f, 0f);
            preview.lights[1].intensity = 0.4f;
            preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);

            // Taken on black and on white: what differs between the two is how much shows through. This works
            // whatever the render pipeline does with the alpha channel.
            var onBlack = Shoot(preview, Color.black);
            var onWhite = Shoot(preview, Color.white);
            var pixels = new Color[onBlack.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                var difference = onWhite[i] - onBlack[i];
                float alpha = Mathf.Clamp01(1f - (difference.r + difference.g + difference.b) / 3f);
                var color = alpha > 0.004f ? onBlack[i] / alpha : Color.clear;
                color.a = alpha;
                pixels[i] = color;
            }

            return Save(pixels, name);
        }
        finally
        {
            preview.Cleanup();
        }
    }

    static Color[] Shoot(PreviewRenderUtility preview, Color background)
    {
        preview.camera.backgroundColor = background;
        preview.BeginPreview(new Rect(0f, 0f, k_Size, k_Size), GUIStyle.none);
        preview.camera.backgroundColor = background;
        preview.camera.clearFlags = CameraClearFlags.SolidColor;
        preview.Render(true);
        var shot = preview.EndPreview();

        // The preview may be larger than asked for on a high-resolution screen.
        var target = RenderTexture.GetTemporary(k_Size, k_Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(shot, target);
        var before = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(k_Size, k_Size, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0f, 0f, k_Size, k_Size), 0, 0);
        texture.Apply();
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(target);
        var pixels = texture.GetPixels();
        Object.DestroyImmediate(texture);
        return pixels;
    }

    static Sprite Save(Color[] pixels, string name)
    {
        var texture = new Texture2D(k_Size, k_Size, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        string path = $"{folder}/{name}.png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
