#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Infrastructure.Unity.Player;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

public sealed class DiplomaConsumablesPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator LollipopPack_RefillsPlayerBankUpdatesHudAndEquips()
    {
        var resources = scope.Container.Resolve<ResourceInventory>();
        var pickup = Object.FindAnyObjectByType<ResourcePickup>();
        Assert.NotNull(pickup, "LollipopPack ResourcePickup must exist in Store.unity.");
        Assert.IsTrue(pickup.CanInteract, "LollipopPack must be interactable (F) after VContainer injection.");

        var lollipops = pickup.Resource;
        Assert.NotNull(lollipops);
        Assert.AreEqual(0, resources.Count(lollipops));

        Assert.IsTrue(pickup.TryInteract(), "F interaction on LollipopPack must refill the lollipop bank.");
        Assert.AreEqual(lollipops.Capacity, resources.Count(lollipops));

        var counterLabel = GameObject.Find("Canvas/In game/General Gameplay/Cigarette Counter/Cig Amount Text")?.GetComponent<TMP_Text>();
        Assert.NotNull(counterLabel);
        Assert.AreEqual(lollipops.Capacity.ToString(), counterLabel.text, "HUD counter must reflect refilled lollipops.");

        var input = Object.FindAnyObjectByType<PlayerItemInput>();
        Assert.NotNull(input);
        var boundItem = new SerializedObject(input).FindProperty("itemActions").GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue as ItemDefinition;
        Assert.NotNull(boundItem, "PlayerItemInput[0].item must be bound to Lollipop.asset.");
        Assert.AreEqual(lollipops, boundItem.Resource);

        Assert.IsTrue(items.TryAcquire(boundItem), "Player must be able to consume a lollipop from the bank.");
        Assert.AreEqual(lollipops.Capacity - 1, resources.Count(lollipops));
        Assert.AreEqual((lollipops.Capacity - 1).ToString(), counterLabel.text);
        yield return null;
    }

    [UnityTest]
    public IEnumerator IceCreamSupply_ProgressesBiteStagesEmitsCrumbsAndVanishesWithoutDrop()
    {
        var stress = Object.FindAnyObjectByType<PlayerStress>();
        Assert.NotNull(stress);
        stress.SetDebugFrozen(false);

        var supply = Object.FindAnyObjectByType<ItemSupply>();
        Assert.NotNull(supply, "IceCreamSupply must exist in Store.unity.");
        Assert.IsTrue(supply.CanInteract);
        int initialQty = supply.Quantity;
        int pickupsBefore = Object.FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include).Length;

        stress.DebugSetStress(80f);
        Assert.IsTrue(supply.TryInteract(), "Taking an ice cream cone from IceCreamSupply must succeed.");
        Assert.AreEqual(initialQty - 1, supply.Quantity);
        Assert.IsTrue(items.HasEquippedItem);

        var equipped = Object.FindObjectsByType<EquippedItem>().Single(e => e.GetComponent<BiteConsumableItemView>() != null);
        var view = equipped.GetComponent<BiteConsumableItemView>();
        var so = new SerializedObject(view);
        var stagesProp = so.FindProperty("biteStages");
        Assert.AreEqual(4, stagesProp.arraySize);
        var stages = Enumerable.Range(0, 4).Select(i => stagesProp.GetArrayElementAtIndex(i).objectReferenceValue as GameObject).ToArray();
        var crumbs = so.FindProperty("crumbParticles").objectReferenceValue as ParticleSystem;
        Assert.NotNull(crumbs);

        // Stage 0 active initially
        Assert.IsTrue(stages[0].activeSelf && !stages[1].activeSelf);

        // Advance past Bite 1 (0.72s) -> Stage 1 + crumbs emitted
        equipped.Tick(0.80f);
        Assert.IsTrue(!stages[0].activeSelf && stages[1].activeSelf, "Bite 1 should show Stage1_Bite1.");
        Assert.Greater(crumbs.particleCount, 0, "Toon crumbs should burst on Bite 1.");

        // Advance past Bite 2 (1.52s) -> Stage 2
        equipped.Tick(0.80f);
        Assert.IsTrue(!stages[1].activeSelf && stages[2].activeSelf, "Bite 2 should show Stage2_Bite2.");

        // Advance past Bite 3 (2.32s) -> Stage 3
        equipped.Tick(0.80f);
        Assert.IsTrue(!stages[2].activeSelf && stages[3].activeSelf, "Bite 3 should show Stage3_Bite3.");

        // Advance to completion (> 3.53s) -> all stages hidden, stress relieved, ZERO world pickup dropped!
        equipped.Tick(1.40f);
        yield return null;
        foreach (var s in stages) Assert.IsFalse(s.activeSelf, "All cone stages must hide once fully eaten.");
        Assert.Less(stress.CurrentStress, 15f, "Eating ice cream must relieve stress.");
        Assert.IsFalse(items.HasEquippedItem, "Hand must be free after eating ice cream.");
        int pickupsAfter = Object.FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include).Length;
        Assert.AreEqual(pickupsBefore, pickupsAfter, "Eaten ice cream cone must vanish cleanly with zero dropped world leftover.");
    }
}
#endif
