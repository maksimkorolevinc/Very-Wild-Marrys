using System;
using System.Linq;
using System.Reflection;
using Actors;
using Core;
using GameFlow;
using Infrastructure.Unity;
using Orders;
using UnityEditor;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;
public static class InspectCustomerLifecycle
{
    public static object Run()
    {
        var services = Object.FindAnyObjectByType<GameLifetimeScope>().Container;
        var session = services.Resolve<GameSessionController>(); session.StartGame();
        var features = (System.Collections.Generic.IReadOnlyList<IGameSessionFeature>)typeof(GameSessionController)
            .GetField("_features", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
        var spawner = services.Resolve<UnityEncounterSpawner>();
        var orders = services.Resolve<OrderRepository>(); orders.AddCreated(890); orders.Register(890);
        var actor = spawner.DebugSpawnActorAt(AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset"),
            Object.FindAnyObjectByType<DeskQueueLayout>().GetPositionForQueueIndex(2), Quaternion.identity);
        var group = typeof(UnityEncounterSpawner).GetField("actors", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(spawner);
        int before = (int)group.GetType().GetProperty("Count").GetValue(group);
        session.PauseGame();
        bool paused = (bool)typeof(ActorBrain).GetField("simulationPaused", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(actor.GetComponent<OrderCustomerBrain>());
        session.ReturnToMainMenu();
        return new { features = features.Select(f => f.GetType().Name).ToArray(), spawnerIncluded = features.Contains(spawner), before,
            paused, stopped = !actor.gameObject.activeInHierarchy, state = session.State.ToString() };
    }
}
