using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class VWMCavityOutlineSetup
{
    public static object Execute()
    {
        const string rendererPath = "Assets/Game/Rendering/Content/Settings/PC_Renderer.asset";
        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
            return "PC_Renderer not found";

        Object cavityObject = null;
        foreach (var feature in rendererData.rendererFeatures)
        {
            if (feature is FullScreenPassRendererFeature f)
            {
                var path = f.passMaterial != null ? AssetDatabase.GetAssetPath(f.passMaterial) : "";
                if (path.Contains("ScreenOutline") || path.Contains("VWM_HandDrawnOutline"))
                {
                    f.SetActive(false);
                    EditorUtility.SetDirty(f);
                }
            }
        }

        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(rendererPath))
        {
            if (sub != null && sub.name == "ScreenSpaceCavityFeature")
            {
                cavityObject = sub;
                break;
            }
        }

        if (cavityObject == null)
            return "ScreenSpaceCavityFeature subasset not found";

        var so = new SerializedObject(cavityObject);
        SetBool(so, "settings.outlineEnabled", true);
        SetColor(so, "settings.outlineColor", new Color(0.025f, 0.018f, 0.012f, 0.95f));
        SetFloat(so, "settings.outlineThickness", 1.25f);
        SetFloat(so, "settings.outlineDepthThreshold", 0.012f);
        SetFloat(so, "settings.outlineNormalThreshold", 0.16f);
        SetFloat(so, "settings.outlineWobble", 0.12f);
        SetFloat(so, "settings.outlineWobbleScale", 18f);
        SetFloat(so, "settings.outlineInkVariation", 0.1f);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(cavityObject);
        rendererData.SetDirty();
        EditorUtility.SetDirty(rendererData);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(rendererPath, ImportAssetOptions.ForceUpdate);

        return "Outline moved into active ScreenSpaceCavityFeature";
    }

    private static void SetFloat(SerializedObject so, string path, float value)
    {
        var p = so.FindProperty(path);
        if (p != null) p.floatValue = value;
    }

    private static void SetBool(SerializedObject so, string path, bool value)
    {
        var p = so.FindProperty(path);
        if (p != null) p.boolValue = value;
    }

    private static void SetColor(SerializedObject so, string path, Color value)
    {
        var p = so.FindProperty(path);
        if (p != null) p.colorValue = value;
    }
}
