using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class Lab03StoreBuild
{
    private const string Store = "Assets/Game/Scenes/Game/Store.unity";

    public static object Run(string expected)
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!string.Equals(project, Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase) ||
            EditorApplication.isPlaying)
            throw new InvalidOperationException("Use the designated validation copy.");
        string[] dependencies = AssetDatabase.GetDependencies(Store, true);
        string lighting = dependencies.Single(p => p.EndsWith("/StoreData/LightingData.asset", StringComparison.Ordinal));
        if (AssetDatabase.LoadMainAssetAtPath(lighting) == null)
            throw new FileNotFoundException("Store baked lighting data is not imported.", lighting);
        int maps = dependencies.Count(p => p.Contains("/StoreData/Lightmap-") && p.EndsWith("_comp_light.exr"));
        if (maps == 0) throw new InvalidOperationException("Store has no color lightmaps.");

        PlayerSettings.companyName = "Very Wild Berries Practice";
        PlayerSettings.productName = "Store Lighting Lab 03";
        PlayerSettings.runInBackground = true;
        PlayerSettings.enableFrameTimingStats = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });

        string output = Path.Combine(expected, "StoreLightingPlayer");
        string evidence = Path.Combine(output, "StoreLightingEvidence");
        Directory.CreateDirectory(evidence);
        string complete = Path.Combine(evidence, "Complete.txt");
        if (File.Exists(complete)) File.Delete(complete);
        File.WriteAllText(Path.Combine(evidence, "LightingAsset.txt"), lighting + Environment.NewLine + "Color maps: " + maps);
        var options = new BuildPlayerOptions
        {
            target = BuildTarget.StandaloneWindows64,
            scenes = new[] { Store },
            locationPathName = Path.Combine(output, "StoreLightingLab03.exe"),
            extraScriptingDefines = new[] { "STORE_LIGHTING_LAB" },
            options = BuildOptions.AutoRunPlayer | BuildOptions.Development
        };
        var result = BuildPipeline.BuildPlayer(options).summary;
        File.WriteAllText(Path.Combine(evidence, "BuildSummary.txt"),
            $"{result.result} / errors {result.totalErrors} / size {result.totalSize}");
        if (result.result != BuildResult.Succeeded) throw new InvalidOperationException("Store build failed.");
        return new { facade = Store, lighting, maps, profile = GraphicsSettings.defaultRenderPipeline?.name };
    }
}

