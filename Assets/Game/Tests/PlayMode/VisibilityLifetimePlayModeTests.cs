#if UNITY_EDITOR
using System.Collections;
using GamePresentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class VisibilityLifetimePlayModeTests
{
    [UnityTest]
    public IEnumerator DestroyingInactiveVisibilityOwnerLeavesNoOrphanTween()
    {
        var target = new GameObject("Inactive visibility target");
        target.SetActive(false);
        var group = target.AddComponent<CanvasGroup>();
        var view = target.AddComponent<VisibilityView>();
        var animation = ScriptableObject.CreateInstance<FadeVisibility>();
        var data = new SerializedObject(view);
        data.FindProperty("canvasGroup").objectReferenceValue = group;
        data.FindProperty("animation").objectReferenceValue = animation;
        data.ApplyModifiedPropertiesWithoutUndo();
        bool orphanWarning = false;
        Application.LogCallback capture = (message, stack, type) =>
        {
            if (type == LogType.Warning && message.Contains("CanvasGroup") && message.Contains("destroyed")) orphanWarning = true;
        };
        Application.logMessageReceived += capture;
        try
        {
            view.SetVisible(true);
            Object.Destroy(target);
            yield return null;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsFalse(orphanWarning, "A hidden UI owner left a tween writing to its destroyed CanvasGroup");
        }
        finally
        {
            Application.logMessageReceived -= capture;
            Object.Destroy(animation);
            if (target != null) Object.Destroy(target);
        }
    }
}
#endif
