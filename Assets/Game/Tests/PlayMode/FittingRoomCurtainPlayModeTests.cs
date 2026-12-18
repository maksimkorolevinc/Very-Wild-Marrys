#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Actors;
using GamePresentation;
using Interaction;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using VContainer;

public sealed class FittingRoomCurtainPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator FreeCurtainRespondsToFAndPausesDuringTheTween()
    {
        var curtain = Object.FindObjectsByType<FittingRoomCurtain>().OrderBy(c => c.name).First();
        var hit = curtain.GetComponentInChildren<BoxCollider>();
        var fabric = curtain.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Fitting_Curtain");
        var detector = Object.FindAnyObjectByType<PlayerLookDetector>();
        var camera = detector.GetComponent<Camera>();
        camera.GetComponent<CinemachineBrain>().enabled = false;
        foreach (var feel in Object.FindObjectsByType<FPCameraFeel>()) feel.enabled = false;
        foreach (var move in Object.FindObjectsByType<MoveCamera>()) move.enabled = false;
        Object.FindAnyObjectByType<PlayerLookController>().enabled = false;
        var prompt = Reference<VisibilityView>(Object.FindAnyObjectByType<PlayerInteract>(), "promptView");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        UseInputDevice(keyboard);
        try
        {
            float openWidth = fabric.bounds.size.x;
            float anchoredEdge = fabric.bounds.max.x;
            Aim(camera, hit);
            yield return new WaitForSeconds(.35f);
            Assert.AreSame(curtain, detector.CurrentInteractionTarget);
            Assert.AreEqual(InteractionAction.CloseDoor, curtain.Action);
            Assert.Greater(Reference<CanvasGroup>(prompt, "canvasGroup").alpha, .9f);
            PressF(keyboard);
            Assert.IsFalse(curtain.IsOpen);
            yield return new WaitForSeconds(.2f);
            Assert.Greater(fabric.bounds.size.x, openWidth + .05f);
            Assert.Less(fabric.bounds.size.x, 3f, "There must be a visible transition between poses.");
            session.PauseGame();
            float pausedWidth = fabric.bounds.size.x;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.AreEqual(pausedWidth, fabric.bounds.size.x, .001f);
            session.ResumeGame();
            yield return new WaitForSeconds(.7f);
            Assert.Greater(fabric.bounds.size.x, 3.15f);
            Assert.AreEqual(anchoredEdge, fabric.bounds.max.x, .015f);
            Aim(camera, hit);
            yield return new WaitForSeconds(.35f);
            Assert.AreSame(curtain, detector.CurrentInteractionTarget);
            Assert.AreEqual(InteractionAction.OpenDoor, curtain.Action);
            PressF(keyboard);
            Assert.IsTrue(curtain.IsOpen);
            yield return new WaitForSeconds(.75f);
            Assert.AreEqual(openWidth, fabric.bounds.size.x, .015f);
            Assert.AreEqual(anchoredEdge, fabric.bounds.max.x, .015f);
        }
        finally { InputSystem.RemoveDevice(keyboard); }
    }

    [UnityTest]
    public IEnumerator EachReservationControlsItsOwnCurtainAndResetReopensBoth()
    {
        var spots = scope.Container.Resolve<ActorSpotReservationService>();
        var category = AssetDatabase.LoadAssetAtPath<ActorSpotCategory>("Assets/Game/Actors/Content/FittingRooms.asset");
        var rightVisit = new object();
        var leftVisit = new object();
        Assert.IsTrue(spots.TryReserve(category, rightVisit, out var first));
        Assert.IsTrue(spots.TryReserve(category, leftVisit, out var second));
        var right = first.GetComponentInParent<FittingRoomCurtain>();
        var left = second.GetComponentInParent<FittingRoomCurtain>();
        Assert.AreNotSame(right, left);
        Assert.IsTrue(right.IsOpen && left.IsOpen, "Reservation must admit the approaching visitor.");
        Assert.IsFalse(right.TryInteract() || left.TryInteract(), "The player must not close a reserved entrance.");
        spots.MarkArrived(rightVisit);
        Assert.IsFalse(right.IsOpen);
        Assert.IsTrue(left.IsOpen);
        spots.MarkArrived(leftVisit);
        Assert.IsFalse(left.IsOpen);
        spots.Release(rightVisit);
        Assert.IsTrue(right.IsOpen);
        Assert.IsFalse(left.IsOpen);
        spots.MarkArrived(rightVisit);
        Assert.IsTrue(right.IsOpen, "An arrival after release must not close a curtain.");
        spots.ResetSessionState();
        yield return new WaitForSeconds(.75f);
        Assert.IsTrue(right.IsOpen && left.IsOpen && right.CanInteract && left.CanInteract);
    }

    private static void Aim(Camera camera, BoxCollider hit)
    {
        Vector3 target = hit.bounds.center;
        camera.transform.SetPositionAndRotation(target + Vector3.back * 1.65f, Quaternion.identity);
        Physics.SyncTransforms();
    }

    private static void PressF(Keyboard keyboard)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
        InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
    }
}
#endif
