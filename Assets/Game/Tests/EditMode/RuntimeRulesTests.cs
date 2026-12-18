using System.Collections.Generic;
using Actors;
using Core;
using NUnit.Framework;
using Surveillance;
using UnityEditor;
using UnityEngine;
public sealed class RuntimeRulesTests
{
    private readonly List<Object> created = new();
    private T Asset<T>() where T : ScriptableObject { var value = ScriptableObject.CreateInstance<T>(); created.Add(value); return value; }
    private void Configure(Object target, string name, Object value)
    { var so = new SerializedObject(target); so.FindProperty(name).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    [TearDown] public void Cleanup() { foreach (var value in created) if (value != null) Object.DestroyImmediate(value); created.Clear(); }
    [Test] public void Health_DeathAndDamageAreTerminal()
    {
        var health = new HealthModel(100f); int deaths = 0; health.Died += () => deaths++;
        Assert.IsTrue(health.Damage(120f)); Assert.IsFalse(health.Damage(80f));
        Assert.AreEqual(0f, health.Current); Assert.AreEqual(1, deaths);
    }
    [Test] public void Health_RejectsZeroNegativeAndNaNDamage()
    { var health = new HealthModel(10f); Assert.IsFalse(health.Damage(0f)); Assert.IsFalse(health.Damage(-3f)); Assert.IsFalse(health.Damage(float.NaN)); Assert.AreEqual(10f, health.Current); }
    [Test] public void Recovery_RemovingOneOwnerKeepsTheOther()
    {
        var stress = new StressModel(100f); var first = new object(); var second = new object(); stress.Set(80f);
        stress.SetRecoveryRate(first, 3f); stress.SetRecoveryRate(second, 4f); stress.Tick(2f, 1f); Assert.AreEqual(68f, stress.Current);
        stress.RemoveRecoveryRate(first); stress.RemoveRecoveryRate(first); stress.Tick(2f, 1f); Assert.AreEqual(62f, stress.Current);
        stress.Reset(); stress.Set(10f); stress.Tick(1f, 1f); Assert.AreEqual(11f, stress.Current);
    }
    [Test] public void Resource_RejectedSpendDoesNotChangeStock()
    { var resource = Asset<ResourceDefinition>(); var inventory = new ResourceInventory(); inventory.Add(resource, 2); Assert.IsFalse(inventory.TrySpend(resource, 3)); Assert.AreEqual(2, inventory.Count(resource)); Assert.IsTrue(inventory.TrySpend(resource, 1)); Assert.AreEqual(1, inventory.Count(resource)); }
    [Test] public void Resource_RefillAndResetRespectCapacity()
    { var resource = Asset<ResourceDefinition>(); var inventory = new ResourceInventory(); inventory.Add(resource, 999); Assert.AreEqual(resource.Capacity, inventory.Count(resource)); inventory.TrySpend(resource, 1); inventory.Add(resource, 0, true); Assert.AreEqual(resource.Capacity, inventory.Count(resource)); inventory.ResetSessionState(); Assert.AreEqual(0, inventory.Count(resource)); }
    [Test] public void JumpModifiers_StackAndRemoveByOwner()
    {
        var owner = new GameObject("Motor"); created.Add(owner); var motor = owner.AddComponent<PlayerMotor>(); float baseline = motor.EffectiveJumpVelocity;
        var first = new object(); var second = new object(); motor.SetJumpMultiplier(first, 2f); motor.SetJumpMultiplier(second, 1.5f); Assert.AreEqual(baseline * 3f, motor.EffectiveJumpVelocity);
        motor.RemoveJumpMultiplier(first); motor.RemoveJumpMultiplier(first); Assert.AreEqual(baseline * 1.5f, motor.EffectiveJumpVelocity);
        motor.StopSession(); Assert.AreEqual(baseline, motor.EffectiveJumpVelocity);
    }
    [Test] public void Spots_LeaseIsExclusiveAndReleasedByRun()
    {
        var owner = new GameObject("Layout"); created.Add(owner); var layout = owner.AddComponent<ActorSceneLayout>(); var point = new GameObject("Spot"); created.Add(point);
        var category = Asset<ActorSpotCategory>(); var so = new SerializedObject(layout); var groups = so.FindProperty("groups"); groups.arraySize = 1; var group = groups.GetArrayElementAtIndex(0);
        group.FindPropertyRelative("category").objectReferenceValue = category; var points = group.FindPropertyRelative("points"); points.arraySize = 1; points.GetArrayElementAtIndex(0).objectReferenceValue = point.transform; so.ApplyModifiedPropertiesWithoutUndo();
        var reservations = new ActorSpotReservationService(layout, new FixedRandom(), null); var first = new object(); var second = new object();
        Assert.IsTrue(reservations.TryReserve(category, first, out var chosen)); Assert.AreSame(point.transform, chosen);
        Assert.IsFalse(reservations.TryReserve(category, second, out _)); reservations.Release(first); reservations.Release(first);
        Assert.IsTrue(reservations.TryReserve(category, second, out _)); reservations.ResetSessionState(); Assert.IsTrue(reservations.TryReserve(category, first, out _));
    }
    [Test] public void Conduct_OncePenaltyBelongsToEachRunAndObservation()
    {
        var definition = Asset<ConductDefinition>(); var so = new SerializedObject(definition); so.FindProperty("penaltyMode").intValue = (int)PenaltyMode.OncePerObservation; so.FindProperty("reputationPenalty").floatValue = -7f; so.ApplyModifiedPropertiesWithoutUndo();
        var registry = new ConductRegistry(); var rules = new SurveillanceRules(); var reader = new ConductReader(registry); var run = new object(); registry.Begin(run, definition);
        Assert.AreEqual(-7f, rules.Evaluate(true, reader, 1f).ReputationDelta); Assert.AreEqual(0f, rules.Evaluate(true, reader, 1f).ReputationDelta);
        rules.Evaluate(false, reader, 1f); Assert.AreEqual(-7f, rules.Evaluate(true, reader, 1f).ReputationDelta); registry.End(run);
        Assert.IsFalse(rules.Evaluate(true, reader, 1f).IsViolation);
    }
    private sealed class FixedRandom : IRandomSource
    { public float Value01() => 0f; public int Range(int min, int max) => min; public float Range(float min, float max) => min; }
    private sealed class ConductReader : IPlayerConductReader
    {
        private readonly ConductRegistry registry; public ConductReader(ConductRegistry registry) => this.registry = registry;
        public Transform PlayerTransform => null; public IReadOnlyDictionary<object, ConductDefinition> ActiveConduct => registry.Active;
    }
}
