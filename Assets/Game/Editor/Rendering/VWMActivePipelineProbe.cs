using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class VWMActivePipelineProbe
{
    public static object Execute()
    {
        var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        var quality = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;

        string currentPath = current != null ? AssetDatabase.GetAssetPath(current) : "<null>";
        string qualityPath = quality != null ? AssetDatabase.GetAssetPath(quality) : "<null>";

        string renderer = "<unknown>";
        if (current != null)
        {
            var so = new SerializedObject(current);
            var list = so.FindProperty("m_RendererDataList");
            var index = so.FindProperty("m_DefaultRendererIndex");
            if (list != null && index != null && list.arraySize > 0)
            {
                int i = index.intValue;
                if (i < 0 || i >= list.arraySize) i = 0;
                var obj = list.GetArrayElementAtIndex(i).objectReferenceValue;
                renderer = obj != null ? AssetDatabase.GetAssetPath(obj) : "<null>";
            }
        }

        return $"current={currentPath}; quality={qualityPath}; renderer={renderer}";
    }
}
