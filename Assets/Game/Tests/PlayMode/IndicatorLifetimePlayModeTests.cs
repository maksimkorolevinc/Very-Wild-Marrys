#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class IndicatorLifetimePlayModeTests
{
    [UnityTest]
    public IEnumerator DisablingTheServiceRemovesOnlyItsIndicatorsAndReenableCanShowAgain()
    {
        var target = new GameObject("Indicator target");
        var prefab = new GameObject("Indicator template", typeof(RectTransform), typeof(CanvasGroup));
        var owner = new GameObject("Indicator service");
        var otherOwner = new GameObject("Other indicator service");
        var service = owner.AddComponent<IndicatorService>();
        var other = otherOwner.AddComponent<IndicatorService>();
        Configure(service, prefab); Configure(other, prefab);
        try
        {
            service.Show(target.transform); service.Show(target.transform); other.Show(target.transform);
            Assert.AreEqual(2, target.transform.childCount, "Each owner admits one indicator for a target.");
            service.enabled = false; yield return null;
            Assert.AreEqual(1, target.transform.childCount, "Disable removes this owner's indicator and preserves another owner's.");
            service.enabled = true; service.Show(target.transform);
            Assert.AreEqual(2, target.transform.childCount, "Cancelled ownership must not suppress the next show.");
        }
        finally { Object.Destroy(owner); Object.Destroy(otherOwner); Object.Destroy(target); Object.Destroy(prefab); }
    }

    [UnityTest]
    public IEnumerator DestroyingATargetDuringPopLeavesNoTweenWarning()
    {
        var target = new GameObject("Doomed indicator target");
        var prefab = new GameObject("Indicator template", typeof(RectTransform), typeof(CanvasGroup));
        var owner = new GameObject("Indicator service");
        var service = owner.AddComponent<IndicatorService>(); Configure(service, prefab);
        bool orphanWarning = false;
        Application.LogCallback capture = (message, stack, type) =>
        { if (type == LogType.Warning && message.Contains("DOTWEEN") && message.Contains("destroyed")) orphanWarning = true; };
        Application.logMessageReceived += capture;
        try
        {
            service.Show(target.transform); yield return null;
            Object.Destroy(target); yield return null;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsFalse(orphanWarning, "A deleted target must terminate its indicator before another tween write.");
        }
        finally { Application.logMessageReceived -= capture; Object.Destroy(owner); Object.Destroy(prefab); if (target != null) Object.Destroy(target); }
    }

    private static void Configure(IndicatorService service, GameObject prefab)
    {
        var data = new SerializedObject(service);
        data.FindProperty("indicatorPrefab").objectReferenceValue = prefab;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
