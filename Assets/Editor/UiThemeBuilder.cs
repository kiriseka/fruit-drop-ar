using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Development tool, not part of the game. Makes the text asset of the game's font and the <see cref="UiTheme"/>
/// asset that holds it together with the generated sprites. Run it again after adding an icon or changing the font.
/// </summary>
public static class UiThemeBuilder
{
    const string k_FontPath = "Assets/Fonts/Fredoka-SemiBold.ttf";
    const string k_FontAssetPath = "Assets/Fonts/Fredoka-SemiBold SDF.asset";
    const string k_OutlinePath = "Assets/Fonts/Fredoka-SemiBold Outlined.mat";
    const string k_ThemePath = "Assets/Resources/UiTheme.asset";

    // Everything the game writes: the printable ASCII characters and a few signs.
    const string k_ExtraCharacters = "×·–—’‘“”…©é";

    [MenuItem("Fruit Drop/Build UI Theme")]
    public static void Build()
    {
        if (!File.Exists($"{UiSpriteGenerator.folder}/Panel.png"))
            UiSpriteGenerator.Generate();

        Directory.CreateDirectory("Assets/Resources");
        var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(k_ThemePath);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<UiTheme>();
            AssetDatabase.CreateAsset(theme, k_ThemePath);
        }

        var serialized = new SerializedObject(theme);
        serialized.FindProperty("m_Font").objectReferenceValue = BuildFont();
        serialized.FindProperty("m_OutlinedText").objectReferenceValue = BuildOutline(BuildFont());
        foreach (string frame in new[] { "Panel", "Pill", "Circle", "Ring", "Shadow", "EdgeGlow" })
            serialized.FindProperty("m_" + frame).objectReferenceValue = LoadSprite(frame);

        var icons = new List<Sprite>();
        foreach (string path in Directory.GetFiles(UiSpriteGenerator.folder, "Icon*.png"))
            icons.Add(LoadSprite(Path.GetFileNameWithoutExtension(path)));

        var list = serialized.FindProperty("m_Icons");
        list.arraySize = icons.Count;
        for (int i = 0; i < icons.Count; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = icons[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        Debug.Log($"[UiThemeBuilder] Theme built with {icons.Count} icons");
    }

    static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpriteGenerator.folder}/{name}.png");
    }

    static Material BuildOutline(TMP_FontAsset font)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_OutlinePath);
        if (material == null)
        {
            material = new Material(font.material);
            AssetDatabase.CreateAsset(material, k_OutlinePath);
        }

        // The letters are made wider by about what the edge takes from them.
        material.EnableKeyword("OUTLINE_ON");
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
        material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.18f);
        material.SetColor(ShaderUtilities.ID_OutlineColor, UiBuilder.forest);
        EditorUtility.SetDirty(material);
        return material;
    }

    static TMP_FontAsset BuildFont()
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_FontAssetPath);
        if (existing != null)
            return existing;

        var font = AssetDatabase.LoadAssetAtPath<Font>(k_FontPath);
        var fontAsset = TMP_FontAsset.CreateFontAsset(font, 84, 10, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        fontAsset.name = "Fredoka-SemiBold SDF";
        var characters = new System.Text.StringBuilder(k_ExtraCharacters);
        for (char c = ' '; c <= '~'; c++)
            characters.Append(c);

        if (!fontAsset.TryAddCharacters(characters.ToString(), out string missing))
            Debug.LogWarning($"[UiThemeBuilder] The font has no glyph for: {missing}");

        // Fixed from here on. A font that adds characters while the game runs would rewrite the asset in the editor.
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(fontAsset, k_FontAssetPath);
        for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
        {
            fontAsset.atlasTextures[i].name = $"Fredoka Atlas {i}";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[i], fontAsset);
        }

        fontAsset.material.name = "Fredoka Material";
        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        Debug.Log($"[UiThemeBuilder] Font asset with {fontAsset.characterTable.Count} characters on {fontAsset.atlasTextures.Length} atlas textures");
        return fontAsset;
    }
}
