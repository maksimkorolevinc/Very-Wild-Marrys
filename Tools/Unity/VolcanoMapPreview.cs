using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
public static class VolcanoMapPreview
{
    public static object Street()
    {
        if(Application.isPlaying)throw new Exception("Edit Mode required.");
        var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/GameEvents/Content/Volcano/Volcano.prefab");
        var volcano=UnityEngine.Object.Instantiate(prefab);volcano.hideFlags=HideFlags.HideAndDontSave;
        var owner=new GameObject("Volcano street preview"){hideFlags=HideFlags.HideAndDontSave};
        var camera=owner.AddComponent<Camera>();camera.fieldOfView=60;camera.aspect=16f/9f;camera.farClipPlane=1000;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;
        var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
        try
        {
            volcano.transform.position=new Vector3(-220,0,-20);
            foreach(var fx in volcano.GetComponentsInChildren<UnityEngine.VFX.VisualEffect>())fx.transform.localPosition=new Vector3(0,168,0);
            owner.transform.SetPositionAndRotation(new Vector3(36,5.5f,-25),Quaternion.LookRotation(volcano.transform.position+Vector3.up*90-new Vector3(36,5.5f,-25)));
            RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
            File.WriteAllBytes("Docs/Verification/Volcano/Street-Placement.png",image.EncodeToPNG());return new{success=true};
        }
        finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(volcano);UnityEngine.Object.DestroyImmediate(owner);}
    }
    public static object Run()
    {
        if(Application.isPlaying)throw new Exception("Edit Mode required.");
        var owner=new GameObject("Volcano placement preview"){hideFlags=HideFlags.HideAndDontSave};
        var camera=owner.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=155;camera.aspect=1;camera.farClipPlane=800;
        owner.transform.SetPositionAndRotation(new Vector3(0,350,-20),Quaternion.Euler(90,0,0));
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        var target=RenderTexture.GetTemporary(1536,1536,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;
        var image=new Texture2D(1536,1536,TextureFormat.RGB24,false);
        try
        {
            RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,1536,1536),0,0);image.Apply();File.WriteAllBytes("Docs/Verification/Volcano/Map.png",image.EncodeToPNG());
            return new{success=true,centre="(0,-20)",width=310f};
        }
        finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(owner);}
    }
}
