using System;
using System.Collections.Generic;
using System.Linq;
using Actors;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Checks authored bindings against the real controllers, including activity overrides.
public static class VerifyActorAnimations
{
    public static object Run()
    {
        var problems = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:ActorDefinition", new[] { "Assets/Game/Actors" }))
        {
            var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            var prefab = definition.Prefab;
            if (prefab == null) continue;
            var animator = prefab.GetComponentInChildren<Animator>(true);
            if (animator == null) continue;
            var controller = animator.runtimeAnimatorController as AnimatorController;
            if (controller == null) continue;
            var states = new HashSet<string>();
            foreach (var layer in controller.layers) Collect(layer.stateMachine, states);
            foreach (var view in prefab.GetComponentsInChildren<ActorAnimationView>(true))
                CheckReferences(view, definition.name, states, problems);
            foreach (var component in prefab.GetComponents<MonoBehaviour>())
            {
                var serialized = new SerializedObject(component);
                var iterator = serialized.GetIterator();
                while (iterator.NextVisible(true))
                {
                    if (iterator.propertyType != SerializedPropertyType.ObjectReference ||
                        !(iterator.objectReferenceValue is ActorActivityDefinition activity)) continue;
                    var activityPrefab = new SerializedObject(activity).FindProperty("prefab").objectReferenceValue as ActorActivity;
                    if (activityPrefab != null) CheckReferences(activityPrefab, definition.name + "/" + activity.name, states, problems);
                }
            }
        }
        return new { success = problems.Count == 0, problems };
    }
    static void Collect(AnimatorStateMachine machine, HashSet<string> states)
    {
        foreach (var child in machine.states) states.Add(child.state.name);
        foreach (var child in machine.stateMachines) Collect(child.stateMachine, states);
    }
    static void CheckReferences(UnityEngine.Object owner, string path, HashSet<string> states, List<string> problems)
    {
        var iterator = new SerializedObject(owner).GetIterator();
        while (iterator.NextVisible(true))
            if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue is ActorAnimationDefinition animation && !states.Contains(animation.StateName))
                problems.Add(path + ": state '" + animation.StateName + "' does not exist");
    }
}
