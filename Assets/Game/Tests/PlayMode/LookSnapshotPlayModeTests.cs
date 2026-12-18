#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using Interaction;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class LookSnapshotPlayModeTests
{
    [UnityTest]
    public IEnumerator DestroyedLookTargetCannotBeInteractedWithOrScanned()
    {
        var camera = new GameObject("Look snapshot camera");
        camera.transform.position = new Vector3(500f, 50f, 500f);
        var detector = camera.AddComponent<PlayerLookDetector>();
        detector.enabled = false;
        var interactor = camera.AddComponent<PlayerInteract>();
        interactor.enabled = false;
        var data = new SerializedObject(interactor);
        data.FindProperty("lookDetector").objectReferenceValue = detector;
        data.ApplyModifiedPropertiesWithoutUndo();
        var scanner = camera.AddComponent<ScanUseStrategy>();
        scanner.Construct(detector);
        var target = new GameObject("Temporary interaction target");
        target.transform.position = camera.transform.position + Vector3.forward * 2f;
        target.AddComponent<BoxCollider>();
        target.AddComponent<LookSnapshotInteractionTarget>();
        try
        {
            Physics.SyncTransforms();
            Invoke(detector, "Update");
            Assert.IsTrue(detector.CurrentHit.HasValue);
            Assert.IsTrue(detector.IsLookingAtInteractable);
            // A pickup/despawn may remove the collider before another reader updates.
            Object.DestroyImmediate(target);
            Assert.DoesNotThrow(() => Invoke(interactor, "Update"));
            Assert.DoesNotThrow(() => Invoke(interactor, "OnInteract"));
            Assert.DoesNotThrow(scanner.UsePressed);
            Assert.IsFalse(detector.CurrentHit.HasValue);
            Assert.IsFalse(detector.IsLookingAtAnything);
            Assert.IsNull(detector.CurrentInteractionTarget);
            yield return null;
        }
        finally
        {
            if (target != null) Object.Destroy(target);
            Object.Destroy(camera);
        }
    }

    private static void Invoke(object owner, string method) =>
        owner.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);
}

public sealed class LookSnapshotInteractionTarget : MonoBehaviour, IInteractionTarget
{
    public bool CanInteract => true;
    public InteractionAction Action => InteractionAction.Interact;
    public bool TryInteract() => true;
}
#endif
