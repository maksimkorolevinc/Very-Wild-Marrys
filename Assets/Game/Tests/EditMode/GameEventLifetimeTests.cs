using System;
using System.Collections.Generic;
using Core;
using GameEvents;
using GameplayTags;
using Infrastructure.Unity;
using NUnit.Framework;
using UnityEngine;

public sealed class GameEventLifetimeTests
{
    private sealed class Clock : IRealTimeClock {public float Time {get;set;} public float DeltaTime{get;set;}}
    private sealed class Random : IRandomSource
    {public float Value01()=>0;public int Range(int a,int b)=>a;public float Range(float a,float b)=>a;}
    private sealed class Run : IGameEventEffectRun
    {
        public bool IsComplete{get;private set;} public bool Paused;public int Disposals,Completes;public float Elapsed;
        public void Tick(float dt){if(!Paused)Elapsed+=dt;if(Completes>0 && Elapsed>=3f)IsComplete=true;}
        public void SetPaused(bool p)=>Paused=p;
        public void Complete()=>Completes++;
        public void Dispose(){Disposals++;IsComplete=true;}
    }
    private sealed class Handler : GameEventEffectHandler<LifetimeTestEffect>
    {
        public readonly List<Run> Runs=new();public bool Reject;
        protected override IGameEventEffectRun Start(LifetimeTestEffect effect,float duration)
        {if(Reject)return null;var run=new Run();Runs.Add(run);return run;}
    }
    private readonly List<UnityEngine.Object> content=new();
    private T Asset<T>() where T:ScriptableObject {var item=ScriptableObject.CreateInstance<T>();content.Add(item);return item;}
    private GameEventDefinition Definition(GameEventEffect[] effects,GameplayTag group=null)
    {
        var definition=Asset<GameEventDefinition>();definition.EditorConfigure(Guid.NewGuid().ToString(),"Probe",1,10,2,Array.Empty<GameplayTag>(),Array.Empty<GameEventCondition>(),effects);
        if(group!=null){var data=new UnityEditor.SerializedObject(definition);data.FindProperty("exclusiveGroup").objectReferenceValue=group;data.ApplyModifiedPropertiesWithoutUndo();}
        return definition;
    }
    private GameEventDirector Director(Handler handler,Clock clock,out GameEventRuntimeRegistry registry)
    {
        registry=new GameEventRuntimeRegistry();var catalog=Asset<GameEventCatalog>();catalog.EditorConfigure(Array.Empty<GameEventDefinition>());
        var director=new GameEventDirector(catalog,new GameEventConditionDispatcher(Array.Empty<IGameEventConditionEvaluator>()),
            new GameEventEffectDispatcher(new IGameEventEffectHandler[]{handler}),registry,new Random(),clock,NullGameLogger.Instance);
        director.Start();director.SetAutomaticEnabled(false);return director;
    }
    [TearDown]public void Cleanup(){foreach(var item in content)UnityEngine.Object.DestroyImmediate(item);content.Clear();Time.timeScale=1f;}

    [Test]public void MissingHandlerRollsBackAcceptedEffectsWithoutStartingCooldownOrTags()
    {
        var handler=new Handler();var clock=new Clock();using var director=Director(handler,clock,out var registry);
        var definition=Definition(new GameEventEffect[]{Asset<LifetimeTestEffect>(),Asset<SlowTimeEffect>()});
        Assert.IsFalse(director.ForceStart(definition));Assert.AreEqual(1,handler.Runs[0].Disposals);
        Assert.IsFalse(registry.IsActive(definition,0));Assert.AreEqual(0f,registry.GetCooldownRemaining(definition,0));Assert.IsNull(director.LastStartedEvent);
    }
    [Test]public void PauseFreezesActualRunAndItsReadModelAndCompletionOwnsTheOutro()
    {
        var handler=new Handler();var clock=new Clock();using var director=Director(handler,clock,out var registry);
        var definition=Definition(new GameEventEffect[]{Asset<LifetimeTestEffect>()});Assert.IsTrue(director.ForceStart(definition));
        clock.Time=1;clock.DeltaTime=1;director.Tick();Assert.AreEqual(1f,registry.GetActiveEvents(clock.Time)[0].RemainingRealSeconds);
        director.Pause();clock.Time=31;clock.DeltaTime=30;director.Tick();Assert.AreEqual(1f,handler.Runs[0].Elapsed);Assert.IsTrue(handler.Runs[0].Paused);
        director.Resume();clock.DeltaTime=1;clock.Time=32;director.Tick();Assert.IsTrue(registry.IsActive(definition,32));Assert.AreEqual(1,handler.Runs[0].Completes);
        clock.Time=33;director.Tick();Assert.IsFalse(registry.IsActive(definition,33));Assert.AreEqual(1,handler.Runs[0].Disposals);
    }
    [Test]public void ExclusivityAppliesToManualTriggersAndReleasesOnStop()
    {
        var handler=new Handler();var clock=new Clock();using var director=Director(handler,clock,out var registry);var group=Asset<GameplayTag>();
        var a=Definition(new GameEventEffect[]{Asset<LifetimeTestEffect>()},group);var b=Definition(new GameEventEffect[]{Asset<LifetimeTestEffect>()},group);
        Assert.IsTrue(director.ForceStart(a));Assert.IsFalse(director.ForceStart(b,true));Assert.IsFalse(director.ForceStart(a,true));
        director.Stop();Assert.IsEmpty(registry.GetActiveEvents(0));director.Start();Assert.IsTrue(director.ForceStart(b));
    }
    [Test]public void AnExternallyCompletedEffectReleasesItsEventBeforeTheDeadline()
    {
        var handler=new Handler();var clock=new Clock();using var director=Director(handler,clock,out var registry);
        var definition=Definition(new GameEventEffect[]{Asset<LifetimeTestEffect>()});director.ForceStart(definition);handler.Runs[0].Dispose();director.Tick();
        Assert.IsFalse(registry.IsActive(definition,0));
    }
    [Test]public void RejectedHandlerDoesNotProduceAnActiveEvent()
    {
        var handler=new Handler{Reject=true};var clock=new Clock();using var director=Director(handler,clock,out var registry);
        Assert.IsFalse(director.ForceStart(Definition(new GameEventEffect[]{Asset<LifetimeTestEffect>()})));Assert.IsEmpty(registry.GetActiveEvents(0));
    }
    [Test]public void TimeScaleLeasesSurvivePauseAndDoNotReleaseAnotherOwnersScale()
    {
        var service=new UnityTimeScaleService(NullGameLogger.Instance);using var a=service.Acquire(0.5f,10);using var b=service.Acquire(0.25f,2);
        Assert.AreEqual(0.25f,Time.timeScale);service.SetPaused(true);a.SetPaused(true);a.Tick(5);Assert.AreEqual(0f,Time.timeScale);
        Assert.AreEqual(10f,service.RemainingRealSeconds);b.Dispose();service.SetPaused(false);a.SetPaused(false);Assert.AreEqual(0.5f,Time.timeScale);
        a.Tick(10);Assert.AreEqual(1f,Time.timeScale);Assert.IsFalse(service.HasTemporaryOverride);
        service.SetPaused(true);service.Reset();Assert.AreEqual(0f,Time.timeScale,"Resetting an override cannot release the session pause.");service.SetPaused(false);
    }
}
public sealed class LifetimeTestEffect : GameEventEffect { }
