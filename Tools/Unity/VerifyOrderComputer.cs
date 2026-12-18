using System;
using System.Linq;
using Debugging;
using GameFlow;
using Infrastructure.Unity;
using Infrastructure.Unity.Interaction;
using Orders;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

public static class VerifyOrderComputer
{
    private static IObjectResolver Services => Object.FindAnyObjectByType<GameLifetimeScope>().Container;

    public static object Start()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
        Application.runInBackground = true;
        Services.Resolve<GameSessionController>().StartGame();
        var debug = Services.Resolve<RuntimeDebugActions>();
        debug.SetEncounterAutomatic(false); debug.SetEventAutomatic(false); debug.SetTruckAutomatic(false);
        debug.FreezeReputation(true); debug.FreezeStress(true);
        Object.FindAnyObjectByType<RuntimeDebugOverlay>()?.SetVisible(false);
        var cm = Object.FindObjectsByType<CinemachineCamera>().Single(c => c.name == "CharCam");
        var screen = Object.FindAnyObjectByType<OrderComputerView>();
        Vector3 desired = Quaternion.LookRotation(screen.transform.position - cm.transform.position).eulerAngles;
        Vector3 current = cm.transform.eulerAngles;
        Object.FindAnyObjectByType<PlayerLookController>().AddRecoil(
            Mathf.DeltaAngle(desired.x, current.x), Mathf.DeltaAngle(current.y, desired.y));
        var visit = new DeskSession(CustomerSessionId.New(), "computer-verification", 427, DeskRequestType.Pickup);
        visit.ConfirmPhoneScan();
        Services.Resolve<DeskDisplayService>().Show(visit);
        return new { scene = Object.FindAnyObjectByType<GameLifetimeScope>().gameObject.scene.path, aimAt = screen.transform.position.ToString(), cm.transform.position };
    }

    public static object OpenWithF()
    {
        var detector = Object.FindAnyObjectByType<PlayerLookDetector>();
        if (detector.CurrentInteractionTarget is not WorldFocusInteraction)
            throw new InvalidOperationException("Player gaze does not target the computer: " + detector.CurrentHit?.transform.name);
        if (Keyboard.current == null) throw new InvalidOperationException("No keyboard for the gameplay input probe.");
        InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.F)); InputSystem.Update();
        InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState()); InputSystem.Update();
        if (!Services.Resolve<PlayerFocusSession>().IsOpen) throw new InvalidOperationException("F did not open the computer.");
        return Inspect();
    }

    public static object Inspect()
    {
        var view = Object.FindAnyObjectByType<WorldFocusView>();
        var output = Camera.main;
        var brain = output.GetComponent<CinemachineBrain>();
        var data = new SerializedObject(Object.FindAnyObjectByType<OrderComputerView>());
        var text = data.FindProperty("orderNumber").objectReferenceValue as TMPro.TMP_Text;
        var button = new SerializedObject(view).FindProperty("backButton").objectReferenceValue as Button;
        var pointer = new PointerEventData(EventSystem.current) {
            position = RectTransformUtility.WorldToScreenPoint(output, button.transform.position + button.transform.TransformVector(((RectTransform)button.transform).rect.center))
        };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        return new {
            focused = view.IsFocused, order = text.text, camera = brain.ActiveVirtualCamera?.Name,
            blending = brain.IsBlending, controls = Object.FindAnyObjectByType<PlayerMotor>().ControlsEnabled,
            cursor = Cursor.lockState.ToString(), cursorVisible = Cursor.visible,
            depthOfField = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.Universal.DepthOfField>().mode.value.ToString(),
            eventSystemActive = EventSystem.current.isActiveAndEnabled,
            buttonRaycast = hits.Any(h => h.gameObject == button.gameObject),
            hitNames = hits.Select(h => h.gameObject.name).ToArray()
        };
    }

    public static object ClickBack()
    {
        var view = Object.FindAnyObjectByType<WorldFocusView>();
        var button = new SerializedObject(view).FindProperty("backButton").objectReferenceValue as Button;
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        pointer.position = RectTransformUtility.WorldToScreenPoint(Camera.main, button.transform.TransformPoint(((RectTransform)button.transform).rect.center));
        EventSystem.current.RaycastAll(pointer, hits);
        var hit = hits.FirstOrDefault(h => h.gameObject == button.gameObject);
        if (hit.gameObject == null) throw new InvalidOperationException("World-space back button is not clickable.");
        ExecuteEvents.Execute(hit.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        if (Services.Resolve<PlayerFocusSession>().IsOpen) throw new InvalidOperationException("Back button failed to release focus.");
        return new { focused = false, controls = Object.FindAnyObjectByType<PlayerMotor>().ControlsEnabled };
    }

    public static object Stop()
    {
        Services.Resolve<DeskDisplayService>().ForceHide();
        Services.Resolve<GameSessionController>().ReturnToMainMenu();
        return new { focusOpen = Services.Resolve<PlayerFocusSession>().IsOpen };
    }
}
