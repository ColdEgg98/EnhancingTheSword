using System;
using System.Linq;
using Expedition;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GuildPrefabBuilder
{
    const string ScenePath = "Assets/01. Scenes/Expedition Test Scene.unity";
    const string PrefabPath = "Assets/Resources/GuildBattle.prefab";

    // Rebuild from the authored formation without saving or altering the test scene.
    public static void Export()
    {
        if (SceneManager.GetSceneByPath(ScenePath).isLoaded)
            throw new InvalidOperationException("Close the expedition scene before exporting.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var roots = scene.GetRootGameObjects();
            var parent = new GameObject("GuildBattle");
            SceneManager.MoveGameObjectToScene(parent, scene);
            foreach (var root in roots) root.transform.SetParent(parent.transform, true);
            foreach (var listener in parent.GetComponentsInChildren<AudioListener>(true))
                UnityEngine.Object.DestroyImmediate(listener);
            foreach (var audio in parent.GetComponentsInChildren<SoundManager>(true))
                UnityEngine.Object.DestroyImmediate(audio);
            var battle = parent.GetComponentsInChildren<ExpeditionBattle>(true).Single();
            var serialized = new SerializedObject(battle);
            foreach (string key in new[] { "showLevelSelector", "godMode" })
                serialized.FindProperty(key).boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            foreach (var tr in parent.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject) > 0)
                    throw new InvalidOperationException(tr.name);
            var result = PrefabUtility.SaveAsPrefabAsset(parent, PrefabPath, out bool ok);
            if (!ok || !result) throw new InvalidOperationException("Could not export GuildBattle");
            Debug.Log("GUILD_PREFAB_OK");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
}
