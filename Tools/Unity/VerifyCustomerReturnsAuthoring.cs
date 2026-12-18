using System;
using System.Collections.Generic;
using System.Linq;
using Actors;
using Infrastructure.Unity;
using Infrastructure.Unity.Interaction;
using Orders;
using Rendering.HoverOutline;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyCustomerReturnsAuthoring
{
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Authoring verification requires edit mode.");
        var problems = new List<string>();
        var customer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Actors/Content/Customer/Customer.prefab");
        if (customer == null) throw new InvalidOperationException("Missing ordinary customer prefab.");
        var brain = customer.GetComponent<OrderCustomerBrain>();
        foreach (string field in new[] { "returnSettings", "presenceView", "returnRequestedCue", "returnPresentationSource", "activities", "postServiceActivity", "phoneScannable" })
            if (Reference<Object>(brain, field) == null) problems.Add("Customer." + field);
        var parcel = Reference<MonoBehaviour>(brain, "returnPresentationSource");
        if (parcel is not ICustomerReturnPresentation) problems.Add("Invalid return presentation capability.");
        if (parcel != null && (Reference<Transform>(parcel, "throwOrigin") == null || Reference<Collider>(parcel, "thrower") == null))
            problems.Add("Return parcel requires origin and thrower.");
        var settings = Reference<CustomerReturnSettings>(brain, "returnSettings");
        if (settings != null)
        {
            Check(settings.Rule(CustomerReturnOrigin.FittingRoom), new Vector2(10f, 20f), "fitting", problems);
            Check(settings.Rule(CustomerReturnOrigin.Home), new Vector2(30f, 60f), "home", problems);
        }
        foreach (var sensor in Object.FindObjectsByType<CustomerDoor>(FindObjectsInactive.Include))
        {
            var door = Reference<Door>(sensor, "door");
            var view = door != null ? Reference<DoorView>(door, "view") : null;
            var motion = view != null ? Reference<DoorMotion>(view, "motion") : null;
            var hinge = motion != null ? Reference<Transform>(motion, "hinge") ?? motion.transform : null;
            if (door == null || hinge == null || sensor.transform.IsChildOf(hinge)) problems.Add("Moving or unbound presence: " + sensor.name);
            var body = sensor.GetComponent<Rigidbody>();
            if (body == null || !body.isKinematic || body.useGravity) problems.Add("Presence requires a stationary kinematic body: " + sensor.name);
        }
        var computer = Object.FindAnyObjectByType<OrderComputerView>();
        var root = computer != null ? (RectTransform)computer.transform : null;
        var background = root != null ? root.Find("Screen Background") as RectTransform : null;
        var content = background != null ? background.Find("Screen Content") : null;
        if (content == null) problems.Add("Missing responsive content hierarchy.");
        if (Reference<UnityEngine.UI.Button>(computer, "returnButton") == null) problems.Add("Missing return button.");
        var focus = Object.FindAnyObjectByType<WorldFocusView>();
        var back = Reference<UnityEngine.UI.Button>(focus, "backButton");
        if (back == null || !back.gameObject.activeSelf) problems.Add("Back must stay active inside the focus-controlled actions group.");
        var camera = Object.FindAnyObjectByType<WorldInterfaceCameraView>();
        foreach (string field in new[] { "screen", "cameraView", "renderCamera", "focus", "input" })
            if (camera == null || Reference<Object>(camera, field) == null) problems.Add("Camera." + field);
        var shader = Shader.Find("UI/TerminalVHS");
        if (shader == null || !shader.isSupported) problems.Add("VHS shader unsupported.");
        if (shader != null)
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) problems.Add(message.message);
        return new { success = problems.Count == 0, problems,
            rootSize = root != null ? root.sizeDelta.ToString() : null,
            backgroundSize = background != null ? background.sizeDelta.ToString() : null,
            backgroundPosition = background != null ? background.anchoredPosition.ToString() : null,
            sections = content != null ? content.Cast<Transform>().Select(t => t.name).ToArray() : Array.Empty<string>(),
            presenceSensors = Object.FindObjectsByType<CustomerDoor>(FindObjectsInactive.Include).Length,
            authoredOutlineTargets = Object.FindObjectsByType<HoverHighlightTarget>(FindObjectsInactive.Include).Length };
    }
    private static T Reference<T>(Object owner, string field) where T : Object => owner != null
        ? new SerializedObject(owner).FindProperty(field)?.objectReferenceValue as T : null;
    private static void Check(CustomerReturnRule rule, Vector2 delay, string name, List<string> problems)
    {
        if (rule == null || !Mathf.Approximately(rule.chance, 0.5f) || rule.delaySeconds != delay) problems.Add("Invalid production return settings: " + name);
    }
}
