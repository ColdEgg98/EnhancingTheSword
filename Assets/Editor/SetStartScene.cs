using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public class SetStartScene
{
    static SetStartScene()
    {
        EditorSceneManager.activeSceneChangedInEditMode += (_, scene) => SetForScene(scene);
        EditorSceneManager.sceneSaved += scene =>
        {
            if (scene == SceneManager.GetActiveScene())
                SetForScene(scene);
        };
        SetForScene(SceneManager.GetActiveScene());
    }

    private static void SetForScene(Scene scene)
    {
        // Unity Test Runner creates and saves its own Play Mode bootstrap scene.
        if (scene.path == "Assets/01. Scenes/Expedition Test Scene.unity" ||
            scene.path.StartsWith("Assets/InitTestScene", StringComparison.Ordinal) ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-runTests") >= 0)
        {
            EditorSceneManager.playModeStartScene = null;
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        const string scenePath = "Assets/01. Scenes/LoadScene.unity";
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
        if (EditorSceneManager.playModeStartScene == null)
            Debug.LogWarning($"{scenePath} 경로에서 씬을 찾을 수 없습니다.");
    }
}
