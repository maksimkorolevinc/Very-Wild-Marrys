using System;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GameplayReturnsBatchAuthoring
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use this wrapper only in the isolated batch validation project.");
        EditorSceneManager.OpenScene("Assets/Game/Scenes/Game/Store.unity", OpenSceneMode.Single);
        var build = BuildCustomerReturnsAndComputer.Run();
        var physics = FixPlayerAndDoorAuthoring.Run();
        var check = VerifyCustomerReturnsAuthoring.Run();
        var assets = ValidateProject.Run();
        PlayerSettings.runInBackground = false;
        var path = "C:/Projects/Very Wild Berries/Docs/Verification/GameplayReturns/Isolated-Authoring.json";
        File.WriteAllText(path, JsonConvert.SerializeObject(new { build, physics, check, assets, runInBackground = PlayerSettings.runInBackground }, Formatting.Indented));
        if (!(bool)check.GetType().GetProperty("success").GetValue(check)) throw new InvalidOperationException("Invalid gameplay authoring; see " + path);
        if (!(bool)assets.GetType().GetProperty("success").GetValue(assets)) throw new InvalidOperationException("Invalid asset references; see " + path);
        AssetDatabase.SaveAssets(); EditorSceneManager.SaveOpenScenes();
    }
}
