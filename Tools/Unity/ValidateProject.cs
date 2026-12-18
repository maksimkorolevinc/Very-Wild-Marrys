using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class ValidateProject
{
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Validation requires edit mode");
        var problems = new List<string>(); int prefabs = 0, configurations = 0, scenes = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid); var root = AssetDatabase.LoadAssetAtPath<GameObject>(path); prefabs++; Check(root, path, problems);
        }
        foreach (var path in AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith("Assets/Game/") && path.EndsWith(".asset")))
        {
            var objects = AssetDatabase.LoadAllAssetsAtPath(path); configurations++;
            if (objects.Length == 0 || objects.Any(obj => obj == null)) problems.Add("Missing configuration script: " + path);
        }
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Game/Scenes" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid); var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single); scenes++;
                foreach (var root in scene.GetRootGameObjects()) Check(root, path, problems);
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
        var result = new { success = problems.Count == 0, prefabs, configurations, scenes, problems };
        Directory.CreateDirectory("Docs/Verification"); File.WriteAllText("Docs/Verification/Assets.json", JsonConvert.SerializeObject(result, Formatting.Indented));
        return result;
    }
    static void Check(GameObject root, string path, List<string> problems)
    {
        if (root == null) { problems.Add("Unloaded prefab: " + path); return; }
        foreach (var transform in root.GetComponentsInChildren<Transform>(true))
        {
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0) problems.Add("Missing script: " + path + ":" + transform.name);
            foreach (var component in transform.GetComponents<MonoBehaviour>())
            {
                if (component == null) continue;
                var serialized = new SerializedObject(component); var property = serialized.GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null && property.objectReferenceEntityIdValue != default)
                        problems.Add("Broken reference: " + path + ":" + transform.name + ":" + component.GetType().Name + "." + property.propertyPath);
            }
        }
    }
}
