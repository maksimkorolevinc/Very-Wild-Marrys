using System;
using System.Collections.Generic;
using System.Linq;
using Actors;
using DialogueSystem;
using Infrastructure.Unity.Actors;
using Infrastructure.Unity.Dialogue;
using Infrastructure.Unity;
using Orders;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class VerifyCustomerServiceContent
{
    private static Object Ref(Object owner,string field) => owner == null ? null : new SerializedObject(owner).FindProperty(field)?.objectReferenceValue;
    public static object Run()
    {
        var errors = new List<string>(); var scene = SceneManager.GetActiveScene();
        var scope = Object.FindAnyObjectByType<GameLifetimeScope>();
        var popup = Object.FindAnyObjectByType<ActionFeedbackView>(FindObjectsInactive.Include);
        var actions = Object.FindAnyObjectByType<DialogueActionsView>(FindObjectsInactive.Include);
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>(FindObjectsInactive.Include);
        var settings = Ref(scope,"customerDismissal") as CustomerDismissalSettings;
        if(scene.path != "Assets/Game/Scenes/Game/Store.unity" || scene.isDirty) errors.Add("Expected saved Store scene.");
        if(settings == null || settings.ReputationPenalty != 5f) errors.Add("Customer dismissal settings not wired.");
        if(Ref(scope,"actionFeedback") != popup || Ref(scope,"dialogueActions") != actions || Ref(actions,"presenter") != presenter)
            errors.Add("Incomplete composition references.");
        foreach(var field in new[]{"popup","group","symbol","border","backdrop","label"})
            if(Ref(popup,field) == null) errors.Add("Feedback reference: " + field);
        foreach(var field in new[]{"root","choices","actionTemplate","continueButton"})
            if(Ref(actions,field) == null) errors.Add("Dialogue action reference: " + field);
        var template = Ref(actions,"actionTemplate") as Button;
        if(template == null || template.gameObject.activeSelf || template.GetComponentInChildren<TMP_Text>(true)?.font == null)
            errors.Add("Invalid action template.");
        var customer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Actors/Content/Customer/Customer.prefab");
        var brain = customer.GetComponent<OrderCustomerBrain>(); var source = customer.GetComponent<CustomerDialogueActions>();
        if(source == null || Ref(source,"customer") != brain || Ref(brain,"dismissedCue") == null) errors.Add("Customer action capability not authored.");
        var participant = customer.GetComponent<DialogueParticipant>(); var serialized = new SerializedObject(participant);
        var sources = serialized.FindProperty("actionSources");
        if(sources.arraySize != 1 || sources.GetArrayElementAtIndex(0).objectReferenceValue != source) errors.Add("Action source not bound to the participant.");
        var triggers = serialized.FindProperty("triggers");
        var configured = Enumerable.Range(0,triggers.arraySize).Select(i=>triggers.GetArrayElementAtIndex(i).objectReferenceValue as DialogueTriggerDefinition).ToArray();
        foreach(var cueField in new[]{"arrivedCue","returnRequestedCue"})
        {
            var cue = Ref(brain,cueField);
            if(!configured.Any(t=>t != null && t.Cue == cue && t.Chance == 1f && !t.OncePerRun && t.CooldownSeconds == 0f && t.Conditions.Count == 0))
                errors.Add("Missing guaranteed service dialogue: " + cueField);
        }
        var serviceCues = new SerializedObject(source).FindProperty("serviceCues");
        foreach(var cueField in new[]{"arrivedCue","returnRequestedCue"})
            if(!Enumerable.Range(0,serviceCues.arraySize).Any(i=>serviceCues.GetArrayElementAtIndex(i).objectReferenceValue == Ref(brain,cueField)))
                errors.Add("Missing service action cue: " + cueField);
        var feedback = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/UI/Content/Feedback/ActionFeedback.prefab");
        foreach(var graphic in feedback.GetComponentsInChildren<Graphic>(true))
            if(graphic.GetComponent<CanvasRenderer>() == null || graphic.raycastTarget) errors.Add("Feedback renderer/raycast: " + graphic.name);
        if(AssetDatabase.AssetPathToGUID("Assets/Game/UI/Runtime/Feedback/ActionFeedbackView.cs") != "c066593d88c8d7a4e8230bacceb35921" ||
            AssetDatabase.AssetPathToGUID("Assets/Game/UI/Runtime/Feedback/ActionResultGraphic.cs") != "903e9e1f0173a3c40b2944142dfbf52f") errors.Add("Renamed script GUID changed.");
        var computer = Object.FindAnyObjectByType<OrderComputerView>();
        if(Vector2.Distance(((RectTransform)computer.transform).sizeDelta,new Vector2(834.36f,815.08f)) > 0.02f) errors.Add("User computer size changed.");
        foreach(var root in scene.GetRootGameObjects())
            foreach(var transform in root.GetComponentsInChildren<Transform>(true))
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) != 0) errors.Add("Missing scene script: " + transform.name);
        return new {success = errors.Count == 0, errors = errors.ToArray(), scene = scene.path,
            penalty = settings?.ReputationPenalty, actionTemplate = template?.name, guaranteedServiceCues = new[]{"Pickup","Return"},
            customerActions = source?.GetType().Name, feedbackType = popup?.GetType().Name,
            preservedComputerSize = ((RectTransform)computer.transform).sizeDelta.ToString("R"),
            dialogueTriggers = configured.Select(t=>new{t.name,cue=t.Cue.name,chance=t.Chance}).ToArray()};
    }
}
