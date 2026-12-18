using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;
using Unity.Cinemachine;

public static class InspectVolcanoScene
{
    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    public static object Run()
    {
        var scene = SceneManager.GetActiveScene();
        return new {scene=scene.path,dirty=scene.isDirty,
            cameras=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include).Select(c=>new {path=Path(c.transform),position=c.transform.position.ToString(),forward=c.transform.forward.ToString(),far=c.farClipPlane}).ToArray(),
            cinemachine=UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include).Select(c=>new{path=Path(c.transform),position=c.transform.position.ToString(),forward=c.transform.forward.ToString(),listener=c.GetComponent<CinemachineImpulseListener>()!=null}).ToArray(),
            volumes=UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).Select(v=>new{path=Path(v.transform),priority=v.priority,weight=v.weight,global=v.isGlobal,profile=AssetDatabase.GetAssetPath(v.sharedProfile)}).ToArray(),
            surfaces=UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Where(c=>c.name.IndexOf("floor",StringComparison.OrdinalIgnoreCase)>=0 || c.name.IndexOf("ground",StringComparison.OrdinalIgnoreCase)>=0 || c.name.IndexOf("terrain",StringComparison.OrdinalIgnoreCase)>=0 || c.name.IndexOf("door",StringComparison.OrdinalIgnoreCase)>=0).Select(c=>new{path=Path(c.transform),center=c.bounds.center.ToString(),size=c.bounds.size.ToString()}).Take(35).ToArray(),
            models=AssetDatabase.LoadAllAssetsAtPath("Assets/Game/GameEvents/Content/Volcano/Art/Volcano.fbx").Select(o=>new{o.name,type=o.GetType().Name}).ToArray(),
            materials=AssetDatabase.FindAssets("t:Material",new[]{"Assets/Game/Shared"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.IndexOf("common",StringComparison.OrdinalIgnoreCase)>=0 || p.IndexOf("palette",StringComparison.OrdinalIgnoreCase)>=0).ToArray(),
            vfx=DumpGraph("Assets/Game/Shared/Content/Effects/Smoke.vfx")};
    }
    static object DumpGraph(string path)
    {
        var graph=AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(o=>o.GetType().Name=="VFXGraph");
        if(graph==null)return AssetDatabase.LoadAllAssetsAtPath(path).Select(o=>o.GetType().FullName).ToArray();
        var children=Get(graph,"children") as System.Collections.IEnumerable;
        return children.Cast<object>().Select(c=>new{type=c.GetType().FullName,slots=Slots(c),children=(Get(c,"children") as System.Collections.IEnumerable)?.Cast<object>().Select(b=>new{type=b.GetType().FullName,slots=Slots(b)}).ToArray()}).ToArray();
    }
    static object[] Slots(object o) => (Get(o,"inputSlots") as System.Collections.IEnumerable)?.Cast<object>().Select(s=>(object)new{name=Get(s,"name")?.ToString(),value=Get(s,"value")?.ToString(),type=Get(s,"value")?.GetType().FullName}).ToArray();
    static object Get(object o,string property) => o.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(o);
}
