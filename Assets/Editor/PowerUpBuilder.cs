using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Makes the five power-ups: a glass bubble with an icon inside, built on the
/// red apple's prefab so that falling, catching and the landing ring work the same, and the data asset that goes with
/// it. Run it again after changing a colour or an icon.
/// </summary>
public static class PowerUpBuilder
{
    public const string dataFolder = "Assets/Data/PowerUps";
    const string k_PrefabFolder = "Assets/Prefabs/PowerUps";
    const string k_BasePrefab = "Assets/Prefabs/Fruit/RedApple.prefab";
    const string k_BubbleMaterial = "Assets/Materials/PowerUpBubble.mat";

    // Has to stay below the basket's rim (0.07 m), or the bubble touches the floor before its middle passes the rim.
    const float k_Radius = 0.062f;

    // In the order the HUD shows them. The weights are relative; the heart only counts when one is missing.
    static readonly (PowerUpType powerUp, string name, string icon, Color color, float weight)[] s_PowerUps =
    {
        (PowerUpType.Magnet, "Magnet", "Magnet", new Color(0.62f, 0.42f, 0.91f), 1f),
        (PowerUpType.SlowTime, "Slow time", "Slow", new Color(0.18f, 0.62f, 0.90f), 1f),
        (PowerUpType.DoublePoints, "Double points", "Double", new Color(0.96f, 0.55f, 0.12f), 1f),
        (PowerUpType.Shield, "Shield", "Shield", new Color(0.24f, 0.70f, 0.44f), 1f),
        (PowerUpType.ExtraHeart, "Extra heart", "HeartPlus", new Color(0.90f, 0.28f, 0.34f), 1.5f),
    };

    [MenuItem("Fruit Drop/Build Power-ups")]
    public static void Build()
    {
        Directory.CreateDirectory(dataFolder);
        Directory.CreateDirectory(k_PrefabFolder);
        var bubble = BubbleMaterial();
        foreach (var entry in s_PowerUps)
        {
            var prefab = BuildPrefab(entry.powerUp, entry.icon, entry.color, bubble);
            string path = $"{dataFolder}/{entry.powerUp}.asset";
            var type = AssetDatabase.LoadAssetAtPath<FruitType>(path);
            if (type == null)
            {
                type = ScriptableObject.CreateInstance<FruitType>();
                AssetDatabase.CreateAsset(type, path);
            }

            var serialized = new SerializedObject(type);
            serialized.FindProperty("m_DisplayName").stringValue = entry.name;
            serialized.FindProperty("m_Prefab").objectReferenceValue = prefab;
            serialized.FindProperty("m_Color").colorValue = entry.color;
            serialized.FindProperty("m_Radius").floatValue = k_Radius;
            serialized.FindProperty("m_Points").intValue = 0;
            serialized.FindProperty("m_FallSpeed").floatValue = 0.8f;
            serialized.FindProperty("m_SpawnWeight").floatValue = entry.weight;
            serialized.FindProperty("m_PowerUp").enumValueIndex = (int)entry.powerUp;
            serialized.FindProperty("m_Icon").stringValue = entry.icon;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[PowerUpBuilder] Built {s_PowerUps.Length} power-ups");
    }

    static Material BubbleMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_BubbleMaterial);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, k_BubbleMaterial);
        }

        // Clear glass: hardly any colour of its own, with a bright highlight from the light.
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Smoothness", 0.95f);
        material.SetColor("_BaseColor", new Color(0.75f, 0.95f, 1f, 0.28f));
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }

    static GameObject BuildPrefab(PowerUpType powerUp, string icon, Color color, Material bubble)
    {
        var root = PrefabUtility.LoadPrefabContents(k_BasePrefab);
        root.name = $"PowerUp{powerUp}";
        Object.DestroyImmediate(root.transform.Find("Body").gameObject);

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Bubble";
        Object.DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(root.transform, false);
        sphere.transform.localScale = Vector3.one * (k_Radius * 2f);
        var renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = bubble;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // A coloured disc with the white icon on it, always turned to the player.
        var face = new GameObject("Icon", typeof(Billboard));
        face.transform.SetParent(root.transform, false);
        NewSprite("Disc", face.transform, "Circle", color, k_Radius * 1.5f, 1);
        NewSprite("Sign", face.transform, "Icon" + icon, Color.white, k_Radius * 1.1f, 2);

        string path = $"{k_PrefabFolder}/{root.name}.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return prefab;
    }

    static void NewSprite(string name, Transform parent, string sprite, Color color, float size, int order)
    {
        var picture = new GameObject(name).AddComponent<SpriteRenderer>();
        picture.transform.SetParent(parent, false);
        picture.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpriteGenerator.folder}/{sprite}.png");
        picture.color = color;
        picture.sortingOrder = order;
        picture.transform.localScale = Vector3.one * (size / picture.sprite.bounds.size.x);
    }
}
