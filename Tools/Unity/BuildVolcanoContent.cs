using System;
using System.Linq;
using GameEvents;
using GameplayTags;
using Infrastructure.Unity.GameEvents;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;
using Object=UnityEngine.Object;

public static class BuildVolcanoContent
{
    const string Root="Assets/Game/GameEvents/Content/Volcano";
    public static object Run()
    {
        var scene=SceneManager.GetActiveScene();
        if(Application.isPlaying || scene.isDirty || scene.path!="Assets/Game/Scenes/Game/Store.unity")throw new Exception("Expected saved Store in Edit Mode.");
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Art/Volcano.fbx");
        if(model==null)throw new Exception("Import the Blender model first.");
        var palette=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Shared/Art/Textures/ImphenziaPixPal_BaseColor.png");
        foreach(var name in new[]{"VolcanoBasalt","VolcanoCrater","VolcanoLava"})
        {
            string path=Root+"/Art/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetTexture("_BaseMap",palette);material.SetFloat("_Smoothness",name=="VolcanoLava"?0.6f:0.05f);
            if(name=="VolcanoLava"){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",new Color(3f,0.45f,0.025f));}
            EditorUtility.SetDirty(material);
        }
        BuildPool();BuildVolcano(model);
        var effect=Asset<VolcanoEffect>(Root+"/VolcanoEffect.asset");
        Ref(effect,"volcanoPrefab",AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Volcano.prefab"));
        Ref(effect,"lavaPoolPrefab",AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/LavaPool.prefab"));
        var major=AssetDatabase.LoadAssetAtPath<GameplayTag>("Assets/Game/GameplayTags/Content/MajorEvent.asset");
        var definition=Asset<GameEventDefinition>(Root+"/VolcanoEvent.asset");
        definition.EditorConfigure("event.volcano","Извержение вулкана",0.65f,180f,60f,new[]{major},Array.Empty<GameEventCondition>(),new GameEventEffect[]{effect});
        Ref(definition,"exclusiveGroup",major);EditorUtility.SetDirty(definition);
        var slow=AssetDatabase.LoadAssetAtPath<GameEventDefinition>("Assets/Game/GameEvents/Content/SlowTimeEvent.asset");Ref(slow,"exclusiveGroup",major);
        var slowEffect=AssetDatabase.LoadAssetAtPath<SlowTimeEffect>("Assets/Game/GameEvents/Content/SlowTimeEffect.asset");EditorUtility.SetDirty(slowEffect);
        var catalog=AssetDatabase.LoadAssetAtPath<GameEventCatalog>("Assets/Game/GameEvents/Content/MainGameEventCatalog.asset");
        catalog.EditorConfigure(catalog.Events.Where(e=>e!=definition).Concat(new[]{definition}).ToArray(),catalog.MinAttemptDelay,catalog.MaxAttemptDelay);EditorUtility.SetDirty(catalog);
        var existing=Object.FindAnyObjectByType<VolcanoEventScene>();
        if(existing!=null)throw new Exception("Volcano layout already exists; inspect before rebuilding.");
        var world=new GameObject("World Events");var layout=world.AddComponent<VolcanoEventScene>();
        var anchor=new GameObject("Volcano Horizon").transform;anchor.SetParent(world.transform);anchor.position=new Vector3(10f,0f,-160f);Ref(layout,"volcanoAnchor",anchor);
        var floor=GameObject.Find("World/POINT/PVZ_Building/Interior/Building/Floor").GetComponent<Collider>();Refs(layout,"floorSurfaces",floor);
        var poolRoot=new GameObject("Lava Locations").transform;poolRoot.SetParent(world.transform);
        var points=new[]{new Vector3(-20,1,-30),new Vector3(-28,1,-25),new Vector3(-16,1,-34),new Vector3(-24,1,-40),new Vector3(-9,1,-30),new Vector3(-7,1,-36),new Vector3(-29,1,-44),new Vector3(-18,1,-44)};
        var markers=new Transform[points.Length];
        for(int i=0;i<points.Length;i++)
        {
            var point=points[i];if(NavMesh.SamplePosition(point,out var nav,2f,NavMesh.AllAreas))point=nav.position;
            var marker=new GameObject("Lava "+(i+1).ToString("00")).transform;marker.SetParent(poolRoot);marker.position=point;markers[i]=marker;
        }
        Refs(layout,"lavaLocations",markers.Cast<Object>().ToArray());Ref(Object.FindAnyObjectByType<GameLifetimeScope>(),"volcanoEventScene",layout);
        foreach(var camera in Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
            if(camera.GetComponent<CinemachineImpulseListener>()==null)camera.gameObject.AddComponent<CinemachineImpulseListener>();
        EditorUtility.SetDirty(effect);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Failed to save Store.");
        return new{success=true,scene=scene.path,model=Root+"/Art/Volcano.fbx",anchor=anchor.position.ToString(),pools=markers.Select(m=>m.position.ToString()).ToArray(),duration=definition.ActiveDurationSeconds,damage=effect.DamagePerSecond};
    }
    static void BuildVolcano(GameObject model)
    {
        var root=new GameObject("Volcano");
        try
        {
            var view=root.AddComponent<VolcanoEventView>();
            var visuals=new GameObject("Visuals").transform;visuals.SetParent(root.transform,false);Ref(view,"model",visuals);
            var mesh=(GameObject)PrefabUtility.InstantiatePrefab(model,visuals);mesh.transform.localPosition=Vector3.zero;mesh.transform.localRotation=Quaternion.identity;mesh.transform.localScale=Vector3.one*9f;
            var renderer=mesh.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterials=new[]{"VolcanoBasalt","VolcanoCrater","VolcanoLava"}.Select(n=>AssetDatabase.LoadAssetAtPath<Material>(Root+"/Art/"+n+".mat")).ToArray();
            var vfx=new[]{"VolcanoSmoke","VolcanoAsh","VolcanoLavaChunks","VolcanoSparks"}.Select(n=>Vfx(visuals,n,new Vector3(0,50.6f,0))).ToArray();Refs(view,"eruptionEffects",vfx.Cast<Object>().ToArray());
            Ref(view,"lava",root.AddComponent<LavaField>());
            var impulse=root.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseType=CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulse.ImpulseDefinition.ImpulseDuration=1.5f;impulse.ImpulseDefinition.ImpulseShape=CinemachineImpulseDefinition.ImpulseShapes.Rumble;
            impulse.ImpulseDefinition.ImpulseChannel=1;Ref(view,"arrivalImpulse",impulse);
            PrefabUtility.SaveAsPrefabAsset(root,Root+"/Volcano.prefab");
        }
        finally{Object.DestroyImmediate(root);}
    }
    static void BuildPool()
    {
        var root=new GameObject("LavaPool");
        try
        {
            var view=root.AddComponent<LavaPoolView>();var surface=Vfx(root.transform,"LavaSurface",Vector3.zero);var steam=Vfx(root.transform,"LavaSteam",Vector3.up*0.05f);
            Refs(view,"effects",surface,steam);PrefabUtility.SaveAsPrefabAsset(root,Root+"/LavaPool.prefab");
        }
        finally{Object.DestroyImmediate(root);}
    }
    static VisualEffect Vfx(Transform parent,string name,Vector3 position)
    {
        var owner=new GameObject(name);owner.transform.SetParent(parent,false);owner.transform.localPosition=position;
        var effect=owner.AddComponent<VisualEffect>();effect.visualEffectAsset=AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(Root+"/VFX/"+name+".vfx");return effect;
    }
    static T Asset<T>(string path) where T:ScriptableObject
    {var value=AssetDatabase.LoadAssetAtPath<T>(path);if(value!=null)return value;value=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(value,path);return value;}
    static void Ref(Object owner,string field,Object value){var serialized=new SerializedObject(owner);serialized.FindProperty(field).objectReferenceValue=value;serialized.ApplyModifiedPropertiesWithoutUndo();}
    static void Refs(Object owner,string field,params Object[] values)
    {var serialized=new SerializedObject(owner);var property=serialized.FindProperty(field);property.arraySize=values.Length;for(int i=0;i<values.Length;i++)property.GetArrayElementAtIndex(i).objectReferenceValue=values[i];serialized.ApplyModifiedPropertiesWithoutUndo();}
}
