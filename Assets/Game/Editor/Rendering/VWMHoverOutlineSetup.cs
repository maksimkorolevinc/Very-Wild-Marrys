using Rendering.HoverOutline;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-shot setup для PC_Renderer.
///
/// Держим это как Editor utility, а не правим renderer YAML руками: Unity сама
/// создаёт корректный sub-asset, fileID и rendererFeatureMap.
/// </summary>
public static class VWMHoverOutlineSetup
{
    public static object Execute()
    {
        const string rendererPath = "Assets/Game/Rendering/Content/Settings/PC_Renderer.asset";

        UniversalRendererData rendererData =
            AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);

        if (rendererData == null)
            return "PC_Renderer not found.";

        HoverOutlineFeature feature = null;

        // Сначала ищем feature в активном rendererFeatures list.
        foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
        {
            if (existing is HoverOutlineFeature found)
            {
                feature = found;
                break;
            }
        }

        // Если list потерял ссылку, но sub-asset уже существует, переиспользуем его.
        if (feature == null)
        {
            foreach (Object subAsset in AssetDatabase.LoadAllAssetsAtPath(rendererPath))
            {
                if (subAsset is HoverOutlineFeature found)
                {
                    feature = found;
                    break;
                }
            }
        }

        if (feature == null)
        {
            feature = ScriptableObject.CreateInstance<HoverOutlineFeature>();
            feature.name = "HoverOutlineFeature";

            AssetDatabase.AddObjectToAsset(feature, rendererData);
        }

        if (!rendererData.rendererFeatures.Contains(feature))
            rendererData.rendererFeatures.Add(feature);

        feature.SetActive(true);
        feature.settings.renderPassEvent =
            UnityEngine.Rendering.Universal.RenderPassEvent.AfterRenderingPostProcessing;

        const string shaders = "Assets/Game/Rendering/Content/HoverOutline/";
        var featureData = new SerializedObject(feature);
        featureData.FindProperty("maskShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(shaders + "HoverMask.shader");
        featureData.FindProperty("lineExtentsShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ComputeShader>(shaders + "HoverLineExtents.compute");
        featureData.FindProperty("silhouetteShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(shaders + "HoverSilhouetteFill.shader");
        featureData.FindProperty("compositeShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(shaders + "HoverComposite.shader");
        featureData.ApplyModifiedPropertiesWithoutUndo();
        feature.Create();

        EditorUtility.SetDirty(feature);
        rendererData.SetDirty();
        EditorUtility.SetDirty(rendererData);

        AssetDatabase.SaveAssetIfDirty(rendererData);
        AssetDatabase.ImportAsset(rendererPath, ImportAssetOptions.ForceUpdate);

        return $"HoverOutlineFeature installed. Active features: {rendererData.rendererFeatures.Count}.";
    }
}
