#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using GameEvents;
using Infrastructure.Unity;
using Infrastructure.Unity.GameEvents;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.VFX;
using VContainer;
using Object=UnityEngine.Object;

public sealed class VolcanoPlayModeTests : StorePlayModeFixture
{
    const string DefinitionPath="Assets/Game/GameEvents/Content/Volcano/VolcanoEvent.asset";
    [UnityTest]
    public IEnumerator ArrivalMovesTheActiveCinemachineCameraThenStops()
    {
        yield return new WaitForSecondsRealtime(3f);
        var brain=Camera.main.GetComponent<CinemachineBrain>();Assert.NotNull(brain);
        Assert.IsTrue(scope.Container.Resolve<GameEventDirector>().ForceStart(AssetDatabase.LoadAssetAtPath<GameEventDefinition>(DefinitionPath)));
        float peak=0f,end=Time.unscaledTime+1.55f;string camera="";
        while(Time.unscaledTime<end)
        {
            if(brain.ActiveVirtualCamera!=null){camera=brain.ActiveVirtualCamera.Name;peak=Mathf.Max(peak,brain.ActiveVirtualCamera.State.PositionCorrection.magnitude);}
            yield return null;
        }
        string directory=Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY");
        if(!string.IsNullOrEmpty(directory))File.WriteAllText(Path.Combine(directory,"ArrivalShake.json"),JsonUtility.ToJson(new ShakeEvidence{camera=camera,peak=peak},true));
        Assert.Greater(peak,0.3f,"The active camera must receive a visibly noticeable arrival impulse.");
        yield return new WaitForSecondsRealtime(1.5f);
        Vector3 position;Quaternion rotation;
        Assert.IsFalse(CinemachineImpulseManager.Instance.GetImpulseAt(Camera.main.transform.position,false,32768,out position,out rotation),"Arrival shaking must end during the event.");
        var view=Object.FindAnyObjectByType<VolcanoEventView>();
        Assert.Greater(view.GetComponentInChildren<MeshRenderer>().bounds.size.y,120f);
        Aim(new Vector3(36,5.5f,-25),view.transform.position+Vector3.up*90f);
        yield return new WaitForSecondsRealtime(0.5f);yield return Capture("Volcano-Skyline");
    }
    [Serializable]private sealed class ShakeEvidence {public string camera;public float peak;}
    [UnityTest]
    public IEnumerator DefaultVolcanoCompletesRestoresRenderingAndDamagesEachBoxOncePerInterval()
    {
        var director=scope.Container.Resolve<GameEventDirector>();var registry=scope.Container.Resolve<GameEventRuntimeRegistry>();
        var definition=AssetDatabase.LoadAssetAtPath<GameEventDefinition>(DefinitionPath);
        var original=Object.FindObjectsByType<Volume>().Single(v=>v.sharedProfile!=null && v.priority==0f);
        string profileBefore=JsonUtility.ToJson(original.sharedProfile);var originalId=original.sharedProfile.GetEntityId();
        yield return new WaitForSecondsRealtime(2.5f);
        Assert.IsTrue(director.ForceStart(definition));Assert.IsFalse(director.ForceStart(definition));
        var view=Object.FindAnyObjectByType<VolcanoEventView>();Assert.NotNull(view);Assert.AreEqual(1,view.ArrivalCount);
        Assert.Greater(Vector3.Distance(view.transform.position,Camera.main.transform.position),80f);
        Assert.IsFalse(director.ForceStart(AssetDatabase.LoadAssetAtPath<GameEventDefinition>("Assets/Game/GameEvents/Content/SlowTimeEvent.asset"),true));
        yield return Until(()=>view.Lava.PoolCount>=2,8f);
        Assert.Greater(view.ColorWeight,0.99f);Assert.IsTrue(registry.IsActive(definition,Time.unscaledTime));
        foreach(var fx in view.GetComponentsInChildren<VisualEffect>())Assert.NotNull(fx.visualEffectAsset);
        Aim(new Vector3(36,5.5f,-25),view.transform.position+Vector3.up*90f);yield return new WaitForSecondsRealtime(0.4f);
        yield return Capture("Volcano-Horizon");
        var pools=view.Lava.Pools;var first=pools[0];var second=pools[1];second.transform.position=first.transform.position;
        var shipment=Object.FindAnyObjectByType<UnityOrderBoxSpawner>().DebugSpawnBoxAt(991,first.transform.position+Vector3.up*0.4f,Quaternion.identity,true);
        var body=shipment.GetComponent<Rigidbody>();body.isKinematic=true;shipment.gameObject.AddComponent<SphereCollider>().radius=0.35f;
        Physics.SyncTransforms();yield return null;var health=shipment.GetComponent<BoxHealth>();Assert.NotNull(health);
        float initial=health.CurrentHealth;yield return new WaitForSecondsRealtime(1.05f);
        Assert.AreEqual(10f,initial-health.CurrentHealth,5.01f,"Overlapping pools and extra colliders must not multiply 10 DPS.");
        float elapsed=view.Elapsed,damage=health.CurrentHealth;
        session.PauseGame();yield return new WaitForSecondsRealtime(0.35f);
        Assert.AreEqual(elapsed,view.Elapsed,0.001f);Assert.AreEqual(damage,health.CurrentHealth);Assert.AreEqual(0f,Time.timeScale);
        foreach(var fx in view.GetComponentsInChildren<VisualEffect>())Assert.IsTrue(fx.pause);
        session.ResumeGame();yield return null;Assert.AreEqual(1,view.ArrivalCount);
        Aim(first.transform.position+new Vector3(0,3,-3),first.transform.position);yield return new WaitForSecondsRealtime(0.4f);
        Assert.Greater(first.GetComponentsInChildren<VisualEffect>().Sum(f=>f.aliveParticleCount),0);
        yield return Capture("Lava-Pool");
        Assert.AreEqual(profileBefore,JsonUtility.ToJson(original.sharedProfile));Assert.AreEqual(originalId,original.sharedProfile.GetEntityId());
        yield return Until(()=>view==null,65f);
        Assert.IsFalse(registry.IsActive(definition,Time.unscaledTime));Assert.IsEmpty(Object.FindObjectsByType<LavaPoolView>());
        Assert.AreEqual(profileBefore,JsonUtility.ToJson(original.sharedProfile));Assert.AreEqual(1f,original.weight);
        Assert.IsFalse(Object.FindObjectsByType<Volume>().Any(v=>v.priority==50f && v.weight>0));
        Assert.IsTrue(shipment==null || health.Model.IsDead);yield return Capture("Volcano-After");
    }
    [UnityTest]
    public IEnumerator StopAndDisableCancelTheOwnedWorldWithoutLeavingTagsOrVolumes()
    {
        var director=scope.Container.Resolve<GameEventDirector>();var definition=AssetDatabase.LoadAssetAtPath<GameEventDefinition>(DefinitionPath);
        Assert.IsTrue(director.ForceStart(definition));yield return Until(()=>Object.FindAnyObjectByType<VolcanoEventView>().Lava.PoolCount>0,5f);
        session.PauseGame();session.ReturnToMainMenu();yield return null;
        Assert.IsEmpty(Object.FindObjectsByType<VolcanoEventView>());Assert.IsEmpty(Object.FindObjectsByType<LavaPoolView>());Assert.AreEqual(1f,Time.timeScale);
        Assert.IsEmpty(scope.Container.Resolve<GameEventRuntimeRegistry>().GetActiveEvents(Time.unscaledTime));
        session.StartGame();Assert.IsTrue(director.ForceStart(definition));yield return null;
        var view=Object.FindAnyObjectByType<VolcanoEventView>();Assert.AreEqual(1,view.ArrivalCount);view.gameObject.SetActive(false);
        yield return null;yield return null;
        Assert.IsFalse(scope.Container.Resolve<GameEventRuntimeRegistry>().IsActive(definition,Time.unscaledTime));
        Assert.IsFalse(Object.FindObjectsByType<Volume>().Any(v=>v.priority==50f && v.weight>0));
    }
    static IEnumerator Until(Func<bool> condition,float seconds)
    {float end=Time.unscaledTime+seconds;while(!condition() && Time.unscaledTime<end)yield return null;Assert.IsTrue(condition(),"Timed out waiting for volcano state.");}
    static void Aim(Vector3 position,Vector3 target)
    {
        var camera=Camera.main;var brain=camera.GetComponent<CinemachineBrain>();if(brain!=null)brain.enabled=false;
        var look=Object.FindAnyObjectByType<PlayerLookController>();if(look!=null)look.enabled=false;
        var feel=Object.FindAnyObjectByType<FPCameraFeel>();if(feel!=null)feel.enabled=false;
        foreach(var move in Object.FindObjectsByType<MoveCamera>())move.enabled=false;
        camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
    }
    static IEnumerator Capture(string name)
    {
        string directory=Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY");if(string.IsNullOrWhiteSpace(directory))yield break;
        yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();
        try{Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());}
        finally{Object.Destroy(image);}
    }
}
#endif
