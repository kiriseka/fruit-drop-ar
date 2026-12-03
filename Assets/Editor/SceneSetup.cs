using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Brings the game's scene up to date: adds the components a newer version
/// needs to the objects they belong on and fills in their references. Running it again changes nothing.
/// </summary>
public static class SceneSetup
{
    public const string scenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Fruit Drop/Set Up Scene")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Leave Play mode first");

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != scenePath)
            scene = EditorSceneManager.OpenScene(scenePath);

        var safeArea = Find("Safe Area");
        Ensure<FruitPointer>(safeArea);
        Ensure<ScreenGlow>(safeArea);

        var splats = Ensure<FloorSplats>(Find("Game"));
        SetReference(splats, "m_Material", AssetDatabase.LoadAssetAtPath<Material>(FloorArtGenerator.splatMaterialPath));

        var powerUps = Ensure<PowerUpManager>(Find("Game"));
        var types = new System.Collections.Generic.List<UnityEngine.Object>();
        foreach (PowerUpType powerUp in Enum.GetValues(typeof(PowerUpType)))
        {
            if (powerUp != PowerUpType.None)
                types.Add(AssetDatabase.LoadAssetAtPath<FruitType>($"{PowerUpBuilder.dataFolder}/{powerUp}.asset"));
        }

        SetReferences(powerUps, "m_Types", types);
        Ensure<PowerUpAura>(Find("Game"));

        // Parts of V1.0's screens that are built in code since V2.0.
        Remove("Status Background");
        Remove("Round Bar");
        Remove("Countdown Text");
        Remove("Game Over Panel");
        Remove("Start Button");
        if (Find("Status Canvas").TryGetComponent<ARStatusText>(out var oldStatus))
            UnityEngine.Object.DestroyImmediate(oldStatus);

        Ensure<ARStatusText>(safeArea);
        Ensure<GameOverScreen>(safeArea);
        Ensure<SettingsPanel>(safeArea);
        Ensure<ProblemScreen>(safeArea);
        SetReference(safeArea.GetComponent<HowToPlayPanel>(), "m_BasketPicture", AssetDatabase.LoadAssetAtPath<Sprite>($"{PictureRenderer.folder}/Basket.png"));

        var audio = Find("Game").GetComponent<GameAudio>();
        SetReference(audio, "m_TapClip", LoadSound("ButtonTap"));
        SetReference(audio, "m_CountBeepClip", LoadSound("CountBeep"));
        SetReference(audio, "m_CountGoClip", LoadSound("CountGo"));
        SetReference(audio, "m_ComboUpClip", LoadSound("ComboUp"));
        SetReference(audio, "m_PerfectClip", LoadSound("Perfect"));
        SetReference(audio, "m_PowerUpClip", LoadSound("PowerUp"));
        SetReference(audio, "m_PowerUpEndClip", LoadSound("PowerUpEnd"));
        SetReference(audio, "m_ShieldClip", LoadSound("ShieldBlock"));
        SetReference(audio, "m_RushClip", LoadSound("RushStart"));
        var music = Ensure<GameMusic>(Find("Game"));
        SetReference(music, "m_CalmClip", LoadSound("MusicCalm"));
        SetReference(music, "m_BeatClip", LoadSound("MusicBeat"));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[SceneSetup] Scene is up to date");
    }

    static GameObject Find(string name)
    {
        foreach (var transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (transform.name == name)
                return transform.gameObject;
        }

        throw new InvalidOperationException($"No object called {name} in the scene");
    }

    static AudioClip LoadSound(string name)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundGenerator.folder}/{name}.wav");
    }

    static void Remove(string name)
    {
        foreach (var transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (transform == null || transform.name != name)
                continue;

            UnityEngine.Object.DestroyImmediate(transform.gameObject);
            Debug.Log($"[SceneSetup] Removed {name}");
            return;
        }
    }

    static void SetReference(Component component, string property, UnityEngine.Object value)
    {
        if (value == null)
            throw new InvalidOperationException($"Nothing to put in {component.GetType().Name}.{property}");

        var serialized = new SerializedObject(component);
        serialized.FindProperty(property).objectReferenceValue = value;
        if (serialized.ApplyModifiedPropertiesWithoutUndo())
            EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
    }

    static void SetReferences(Component component, string property, System.Collections.Generic.List<UnityEngine.Object> values)
    {
        var serialized = new SerializedObject(component);
        var list = serialized.FindProperty(property);
        list.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            if (values[i] == null)
                throw new InvalidOperationException($"Nothing to put in {component.GetType().Name}.{property}[{i}]");

            list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        if (serialized.ApplyModifiedPropertiesWithoutUndo())
            EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
    }

    static T Ensure<T>(GameObject target) where T : Component
    {
        if (!target.TryGetComponent<T>(out var component))
        {
            component = target.AddComponent<T>();
            Debug.Log($"[SceneSetup] Added {typeof(T).Name} to {target.name}");
            EditorSceneManager.MarkSceneDirty(target.scene);
        }

        return component;
    }
}
