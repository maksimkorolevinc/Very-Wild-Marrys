using System;
using System.Linq;
using Actors;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class InspectCustomerAnimation
{
    public static object Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Actors/Content/Customer/Customer.prefab");
        var controller = prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController as AnimatorController;
        var states = controller.layers.SelectMany(layer => layer.stateMachine.states.Select(child => new
        {
            layer = layer.name, state = child.state.name,
            motion = child.state.motion != null ? child.state.motion.name : null,
            transitions = child.state.transitions.Select(t => new {
                destination = t.destinationState != null ? t.destinationState.name : "exit",
                t.hasExitTime, t.exitTime, t.duration,
                conditions = t.conditions.Select(c => c.parameter).ToArray()
            }).ToArray()
        })).ToArray();
        var clips = controller.animationClips.Distinct().Select(clip => new
        {
            clip.name, clip.length, clip.isLooping,
            unusualCurves = AnimationUtility.GetCurveBindings(clip)
                .Where(binding => binding.type != typeof(Transform) && binding.type != typeof(Animator))
                .Select(binding => new { binding.path, type = binding.type.Name, binding.propertyName }).ToArray()
        }).ToArray();
        return new
        {
            components = prefab.GetComponentsInChildren<MonoBehaviour>(true)
                .Select(c => c == null ? "MISSING" : c.GetType().FullName + " on " + c.name).ToArray(),
            states, clips,
            materials = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(m => m != null).Distinct().Select(m => new { m.name, shader = m.shader.name }).ToArray(),
            bindings = AssetDatabase.FindAssets("t:ActorAnimationDefinition").Select(g =>
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var definition = AssetDatabase.LoadAssetAtPath<ActorAnimationDefinition>(path);
                return new { path, definition.StateName, definition.TransitionDuration };
            }).ToArray(),
            scenes = Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount).Select(i =>
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                return new { scene.path, scene.isDirty };
            }).ToArray(),
            UnityEditor.PlayerSettings.runInBackground
        };
    }
}
