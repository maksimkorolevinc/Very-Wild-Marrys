#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Debugging;
using GameFlow;
using GamePresentation;
using Infrastructure.Unity.Input;
using Infrastructure.Unity.Interaction;
using Infrastructure.Unity.Player;
using Interaction;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VContainer;

public sealed class GameplayInteractionPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator DebugCheckboxesSurviveSessionReset()
    {
        var reputation = scope.Container.Resolve<IReputationDebugControl>();
        var stress = Object.FindAnyObjectByType<PlayerStress>();
        Assert.IsTrue(reputation.Frozen, "Starting gameplay must not clear the saved Freeze Reputation checkbox.");
        Assert.IsTrue(stress.DebugFrozen, "Starting gameplay must not clear the saved Freeze Stress checkbox.");
        session.ReturnToMainMenu(); session.StartGame();
        Assert.IsTrue(reputation.Frozen); Assert.IsTrue(stress.DebugFrozen);
        Assert.IsFalse(scope.Container.Resolve<Encounters.EncounterDirector>().AutomaticEnabled);
        Assert.IsFalse(scope.Container.Resolve<GameEvents.GameEventDirector>().AutomaticEnabled);
        Assert.IsFalse(scope.Container.Resolve<Delivery.DeliveryScheduler>().AutomaticEnabled);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ScannerDropRestoresWorldRendering()
    {
        var definition = Item("Scanner");
        var pickup = Object.FindObjectsByType<EquipmentPickup>().First(p => p.Definition == definition);
        Assert.IsTrue(items.TryEquip(pickup));
        items.UnequipCurrent();
        Assert.IsTrue(pickup.CanEquip);
        AssertWorldLayers(pickup);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FinishedBeerDropsAnEmptyPickableBottle()
    {
        var beer = Item("Beer");
        var before = Object.FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include).ToHashSet();
        Assert.IsTrue(items.TryAcquire(beer));
        var host = Object.FindObjectsByType<EquippedItem>().Single(i => i.GetComponentInChildren<StressRecoveryStrategy>() != null);
        host.Tick(100f);
        yield return null;
        var dropped = Object.FindObjectsByType<EquipmentPickup>().FirstOrDefault(p => p.Definition == beer && !before.Contains(p));
        Assert.NotNull(dropped, "A finished drink must leave its physical bottle in the world.");
        AssertEmptyBottleCanBeCarried(dropped);
    }

    [UnityTest]
    public IEnumerator CancelledBeerDropsAnEmptyPickableBottle()
    {
        var beer = Item("Beer");
        var before = Object.FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include).ToHashSet();
        Assert.IsTrue(items.TryAcquire(beer)); items.UnequipCurrent();
        var dropped = Object.FindObjectsByType<EquipmentPickup>().First(p => p.Definition == beer && !before.Contains(p));
        AssertEmptyBottleCanBeCarried(dropped);
        yield return null;
    }

    private void AssertEmptyBottleCanBeCarried(EquipmentPickup pickup)
    {
        Assert.IsFalse(pickup.CanEquip, "An empty bottle must not start another full drink.");
        Assert.IsFalse(items.TryEquip(pickup));
        var holdable = pickup.GetComponent<IHoldable>();
        Assert.NotNull(holdable); Assert.IsTrue(holdable.CanHold);
        AssertWorldLayers(pickup);
        var motor = Object.FindAnyObjectByType<HeldItemMotor>();
        Assert.IsTrue(motor.TryPickUp(pickup.gameObject));
        Assert.AreEqual(LayerMask.NameToLayer("Hold"), pickup.gameObject.layer);
        motor.Release(false); AssertWorldLayers(pickup);
    }

    [UnityTest]
    public IEnumerator InteractionAndPickupHintsUseSeparateViews()
    {
        var interact = Object.FindAnyObjectByType<PlayerInteract>();
        var held = Object.FindAnyObjectByType<HeldObjectController>();
        var useView = Reference<VisibilityView>(interact, "promptView");
        var grabView = Reference<VisibilityView>(held, "pickupPromptView");
        Assert.NotNull(useView); Assert.NotNull(grabView);
        Assert.AreNotSame(useView, grabView, "F and E must not overwrite one visibility transition.");
        Assert.AreNotSame(Reference<CanvasGroup>(useView, "canvasGroup"), Reference<CanvasGroup>(grabView, "canvasGroup"));
        yield return null;
    }

    [UnityTest]
    public IEnumerator FocusBlocksControlsAndKeepsIndependentEffectsRunning()
    {
        var resource = AssetDatabase.LoadAssetAtPath<ResourceDefinition>("Assets/Game/Items/Content/Resources/Cigarettes.asset");
        scope.Container.Resolve<ResourceInventory>().Add(resource, 0, true);
        Assert.IsTrue(items.TryAcquire(Item("Cigarette")));
        var timed = Object.FindAnyObjectByType<StressRecoveryStrategy>();
        float before = timed.Remaining;
        var interaction = Object.FindAnyObjectByType<WorldFocusInteraction>();
        var view = Object.FindAnyObjectByType<WorldFocusView>();
        var router = Object.FindAnyObjectByType<PlayerInputRouter>();
        var focus = scope.Container.Resolve<PlayerFocusSession>();
        var movement = Object.FindAnyObjectByType<PlayerMotor>();
        Assert.IsTrue(interaction.TryInteract());
        Assert.IsTrue(focus.IsOpen); Assert.IsTrue(view.IsFocused);
        Assert.IsTrue(router.HandsBlocked); Assert.IsFalse(router.Player.Get().enabled);
        Assert.IsFalse(movement.ControlsEnabled);
        yield return new WaitForSeconds(0.1f);
        Assert.Less(timed.Remaining, before);
        Reference<UnityEngine.UI.Button>(view, "backButton").onClick.Invoke();
        Assert.IsFalse(focus.IsOpen); Assert.IsFalse(view.IsFocused);
        Assert.IsFalse(router.HandsBlocked); Assert.IsTrue(router.Player.Get().enabled);
        Assert.IsTrue(movement.ControlsEnabled);
    }

    [UnityTest]
    public IEnumerator EscapeClosesComputerBeforePausingGameplay()
    {
        var focus = scope.Container.Resolve<PlayerFocusSession>();
        Assert.IsTrue(Object.FindAnyObjectByType<WorldFocusInteraction>().TryInteract());
        var keyboard = InputSystem.AddDevice<Keyboard>();
        UseInputDevice(keyboard);
        try
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); InputSystem.Update();
            Assert.IsFalse(focus.IsOpen); Assert.AreEqual(GameSessionState.Playing, session.State);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); InputSystem.Update();
            Assert.AreEqual(GameSessionState.Paused, session.State);
        }
        finally { InputSystem.RemoveDevice(keyboard); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator PauseAndDisabledComputerReleaseFocus()
    {
        var interaction = Object.FindAnyObjectByType<WorldFocusInteraction>();
        var view = Object.FindAnyObjectByType<WorldFocusView>();
        var focus = scope.Container.Resolve<PlayerFocusSession>();
        Assert.IsTrue(interaction.TryInteract()); session.PauseGame();
        Assert.IsFalse(focus.IsOpen); Assert.IsFalse(view.IsFocused);
        session.ResumeGame(); Assert.IsTrue(interaction.TryInteract());
        view.enabled = false;
        Assert.IsFalse(focus.IsOpen); Assert.IsFalse(Object.FindAnyObjectByType<PlayerInputRouter>().HandsBlocked);
        Assert.IsTrue(Object.FindAnyObjectByType<PlayerMotor>().ControlsEnabled);
        Assert.IsFalse(interaction.CanInteract);
        yield return null;
    }

    [UnityTest]
    public IEnumerator RaycastShowsTheCorrectFAndEHint()
    {
        var detector = Object.FindAnyObjectByType<PlayerLookDetector>();
        var camera = detector.GetComponent<Camera>();
        var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        var cameraMovement = Object.FindObjectsByType<MoveCamera>();
        var look = Object.FindAnyObjectByType<PlayerLookController>();
        var feel = camera.GetComponent<FPCameraFeel>();
        brain.enabled = false; look.enabled = false;
        if (feel != null) feel.enabled = false;
        foreach (var move in cameraMovement) move.enabled = false;
        camera.transform.SetPositionAndRotation(new Vector3(600f, 4f, 600f), Quaternion.identity);
        var target = new GameObject("Prompt regression target");
        target.transform.position = camera.transform.position + Vector3.forward * 2f;
        target.AddComponent<BoxCollider>();
        var body = target.AddComponent<Rigidbody>(); body.useGravity = false;
        target.AddComponent<RigidbodyHoldable>();
        var use = Reference<VisibilityView>(Object.FindAnyObjectByType<PlayerInteract>(), "promptView");
        var grab = Reference<VisibilityView>(Object.FindAnyObjectByType<HeldObjectController>(), "pickupPromptView");
        try
        {
            Physics.SyncTransforms(); yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(detector.IsLookingAtPickup);
            Assert.Greater(Reference<CanvasGroup>(grab, "canvasGroup").alpha, 0.9f);
            Assert.Less(Reference<CanvasGroup>(use, "canvasGroup").alpha, 0.1f);
            Object.Destroy(target.GetComponent<RigidbodyHoldable>());
            var motion = target.AddComponent<RotationDoorMotion>();
            var doorView = target.AddComponent<DoorView>();
            var viewSettings = new SerializedObject(doorView);
            viewSettings.FindProperty("motion").objectReferenceValue = motion;
            viewSettings.ApplyModifiedPropertiesWithoutUndo();
            var door = target.AddComponent<Door>();
            var doorSettings = new SerializedObject(door);
            doorSettings.FindProperty("view").objectReferenceValue = doorView;
            doorSettings.ApplyModifiedPropertiesWithoutUndo();
            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(detector.IsLookingAtInteractable);
            Assert.Greater(Reference<CanvasGroup>(use, "canvasGroup").alpha, 0.9f);
            Assert.Less(Reference<CanvasGroup>(grab, "canvasGroup").alpha, 0.1f);
        }
        finally
        {
            Object.Destroy(target);
            brain.enabled = true; look.enabled = true;
            if (feel != null) feel.enabled = true;
            foreach (var move in cameraMovement) move.enabled = true;
        }
    }

    [UnityTest]
    public IEnumerator FocusCameraDoesNotMoveThePhysicallyHeldObject()
    {
        var motor = Object.FindAnyObjectByType<HeldItemMotor>();
        var box = new GameObject("Focused camera carry regression");
        box.AddComponent<BoxCollider>(); box.AddComponent<Rigidbody>();
        box.transform.position = motor.transform.position + Vector3.forward;
        Assert.IsTrue(motor.TryPickUp(box));
        yield return new WaitForSeconds(0.3f);
        var player = Object.FindAnyObjectByType<PlayerMotor>().transform;
        Vector3 before = player.InverseTransformPoint(box.transform.position);
        try
        {
            Assert.IsTrue(Object.FindAnyObjectByType<WorldFocusInteraction>().TryInteract());
            yield return new WaitForSeconds(0.8f);
            Assert.Less(Vector3.Distance(before, player.InverseTransformPoint(box.transform.position)), 0.1f,
                "The held object must stay beside the player when the output camera moves to the computer.");
        }
        finally { motor.Release(false); Object.Destroy(box); }
    }

    private static ItemDefinition Item(string name) => AssetDatabase.LoadAssetAtPath<ItemDefinition>(
        $"Assets/Game/Items/Content/{name}/{name}.asset");
    private static void AssertWorldLayers(EquipmentPickup pickup)
    {
        foreach (var child in pickup.GetComponentsInChildren<Transform>(true))
            Assert.AreNotEqual(LayerMask.NameToLayer("Hold"), child.gameObject.layer, child.name);
    }
}
#endif

