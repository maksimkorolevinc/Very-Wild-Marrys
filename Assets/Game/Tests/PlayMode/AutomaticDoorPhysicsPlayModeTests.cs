#if UNITY_EDITOR
using System.Collections;
using Actors;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class AutomaticDoorPhysicsPlayModeTests
{
    [UnityTest]
    public IEnumerator MultipleCustomersAndCollidersKeepOneStableOpenRequest()
    {
        var root = CreateDoor(out var door, out var view);
        var sensor = CreateSensor(root.transform, door, Vector3.zero);
        var first = CreateCustomer(root.transform.position + Vector3.left * 5f);
        var second = CreateCustomer(root.transform.position + Vector3.right * 5f);
        try
        {
            Move(first, root.transform.position + Vector3.left * 0.5f);
            Move(second, root.transform.position + Vector3.right * 0.5f);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.IsTrue(door.IsOpen);
            yield return new WaitForSeconds(0.8f);
            Assert.IsFalse(view.IsMoving, "Presence must not restart the opening tween every frame.");
            Move(first, root.transform.position + Vector3.left * 5f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(door.IsOpen, "The second customer still occupies the doorway.");
            second.GetComponent<Collider>().enabled = false;
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(door.IsOpen, "A customer's remaining child collider still occupies the sensor.");
            Move(second, root.transform.position + Vector3.right * 5f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.1f);
            Move(second, root.transform.position);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.IsTrue(door.IsOpen, "A boundary re-entry during the grace period must not close and reopen the door.");
            Assert.IsFalse(view.IsMoving);
            Object.Destroy(second);
            yield return new WaitForSeconds(0.45f);
            Assert.IsFalse(door.IsOpen, "Destroying the final customer must release the presence request.");
            float deadline = Time.time + 1f;
            while (view.IsMoving && Time.time < deadline) yield return null;
            Assert.IsFalse(view.IsMoving, "The single closing tween must complete.");
        }
        finally { Object.Destroy(first); Object.Destroy(second); Object.Destroy(root); }
    }

    [UnityTest]
    public IEnumerator DisablingOnePresenceSensorDoesNotCloseAnotherSensorsDoor()
    {
        var root = CreateDoor(out var door, out _);
        var firstSensor = CreateSensor(root.transform, door, Vector3.left * 2f);
        CreateSensor(root.transform, door, Vector3.right * 2f);
        var first = CreateCustomer(root.transform.position + Vector3.left * 2f);
        var second = CreateCustomer(root.transform.position + Vector3.right * 2f);
        try
        {
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.IsTrue(door.IsOpen);
            firstSensor.enabled = false;
            Assert.IsTrue(door.IsOpen, "Each sensor releases only its own presence request.");
            Object.Destroy(second);
            yield return new WaitForSeconds(0.8f);
            Assert.IsFalse(door.IsOpen);
        }
        finally { Object.Destroy(first); Object.Destroy(second); Object.Destroy(root); }
    }

    private static GameObject CreateDoor(out Door door, out DoorView view)
    {
        var root = new GameObject("Presence regression door"); root.SetActive(false);
        root.transform.position = new Vector3(600f, 4f, 600f);
        var leaf = new GameObject("Moving leaf"); leaf.transform.SetParent(root.transform, false);
        var motion = leaf.AddComponent<RotationDoorMotion>();
        view = root.AddComponent<DoorView>(); Assign(view, "motion", motion);
        door = root.AddComponent<Door>(); Assign(door, "view", view);
        root.SetActive(true); return root;
    }
    private static CustomerDoor CreateSensor(Transform parent, Door door, Vector3 offset)
    {
        var node = new GameObject("Stationary presence"); node.SetActive(false);
        node.transform.SetParent(parent, false); node.transform.localPosition = offset;
        var volume = node.AddComponent<BoxCollider>(); volume.isTrigger = true; volume.size = Vector3.one * 3f;
        var sensor = node.AddComponent<CustomerDoor>(); Assign(sensor, "door", door);
        node.SetActive(true); return sensor;
    }
    private static GameObject CreateCustomer(Vector3 position)
    {
        var actor = new GameObject("Customer with two colliders"); actor.transform.position = position;
        actor.AddComponent<ActorRoot>(); actor.AddComponent<SphereCollider>().radius = 0.2f;
        var body = actor.AddComponent<Rigidbody>(); body.isKinematic = true;
        var child = new GameObject("Second collider"); child.transform.SetParent(actor.transform, false);
        child.transform.localPosition = Vector3.up * 0.5f; child.AddComponent<SphereCollider>().radius = 0.2f;
        Physics.SyncTransforms(); return actor;
    }
    private static void Move(GameObject actor, Vector3 position) { actor.transform.position = position; Physics.SyncTransforms(); }
    private static void Assign(Object owner, string field, Object value)
    {
        var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
