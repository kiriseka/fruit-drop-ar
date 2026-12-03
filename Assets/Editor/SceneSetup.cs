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
    const string k_ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Fruit Drop/Set Up Scene")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Leave Play mode first");

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != k_ScenePath)
            scene = EditorSceneManager.OpenScene(k_ScenePath);

        var safeArea = Find("Safe Area");
        Ensure<FruitPointer>(safeArea);
        Ensure<ScreenGlow>(safeArea);

        var splats = Ensure<FloorSplats>(Find("Game"));
        SetReference(splats, "m_Material", AssetDatabase.LoadAssetAtPath<Material>(FloorArtGenerator.splatMaterialPath));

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

    static void SetReference(Component component, string property, UnityEngine.Object value)
    {
        if (value == null)
            throw new InvalidOperationException($"Nothing to put in {component.GetType().Name}.{property}");

        var serialized = new SerializedObject(component);
        serialized.FindProperty(property).objectReferenceValue = value;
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
