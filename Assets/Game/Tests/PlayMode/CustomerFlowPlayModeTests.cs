#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Actors;
using Infrastructure.Unity;
using NUnit.Framework;
using Orders;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

public sealed class CustomerFlowPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator AutomaticDoorSensorsStayOutsideTheMovingLeaf()
    {
        foreach (var sensor in Object.FindObjectsByType<CustomerDoor>())
        {
            var door = Reference<Door>(sensor, "door") ?? sensor.GetComponentInParent<Door>();
            var motion = Reference<DoorMotion>(Reference<DoorView>(door, "view"), "motion");
            var hinge = Reference<Transform>(motion, "hinge") ?? motion.transform;
            Assert.IsFalse(sensor.transform.IsChildOf(hinge), sensor.name + ": opening the leaf must not move its presence volume.");
            Assert.NotNull(sensor.GetComponent<Rigidbody>(), "A trigger interacting with NavMesh-only customers needs its own kinematic body.");
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator SpawningACustomerDoesNotReserveAQueuePlace()
    {
        var orders = scope.Container.Resolve<OrderRepository>();
        orders.AddCreated(810); orders.Register(810);
        var layout = Object.FindAnyObjectByType<DeskQueueLayout>();
        var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset");
        var actor = Object.FindAnyObjectByType<UnityEncounterSpawner>().DebugSpawnActorAt(definition,
            layout.GetPositionForQueueIndex(4), Quaternion.identity);
        Assert.NotNull(actor);
        yield return null;
        Assert.IsFalse(actor.GetComponent<NavigationMotor>().HasReachedDestination);
        Assert.AreEqual(0, scope.Container.Resolve<DeskService>().Count, "A place is occupied on arrival, not on spawn.");
    }

    [UnityTest]
    public IEnumerator TheNearerCustomerOccupiesTheQueueBeforeAnEarlierSpawn()
    {
        var orders = scope.Container.Resolve<OrderRepository>();
        orders.AddCreated(812); orders.Register(812); orders.AddCreated(813); orders.Register(813);
        var layout = Object.FindAnyObjectByType<DeskQueueLayout>();
        var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset");
        var spawner = scope.Container.Resolve<UnityEncounterSpawner>();
        var first = spawner.DebugSpawnActorAt(definition, layout.GetPositionForQueueIndex(4), Quaternion.identity);
        yield return null;
        first.GetComponent<NavigationMotor>().SetSpeed(0.2f);
        var second = spawner.DebugSpawnActorAt(definition, layout.GetPositionForQueueIndex(1), Quaternion.identity);
        var desk = scope.Container.Resolve<DeskService>();
        float deadline = Time.realtimeSinceStartup + 12f;
        while (desk.Current == null && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.NotNull(desk.Current);
        Assert.AreEqual(second.RuntimeId, desk.Current.ActorRuntimeId, "Creation order must not reserve an earlier queue place.");
        Assert.IsFalse(first.GetComponent<OrderCustomerBrain>().IsCurrentDeskCustomer);
    }

    [UnityTest]
    public IEnumerator AuthoredPresenceVolumeRespondsToAnOrdinaryCustomerWithoutARigidbody()
    {
        var sensor = Object.FindObjectsByType<CustomerDoor>().First(s => s.name.StartsWith("Door_1 Presence"));
        var door = Reference<Door>(sensor, "door");
        var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset");
        var center = sensor.GetComponent<Collider>().bounds.center;
        var actor = scope.Container.Resolve<UnityEncounterSpawner>().DebugSpawnActorAt(definition, center + Vector3.left * 7f, Quaternion.identity);
        actor.GetComponent<OrderCustomerBrain>().enabled = false;
        actor.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
        Assert.IsNull(actor.GetComponent<Rigidbody>(), "This test exercises the ordinary NavMesh prefab, not a synthetic dynamic collider.");
        var capsule = actor.GetComponent<CapsuleCollider>();
        actor.transform.position = center - actor.transform.TransformVector(capsule.center); Physics.SyncTransforms();
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        Assert.IsTrue(door.IsOpen);
        yield return new WaitForSeconds(0.9f);
        Assert.IsFalse(Reference<DoorView>(door, "view").IsMoving);
        actor.transform.position += Vector3.left * 10f; Physics.SyncTransforms();
        yield return new WaitForSeconds(0.9f);
        Assert.IsFalse(door.IsOpen);
    }
}
#endif
