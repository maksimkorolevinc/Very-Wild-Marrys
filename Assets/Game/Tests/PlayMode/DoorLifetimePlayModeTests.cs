#if UNITY_EDITOR
using System.Collections;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class DoorLifetimePlayModeTests
{
    [UnityTest]
    public IEnumerator DisablingAutomaticDoorDoesNotRecreateTweenManager()
    {
        var root = CreateDoor(out var door, out var view, out var trigger);
        try
        {
            Assert.IsTrue(door.RequestOpen(trigger, true));
            yield return new WaitForSeconds(0.6f);
            // Scene teardown can destroy DOTween before the door's OnDisable.
            DOTween.Clear(true);
            yield return null;
            Assert.IsNull(GameObject.Find("[DOTween]"));
            trigger.enabled = false;
            Assert.IsNull(GameObject.Find("[DOTween]"), "OnDisable recreated the tween manager during scene teardown");
            Assert.IsFalse(door.IsOpen);
            Assert.IsFalse(view.IsMoving);
            Assert.Less(Quaternion.Angle(Quaternion.identity, root.transform.localRotation), 0.01f);
        }
        finally { Object.Destroy(root); }
    }

    [UnityTest]
    public IEnumerator DisablingAutomaticDoorDuringClosingAppliesClosedPose()
    {
        var root = CreateDoor(out var door, out var view, out var trigger);
        try
        {
            Assert.IsTrue(door.RequestOpen(trigger, true));
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(door.RequestOpen(trigger, false));
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(view.IsMoving);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, root.transform.localRotation), 0.01f);
            trigger.enabled = false;
            Assert.IsFalse(view.IsMoving);
            Assert.Less(Quaternion.Angle(Quaternion.identity, root.transform.localRotation), 0.01f);
        }
        finally { Object.Destroy(root); }
    }

    private static GameObject CreateDoor(out Door door, out DoorView view, out CustomerDoor trigger)
    {
        var root = new GameObject("Automatic door teardown");
        root.SetActive(false);
        var motion = root.AddComponent<RotationDoorMotion>();
        view = root.AddComponent<DoorView>();
        door = root.AddComponent<Door>();
        trigger = root.AddComponent<CustomerDoor>();
        Assign(view, "motion", motion);
        Assign(door, "view", view);
        Assign(trigger, "door", door);
        root.SetActive(true);
        return root;
    }

    private static void Assign(Object owner, string field, Object value)
    {
        var data = new SerializedObject(owner);
        data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
