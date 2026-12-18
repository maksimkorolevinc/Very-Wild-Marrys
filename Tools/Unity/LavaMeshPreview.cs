using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class LavaMeshPreview
{
    public static object Run()=>Capture(false,false);
    public static object ReferenceMaterial()=>Capture(true,false);
    public static object Presentation()=>Capture(false,true);
    static object Capture(bool referenceMaterial,bool presentation)
    {
        if(Application.isPlaying)throw new Exception("Preview does not change Play Mode; run outside Play.");
        var root=new GameObject("Lava mesh preview"){hideFlags=HideFlags.HideAndDontSave};root.transform.position=new Vector3(500,0,500);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/GameEvents/Content/Volcano/LavaPool.prefab");
        var instance=Object.Instantiate(prefab,root.transform);instance.transform.localPosition=Vector3.zero;
        foreach(var effect in instance.GetComponentsInChildren<UnityEngine.VFX.VisualEffect>())effect.enabled=false;
        foreach(var light in instance.GetComponentsInChildren<Light>())light.enabled=presentation;
        Material reference=null;
        if(referenceMaterial){reference=new Material(Shader.Find("Universal Render Pipeline/Unlit"));reference.SetColor("_BaseColor",new Color(1f,0.14f,0.012f));instance.GetComponentInChildren<MeshRenderer>().sharedMaterial=reference;}
        var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.transform.SetParent(root.transform,false);floor.transform.localPosition=Vector3.down*0.005f;
        var floorMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));floorMaterial.color=new Color(0.09f,0.1f,0.12f);floor.GetComponent<Renderer>().sharedMaterial=floorMaterial;
        var cameraObject=new GameObject("Preview camera");cameraObject.transform.SetParent(root.transform,false);var camera=cameraObject.AddComponent<Camera>();
        cameraObject.transform.localPosition=new Vector3(0,1.65f,-2.7f);cameraObject.transform.LookAt(root.transform.position);camera.fieldOfView=50;camera.aspect=16f/9f;camera.farClipPlane=30;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=presentation;
        var volumeObject=new GameObject("Local preview bloom");volumeObject.transform.SetParent(root.transform,false);var collider=volumeObject.AddComponent<BoxCollider>();collider.isTrigger=true;collider.size=Vector3.one*20;
        var profile=ScriptableObject.CreateInstance<VolumeProfile>();var bloom=profile.Add<Bloom>(true);bloom.intensity.Override(1.25f);bloom.threshold.Override(0.85f);
        profile.Add<DepthOfField>(true).mode.Override(DepthOfFieldMode.Off);profile.Add<MotionBlur>(true).intensity.Override(0);
        var volume=volumeObject.AddComponent<Volume>();volume.isGlobal=false;volume.priority=100;volume.sharedProfile=profile;
        var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGBHalf);var previous=RenderTexture.active;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
        try
        {
            for(int frame=0;frame<8;frame++)RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
            File.WriteAllBytes("Docs/Verification/Volcano/"+(presentation?"Lava-Mesh-Glow.png":"Lava-Mesh-Preview.png"),image.EncodeToPNG());
            int samples=0,visible=0;
            for(int x=-4;x<=4;x++)for(int z=-4;z<=4;z++)
            {
                var offset=new Vector3(x*0.18f,0.045f,z*0.18f);if(new Vector2(offset.x,offset.z).sqrMagnitude>0.65f)continue;
                var screen=camera.WorldToViewportPoint(root.transform.position+offset);var pixel=image.GetPixel((int)(screen.x*1600),(int)(screen.y*900));samples++;
                if(pixel.r>0.12f && pixel.r>pixel.b*2f && pixel.g>0.002f)visible++;
            }
            return new{success=visible>samples*0.8f,mesh=instance.GetComponentInChildren<MeshFilter>().sharedMesh.name,samples,visible};
        }
        finally
        {
            RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);Object.DestroyImmediate(root);Object.DestroyImmediate(floorMaterial);if(reference!=null)Object.DestroyImmediate(reference);
            foreach(var component in profile.components)Object.DestroyImmediate(component);Object.DestroyImmediate(profile);
        }
    }
}
