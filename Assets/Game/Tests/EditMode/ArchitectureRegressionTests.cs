#if UNITY_EDITOR
using Actors;
using Interaction;
using NUnit.Framework;
using Orders;
using UnityEditor;
using UnityEngine;

public sealed class ArchitectureRegressionTests
{
    private const string CustomerPrefabPath =
        "Assets/Game/Actors/Content/Customer/Customer.prefab";
    private const string OrderBoxPrefabPath =
        "Assets/Game/Orders/Content/OrderBox.prefab";

    private static readonly string[] MigratedHoldablePrefabPaths =
    {
        OrderBoxPrefabPath,
        "Assets/Game/World/Content/Props/CarryableBox.prefab",
        "Assets/Game/Items/Content/Beer/BeerSupply.prefab",
        "Assets/Game/Items/Content/Cigarette/CigarettePack.prefab"
    };


    [Test]
    public void CustomerPrefab_HasExplicitPhoneAndLifetimeWiring()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CustomerPrefabPath);
        Assert.NotNull(prefab, "DefaultCustomer prefab is missing.");

        OrderCustomerBrain brain = prefab.GetComponent<OrderCustomerBrain>();
        ActorLifetime lifetime = prefab.GetComponent<ActorLifetime>();
        ActorPhoneScannable phone = prefab.GetComponentInChildren<ActorPhoneScannable>(true);

        Assert.NotNull(brain, "OrderCustomerBrain is missing.");
        Assert.NotNull(lifetime, "ActorLifetime is missing; customer cannot despawn.");
        Assert.NotNull(phone, "ActorPhoneScannable is missing.");
        Assert.IsInstanceOf<IScanTarget>(phone,
            "Actor phone must expose the generic scanner capability.");

        SerializedObject brainSerialized = new(brain);
        SerializedObject phoneSerialized = new(phone);

        Assert.AreSame(
            lifetime,
            brainSerialized.FindProperty("actorLifetime").objectReferenceValue,
            "Brain must explicitly reference its ActorLifetime capability.");

        Assert.AreSame(
            brain,
            phoneSerialized.FindProperty("receiverSource").objectReferenceValue,
            "Phone must explicitly reference the IPhoneScanReceiver owner.");
    }

    [Test]
    public void CustomerPrefab_UsesNavigationStrategy_NotCrowdAvoidanceMonoBehaviour()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CustomerPrefabPath);
        NavigationMotor motor = prefab.GetComponent<NavigationMotor>();

        Assert.NotNull(motor);
        SerializedObject motorSerialized = new(motor);
        Assert.NotNull(
            motorSerialized.FindProperty("crowdAvoidanceStrategy").objectReferenceValue,
            "NavigationMotor must own an explicit CrowdAvoidanceStrategy asset.");
    }

    [Test]
    public void MigratedPickupPrefabs_ExposeHoldableCapability()
    {
        foreach (string prefabPath in MigratedHoldablePrefabPaths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.NotNull(prefab, $"Pickup prefab is missing: {prefabPath}");

            IHoldable holdable = null;
            foreach (MonoBehaviour component in prefab.GetComponents<MonoBehaviour>())
            {
                if (component is IHoldable candidate)
                {
                    holdable = candidate;
                    break;
                }
            }

            Assert.NotNull(
                holdable,
                $"{prefabPath} must expose IHoldable so pickup does not depend on the CanPick tag.");

            Assert.AreNotEqual(
                "CanPick",
                prefab.tag,
                $"{prefabPath} must not rely on the CanPick tag.");
        }
    }

    [Test]
    public void OrderBoxPrefab_ExposesScanCapability()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrderBoxPrefabPath);
        Assert.NotNull(prefab, "OrderBox prefab is missing.");

        WorldOrderBox worldBox = prefab.GetComponent<WorldOrderBox>();
        Assert.NotNull(
            worldBox,
            "OrderBox must contain its production WorldOrderBox component.");
        Assert.IsInstanceOf<IScanTarget>(worldBox,
            "WorldOrderBox must expose scanner capability directly.");
        Assert.IsInstanceOf<IHoldLifecycle>(worldBox,
            "WorldOrderBox must own its held-state lifecycle directly.");
    }

}
#endif
