using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using GameEvents;
using Infrastructure.Unity.GameEvents;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;
using Object=UnityEngine.Object;

public static class VerifyVolcanoContent
{
    const string Root="Assets/Game/GameEvents/Content/Volcano";
    public static object Run()
    {
        if(Application.isPlaying)throw new Exception("Edit Mode required.");
        var errors=new System.Collections.Generic.List<string>();var layout=Object.FindAnyObjectByType<VolcanoEventScene>();
        var definition=AssetDatabase.LoadAssetAtPath<GameEventDefinition>(Root+"/VolcanoEvent.asset");var effect=definition.Effects[0] as VolcanoEffect;
        var scope=Object.FindAnyObjectByType<GameLifetimeScope>();var scene=SceneManager.GetActiveScene();
        if(scene.isDirty || scene.path!="Assets/Game/Scenes/Game/Store.unity")errors.Add("Expected saved Store.");
        if(new SerializedObject(scope).FindProperty("volcanoEventScene").objectReferenceValue!=layout)errors.Add("Missing scope reference.");
        if(definition.ActiveDurationSeconds!=60 || effect.MaximumPools!=8 || effect.DamagePerSecond!=10)errors.Add("Unexpected event defaults.");
        var slow=AssetDatabase.LoadAssetAtPath<GameEventDefinition>("Assets/Game/GameEvents/Content/SlowTimeEvent.asset");
        if(definition.ExclusiveGroup==null || definition.ExclusiveGroup!=slow.ExclusiveGroup)errors.Add("Major event exclusivity not authored.");
        if(layout==null || layout.VolcanoAnchor==null || Vector3.Distance(layout.VolcanoAnchor.position,new Vector3(-18,1,-32))<80)errors.Add("Volcano too close to the store.");
        if(layout.LavaLocations.Length!=8 || layout.FloorSurfaces.Length==0)errors.Add("Missing lava placement data.");
        var graphs=AssetDatabase.FindAssets("t:VisualEffectAsset",new[]{Root+"/VFX"}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        if(graphs.Length!=6)errors.Add("Expected six native VFX graphs.");
        foreach(var graph in graphs)
        {
            var subAssets=AssetDatabase.LoadAllAssetsAtPath(graph);
            if(!subAssets.Any(a=>a is ComputeShader) || !subAssets.Any(a=>a is Shader))errors.Add("Graph not compiled: "+graph);
        }
        var renderer=effect.VolcanoPrefab.GetComponentsInChildren<MeshRenderer>(true).Single();var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
        if(mesh.subMeshCount!=3 || renderer.sharedMaterials.Any(m=>m==null || m.shader.name.Contains("Error")))errors.Add("Model material surfaces invalid.");
        if(renderer.bounds.size.y<120f || renderer.bounds.size.x<250f)errors.Add("Imported model scale/axis conversion was lost.");
        var lavaRenderer=effect.LavaPoolPrefab.GetComponentInChildren<MeshRenderer>();
        if(lavaRenderer==null || lavaRenderer.sharedMaterial.shader.name!="Very Wild Berries/Toon Lava")errors.Add("Lava must be a solid mesh with the toon shader.");
        if(effect.VolcanoPrefab.GetComponentsInChildren<VisualEffect>(true).Length!=4 || effect.LavaPoolPrefab.GetComponentsInChildren<VisualEffect>(true).Length!=2)errors.Add("Incorrect VFX prefab setup.");
        var volume=Object.FindObjectsByType<Volume>().Single(v=>v.priority==0);var profilePath=AssetDatabase.GetAssetPath(volume.sharedProfile);
        return new {success=errors.Count==0,errors,scene=scene.path,anchor=layout.VolcanoAnchor.position.ToString(),graphs,
            modelVertices=mesh.vertexCount,subMeshes=mesh.subMeshCount,baselineProfile=profilePath,baselineProfileGuid=AssetDatabase.AssetPathToGUID(profilePath)};
    }
}
