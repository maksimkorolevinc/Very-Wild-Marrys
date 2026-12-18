using System;
using System.Linq;
using Infrastructure.Unity.GameEvents;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;
using Object=UnityEngine.Object;

public static class TuneVolcanoPresentation
{
    const string Root="Assets/Game/GameEvents/Content/Volcano";
    public static object Run()
    {
        var scene=SceneManager.GetActiveScene();if(Application.isPlaying || scene.isDirty)throw new Exception("Saved Edit Mode required.");
        var shader=Shader.Find("Very Wild Berries/Toon Lava");if(shader==null || ShaderUtil.ShaderHasError(shader))throw new Exception("Toon lava shader did not compile.");
        string materialPath=Root+"/Art/ToonLava.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}else material.shader=shader;
        EditorUtility.SetDirty(material);
        var pool=PrefabUtility.LoadPrefabContents(Root+"/LavaPool.prefab");
        try
        {
            var old=pool.transform.Find("LavaSurface");if(old!=null)Object.DestroyImmediate(old.gameObject);
            var poolMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/Art/LavaPoolMesh.asset");
            if(poolMesh==null)throw new Exception("Create LavaPoolMesh.asset with CreateLavaPoolMesh.Run before tuning presentation.");
            var mesh=pool.transform.Find("Lava Mesh");
            if(mesh==null){mesh=new GameObject("Lava Mesh",typeof(MeshFilter),typeof(MeshRenderer)).transform;mesh.SetParent(pool.transform,false);}
            mesh.localScale=Vector3.one;mesh.localPosition=Vector3.zero;mesh.localRotation=Quaternion.identity;
            mesh.GetComponent<MeshFilter>().sharedMesh=poolMesh;mesh.GetComponent<MeshRenderer>().sharedMaterial=material;
            var sparks=pool.transform.Find("LavaSparks");
            if(sparks==null){sparks=new GameObject("LavaSparks").transform;sparks.SetParent(pool.transform,false);sparks.localPosition=Vector3.up*0.05f;sparks.gameObject.AddComponent<VisualEffect>();}
            sparks.GetComponent<VisualEffect>().visualEffectAsset=AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(Root+"/VFX/LavaSparks.vfx");
            var light=pool.transform.Find("Lava Glow");if(light==null){light=new GameObject("Lava Glow").transform;light.SetParent(pool.transform,false);light.gameObject.AddComponent<Light>();}
            light.localPosition=Vector3.up*0.3f;var source=light.GetComponent<Light>();source.type=LightType.Point;source.color=new Color(1,0.16f,0.02f);source.intensity=1.5f;source.range=3;source.shadows=LightShadows.None;
            var view=pool.GetComponent<LavaPoolView>();Ref(view,"surface",mesh.GetComponent<MeshRenderer>());Ref(view,"glow",source);Refs(view,"effects",pool.GetComponentsInChildren<VisualEffect>().Cast<Object>().ToArray());
            PrefabUtility.SaveAsPrefabAsset(pool,Root+"/LavaPool.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(pool);}
        var volcano=PrefabUtility.LoadPrefabContents(Root+"/Volcano.prefab");
        try
        {
            var visual=volcano.transform.Find("Visuals");
            var imported=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Art/Volcano.fbx");
            var mesh=volcano.GetComponentInChildren<MeshRenderer>().transform;
            var size=visual.Find("Model Size");if(size==null){size=new GameObject("Model Size").transform;size.SetParent(visual,false);mesh.SetParent(size,false);}
            size.localScale=new Vector3(20,24,20);mesh.localScale=imported.transform.localScale;mesh.localRotation=imported.transform.localRotation;mesh.localPosition=imported.transform.localPosition;
            var crater=mesh.Find("Crater");if(crater==null){crater=new GameObject("Crater").transform;crater.SetParent(mesh,false);}crater.localPosition=new Vector3(0,0,-0.052f);
            foreach(var effect in volcano.GetComponentsInChildren<VisualEffect>())effect.transform.position=crater.position;
            var impulse=volcano.GetComponent<CinemachineImpulseSource>();impulse.DefaultVelocity=new Vector3(0.25f,0.85f,0.15f);impulse.ImpulseDefinition.ImpulseChannel=32768;
            var view=volcano.GetComponent<VolcanoEventView>();Ref(view,"craterAnchor",crater);
            var serialized=new SerializedObject(view);serialized.FindProperty("riseDepth").floatValue=110f;serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(volcano,Root+"/Volcano.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(volcano);}
        var layout=Object.FindAnyObjectByType<VolcanoEventScene>();layout.VolcanoAnchor.position=new Vector3(-220,0,-20);
        foreach(var listener in Object.FindObjectsByType<CinemachineImpulseListener>(FindObjectsInactive.Include))listener.ChannelMask|=32768;
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        if(AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(Root+"/VFX/LavaSurface.vfx")!=null)AssetDatabase.DeleteAsset(Root+"/VFX/LavaSurface.vfx");
        return new {success=true,shader=shader.name,anchor=layout.VolcanoAnchor.position.ToString(),scale="20 / 24 / 20",impulseChannel=32768};
    }
    static void Ref(Object owner,string field,Object value){var serialized=new SerializedObject(owner);serialized.FindProperty(field).objectReferenceValue=value;serialized.ApplyModifiedPropertiesWithoutUndo();}
    static void Refs(Object owner,string field,params Object[] values){var serialized=new SerializedObject(owner);var property=serialized.FindProperty(field);property.arraySize=values.Length;for(int i=0;i<values.Length;i++)property.GetArrayElementAtIndex(i).objectReferenceValue=values[i];serialized.ApplyModifiedPropertiesWithoutUndo();}
}
