using System.Linq;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class GameplayBugRegressionTests
{
    [Test]
    public void DoorOutBackRetainsOvershoot()
    {
        var root = new GameObject("Door easing regression");
        try
        {
            var motion = root.AddComponent<RotationDoorMotion>();
            var settings = new SerializedObject(motion);
            settings.FindProperty("duration").floatValue = 1f;
            settings.FindProperty("ease").intValue = (int)Ease.OutBack;
            settings.ApplyModifiedPropertiesWithoutUndo();
            motion.Move(true, false);
            var tween = DOTween.TweensByTarget(root.transform).Single();
            tween.Pause();
            tween.Goto(0.6f);
            float expected = 90f * DOVirtual.EasedValue(0f, 1f, 0.6f, Ease.OutBack);
            Assert.Greater(expected, 90f);
            Assert.AreEqual(expected, root.transform.localEulerAngles.y, 0.1f,
                "The configured OutBack overshoot must reach the hinge, rather than stop at 90 degrees.");
        }
        finally { Object.DestroyImmediate(root); }
    }

    [TestCase("Scanner")]
    [TestCase("Beer")]
    public void WorldPickupHasNoHeldRenderLayer(string itemName)
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            $"Assets/Game/Items/Content/{itemName}/{itemName}.asset");
        Assert.NotNull(item.WorldPrefab);
        foreach (var child in item.WorldPrefab.GetComponentsInChildren<Transform>(true))
            Assert.AreNotEqual(LayerMask.NameToLayer("Hold"), child.gameObject.layer,
                $"{itemName}/{child.name} must render and collide in the world after being dropped.");
    }
}
