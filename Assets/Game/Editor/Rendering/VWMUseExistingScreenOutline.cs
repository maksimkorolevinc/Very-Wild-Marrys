using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class VWMUseExistingScreenOutline
{
    public static object Execute()
    {
        const string rendererPath = "Assets/Game/Rendering/Content/Settings/PC_Renderer.asset";
        const string materialPath = "Assets/Game/Rendering/Content/ScreenOutline/ScreenOutline.mat";

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (rendererData == null || mat == null)
            return "Renderer or outline material not found";

        FullScreenPassRendererFeature target = null;
        foreach (var feature in rendererData.rendererFeatures)
        {
            if (feature is FullScreenPassRendererFeature fullScreen)
            {
                var path = fullScreen.passMaterial != null
                    ? AssetDatabase.GetAssetPath(fullScreen.passMaterial)
                    : "";

                if (path.Contains("ScreenOutline") || target == null)
                    target = fullScreen;
            }
        }

        if (target == null)
            return "FullScreenPassRendererFeature not found";

        if (mat.HasProperty("_Outline_Color"))
            mat.SetColor("_Outline_Color", new Color(0.025f, 0.018f, 0.012f, 1f));
        if (mat.HasProperty("_Color_Threshold"))
            mat.SetFloat("_Color_Threshold", 0.035f);
        if (mat.HasProperty("_Normal_Threshold"))
            mat.SetFloat("_Normal_Threshold", 0.08f);

        target.SetActive(true);
        target.passMaterial = mat;
        target.fetchColorBuffer = true;
        target.requirements = ScriptableRenderPassInput.Normal;
        target.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
        target.passIndex = 0;
        target.bindDepthStencilAttachment = false;

        EditorUtility.SetDirty(mat);
        EditorUtility.SetDirty(target);
        rendererData.SetDirty();
        EditorUtility.SetDirty(rendererData);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(rendererPath, ImportAssetOptions.ForceUpdate);

        return "Existing ScreenOutline Shader Graph enabled";
    }
}
