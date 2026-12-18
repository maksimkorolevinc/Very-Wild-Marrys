using System;
using System.Linq;
using Actors;
using DialogueSystem;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectCustomerService
{
    private static string Path(Transform value) => value.parent == null ? value.name : Path(value.parent) + "/" + value.name;
    private static object Reference(UnityEngine.Object owner, string field)
    {
        var value = new SerializedObject(owner).FindProperty(field)?.objectReferenceValue;
        return value == null ? null : new { value.name, asset = AssetDatabase.GetAssetPath(value), type = value.GetType().Name };
    }
    public static object Run()
    {
        var scene = SceneManager.GetActiveScene();
        var presenter = UnityEngine.Object.FindAnyObjectByType<DialoguePresenter>(FindObjectsInactive.Include);
        var customer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Actors/Content/Customer/Customer.prefab");
        var brain = customer.GetComponent<OrderCustomerBrain>();
        var dialogue = customer.GetComponent<DialogueParticipant>();
        var triggers = new SerializedObject(dialogue).FindProperty("triggers");
        var root = new SerializedObject(presenter).FindProperty("root").objectReferenceValue as CanvasGroup;
        return new {
            scene = scene.path, scene.isDirty,
            dialogue = new { path = Path(presenter.transform), root = Path(root.transform),
                parent = Path(root.transform.parent), canvas = root.GetComponentInParent<Canvas>().renderMode.ToString(),
                rect = root.GetComponent<RectTransform>().rect.ToString(),
                children = root.GetComponentsInChildren<RectTransform>(true).Select(r => new { path = Path(r),
                    rect = r.rect.ToString(), anchors = r.anchorMin + " / " + r.anchorMax, position = r.anchoredPosition.ToString() }).ToArray() },
            customer = new { brain = brain.GetType().Name, arrival = Reference(brain, "arrivedCue"),
                returning = Reference(brain, "returnRequestedCue"), leaving = Reference(brain, "leavingCue"),
                triggers = Enumerable.Range(0,triggers.arraySize).Select(i=>{
                    var trigger = triggers.GetArrayElementAtIndex(i).objectReferenceValue as DialogueTriggerDefinition;
                    return new { trigger.name, cue = trigger.Cue?.name, chance = trigger.Chance,
                        text = string.Join(" / ", trigger.Dialogue.Lines.Select(l=>l.Speaker + ": " + l.Text)) };
                }).ToArray() },
            prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root.gameObject),
            scope = UnityEngine.Object.FindAnyObjectByType<GameLifetimeScope>()?.name
        };
    }
}
