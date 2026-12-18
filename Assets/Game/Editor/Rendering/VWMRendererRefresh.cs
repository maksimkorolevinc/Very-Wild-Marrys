using UnityEditor;
using UnityEngine.Rendering.Universal;

public static class VWMRendererRefresh
{
    public static object Execute()
    {
        const string path = "Assets/Game/Rendering/Content/Settings/PC_Renderer.asset";
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (data == null) return "PC_Renderer not found";
        data.SetDirty();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return "PC_Renderer invalidated and reimported";
    }
}
