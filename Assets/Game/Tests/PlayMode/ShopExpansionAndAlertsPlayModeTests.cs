#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Actors;
using Economy;
using GameFlow;
using Infrastructure.Unity.Player;
using Infrastructure.Unity.Surveillance;
using Interaction;
using Localization;
using NUnit.Framework;
using Shop;
using TMPro;
using UI.Hud;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

public sealed class ShopExpansionAndAlertsPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator PhoneShopCatalog_HasAll9ItemsWithValidPrefabsAndPagination()
    {
        var shop = Object.FindAnyObjectByType<PhoneShopController>(FindObjectsInactive.Include);
        var phoneCtrl = Object.FindAnyObjectByType<PhoneController>();
        Assert.NotNull(shop);
        Assert.NotNull(phoneCtrl);
        Assert.NotNull(shop.Catalog);
        Assert.AreEqual(9, shop.Catalog.items.Count, "ShopCatalog should contain all 9 offers.");

        for (int i = 0; i < shop.Catalog.items.Count; i++)
        {
            var offer = shop.Catalog.items[i];
            Assert.NotNull(offer, $"Offer {i} must not be null.");
            Assert.NotNull(offer.DeliveryPrefab, $"Offer '{offer.name}' must have a valid DeliveryPrefab.");
            Assert.Greater(offer.price, 0, $"Offer '{offer.name}' must have positive price.");
        }

        phoneCtrl.Toggle();
        shop.ShowShop();
        yield return null;

        Assert.AreEqual(3, shop.PageCount, "9 offers across 4 rows should form 3 pages.");
        Assert.AreEqual(0, shop.CurrentPage);

        // Navigate to Page 2 (Scanner, Boombox, Door Padlock, Light Bulbs)
        shop.NextPage();
        Assert.AreEqual(1, shop.CurrentPage);
        shop.AddItem(0); // Scanner (250)
        shop.AddItem(2); // Door Padlock (180)
        Assert.AreEqual(2, shop.Cart.TotalItems);
        Assert.AreEqual(430, shop.Cart.TotalPrice);

        // Navigate to Page 3 (Energy Drink = 120)
        shop.NextPage();
        Assert.AreEqual(2, shop.CurrentPage);
        shop.AddItem(0); // Energy Drink (120)
        Assert.AreEqual(3, shop.Cart.TotalItems);
        Assert.AreEqual(550, shop.Cart.TotalPrice);

        // PrevPage goes back cleanly
        shop.PrevPage();
        Assert.AreEqual(1, shop.CurrentPage);

        phoneCtrl.Toggle();
    }

    [UnityTest]
    public IEnumerator EnergyDrink_Grants5MinuteSpeedBoostPostProcessingAndBottomHudBadge()
    {
        var items = scope.Container.Resolve<PlayerItemController>();
        var buffService = scope.Container.Resolve<PlayerSpeedBuffService>();
        var motor = Object.FindAnyObjectByType<PlayerMotor>();
        var hud = Object.FindAnyObjectByType<SpeedBuffHudView>(FindObjectsInactive.Include);
        var session = scope.Container.Resolve<GameSessionController>();
        var energyDef = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            "Assets/Game/Items/Content/EnergyDrink/EnergyDrink.asset");

        Assert.NotNull(items);
        Assert.NotNull(buffService);
        Assert.NotNull(motor);
        Assert.NotNull(hud);
        Assert.NotNull(energyDef);

        float baseMaxSpeed = motor.maxSpeed;
        Assert.AreEqual(baseMaxSpeed, motor.EffectiveMaxSpeed, 0.001f);
        Assert.IsFalse(buffService.IsActive);
        Assert.IsFalse(hud.IsVisible);

        // Verify EnergyDrinkPickup is enlarged (>= 0.45m) and carryable with E (IHoldable.CanHold) as well as usable with F!
        var energyPickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Game/Items/Content/EnergyDrink/EnergyDrinkPickup.prefab");
        Assert.NotNull(energyPickupPrefab);
        var spawnedCan = Object.Instantiate(energyPickupPrefab, new Vector3(0f, 1.5f, 0f), Quaternion.identity);
        try
        {
            var canPickup = spawnedCan.GetComponent<EquipmentPickup>();
            Assert.NotNull(canPickup);
            Assert.IsTrue(canPickup.CanEquip, "EnergyDrinkPickup must be usable with F.");
            Assert.IsTrue(canPickup.CanHold, "EnergyDrinkPickup must be pickable/carryable with E.");
            var canRenderer = spawnedCan.GetComponentInChildren<Renderer>();
            Assert.NotNull(canRenderer);
            Assert.GreaterOrEqual(canRenderer.bounds.size.y, 0.45f, "EnergyDrinkPickup must be visibly sized (>=0.45m).");
        }
        finally
        {
            Object.DestroyImmediate(spawnedCan);
        }

        // Verify all new Equipped prefabs render on the Hold layer (zero Motion Blur!)
        int holdLayer = LayerMask.NameToLayer("Hold");
        foreach (string eqPath in new[] {
            "Assets/Game/Items/Content/EnergyDrink/EnergyDrinkEquipped.prefab",
            "Assets/Game/Items/Content/Padlock/DoorPadlockEquipped.prefab",
            "Assets/Game/Items/Content/Lollipop/LollipopEquipped.prefab",
            "Assets/Game/Items/Content/IceCream/IceCreamEquipped.prefab" })
        {
            var eqPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(eqPath);
            Assert.NotNull(eqPrefab, $"Missing equipped prefab {eqPath}");
            foreach (var r in eqPrefab.GetComponentsInChildren<Renderer>(true))
                Assert.AreEqual(holdLayer, r.gameObject.layer, $"{eqPrefab.name}/{r.name} must be on Hold layer to prevent Motion Blur.");
        }

        // Drink Energy Drink
        Assert.IsTrue(items.TryAcquire(energyDef), "Player must be able to acquire Energy Drink.");
        Assert.IsTrue(items.IsHandLocked, "Drinking Energy Drink must lock hand until finished.");

        // Advance time until drink completes (~1.8s)
        float prevScale = Time.timeScale;
        Time.timeScale = 4f;
        try
        {
            float waited = 0f;
            while (items.HasEquippedItem && waited < 2f)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
        }
        finally
        {
            Time.timeScale = prevScale;
        }

        Assert.IsFalse(items.HasEquippedItem, "Energy Drink should finish and clear hands.");
        Assert.IsTrue(buffService.IsActive, "Speed buff must activate after drinking Energy Drink.");
        Assert.Greater(buffService.RemainingSeconds, 290f, "Speed buff duration must be 5 minutes (300s).");
        Assert.LessOrEqual(buffService.RemainingSeconds, 300.05f);
        Assert.AreEqual(baseMaxSpeed, motor.maxSpeed, 0.001f, "Raw PlayerMotor.maxSpeed must never be mutated (AR13).");
        Assert.Greater(motor.EffectiveMaxSpeed, baseMaxSpeed * 1.4f, "EffectiveMaxSpeed must reflect speed boost.");

        // Wait a few frames for URP Volume weight & HUD badge to become visible
        for (int i = 0; i < 12; i++) yield return null;
        Assert.Greater(buffService.CurrentVolumeWeight, 0.25f, "Isolated EnergyBoostVolume must blend in.");
        Assert.IsTrue(hud.IsVisible, "Bottom SpeedBuffHudView must be visible while buff is active.");

        // Verify Pause freezes buff timer
        session.PauseGame();
        float frozenRemaining = buffService.RemainingSeconds;
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.AreEqual(frozenRemaining, buffService.RemainingSeconds, 0.02f, "Buff timer must freeze during Pause.");
        session.ResumeGame();

        // Verify StopSession clears speed modifier, volume weight, and HUD cleanly
        session.ReturnToMainMenu();
        yield return null;
        Assert.IsFalse(buffService.IsActive);
        Assert.AreEqual(baseMaxSpeed, motor.EffectiveMaxSpeed, 0.001f);
        Assert.AreEqual(0f, buffService.CurrentVolumeWeight, 0.001f);
        Assert.IsFalse(hud.IsVisible);
    }

    [UnityTest]
    public IEnumerator IceCream_CannotBeInterruptedOrCancelledWhileEating()
    {
        var items = scope.Container.Resolve<PlayerItemController>();
        var supplies = Object.FindObjectsByType<ItemSupply>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var iceCreamSupply = supplies.FirstOrDefault(s =>
        {
            var def = Reference<ItemDefinition>(s, "item");
            return def != null && def.Id == "ice_cream";
        });
        Assert.NotNull(iceCreamSupply, "IceCreamSupply must exist in Store.unity.");

        int initialQty = iceCreamSupply.Quantity;
        Assert.GreaterOrEqual(initialQty, 2);

        // Start eating first ice cream
        Assert.IsTrue(iceCreamSupply.TryInteract(), "Should start eating first ice cream.");
        Assert.AreEqual(initialQty - 1, iceCreamSupply.Quantity);
        Assert.IsTrue(items.HasEquippedItem);
        Assert.IsTrue(items.IsHandLocked, "Eating ice cream must lock hands (uninterruptible).");

        // Attempt to interrupt by taking a second ice cream -> MUST be rejected without consuming crate!
        Assert.IsFalse(iceCreamSupply.TryInteract(), "Eating ice cream must NOT be interruptible by eating another.");
        Assert.AreEqual(initialQty - 1, iceCreamSupply.Quantity, "Rejected second ice cream must NOT consume crate stock.");

        // Attempt to cancel via UnequipCurrent or GrabPressed/ReleaseThrow -> MUST stay active!
        items.UnequipCurrent();
        items.GrabPressed(true);
        items.ReleaseThrow();
        yield return null;
        Assert.IsTrue(items.HasEquippedItem, "Ice cream must remain equipped and uncancelled.");
        Assert.IsTrue(items.IsHandLocked);
    }

    [UnityTest]
    public IEnumerator LollipopPack_HasLimitedStockOf10AndLollipopPlaysLickingAnimation()
    {
        var resources = scope.Container.Resolve<ResourceInventory>();
        var items = scope.Container.Resolve<PlayerItemController>();
        var session = scope.Container.Resolve<GameSessionController>();
        var lollipopDef = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            "Assets/Game/Items/Content/Lollipop/Lollipop.asset");
        var pack = Object.FindObjectsByType<ResourcePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(p => p.Resource != null && p.Resource.name.Contains("Lollipop"));

        Assert.NotNull(pack, "LollipopPack ResourcePickup must exist in Store.unity.");
        Assert.NotNull(lollipopDef);
        Assert.IsTrue(pack.HasLimitedStock, "LollipopPack must have limited stock enabled.");
        Assert.AreEqual(10, pack.RemainingStock, "LollipopPack must start with 10 lollipops.");

        // Drain player's lollipop bank to 0, then refill from pack: 0 -> 6 leaves 4 in pack
        while (resources.Count(pack.Resource) > 0)
            resources.TrySpend(pack.Resource, 1);

        Assert.IsTrue(pack.CanInteract);
        Assert.IsTrue(pack.TryInteract());
        Assert.AreEqual(6, resources.Count(pack.Resource));
        Assert.AreEqual(4, pack.RemainingStock, "Taking 6 from a 10-stock pack must leave 4 remaining.");

        // Equip lollipop and confirm procedural licking animation runs & moves pivot!
        Assert.IsTrue(items.TryAcquire(lollipopDef), "Should equip lollipop.");
        var lickView = Object.FindAnyObjectByType<LollipopLickItemView>();
        Assert.NotNull(lickView, "LollipopEquipped must use LollipopLickItemView.");
        Transform pivot = Reference<Transform>(lickView, "animatedPivot");
        Assert.NotNull(pivot);
        Vector3 pos0 = pivot.localPosition;
        Quaternion rot0 = pivot.localRotation;

        yield return new WaitForSeconds(0.32f);
        Assert.Greater(lickView.Elapsed, 0.2f, "Licking animation elapsed time must advance.");
        bool moved = Vector3.Distance(pos0, pivot.localPosition) > 0.005f || Quaternion.Angle(rot0, pivot.localRotation) > 1f;
        Assert.IsTrue(moved, "Lollipop pivot must animate visibly during sucking/licking.");

        // Spend 4 more from player bank, bypass cooldown, take last 4 -> pack hits 0 & disables interaction
        while (resources.Count(pack.Resource) > 2)
            resources.TrySpend(pack.Resource, 1);
        SetField(pack, "availableAt", 0f);

        Assert.IsTrue(pack.CanInteract);
        Assert.IsTrue(pack.TryInteract());
        Assert.AreEqual(6, resources.Count(pack.Resource));
        Assert.AreEqual(0, pack.RemainingStock, "Pack must now be empty (0 remaining).");
        Assert.IsFalse(pack.CanInteract, "Empty pack must no longer be interactable.");

        // Next session start restores stock to 10 via ISessionResettable
        session.ReturnToMainMenu();
        session.StartGame();
        yield return null;
        Assert.AreEqual(10, pack.RemainingStock, "Starting a new session must restore pack stock to 10.");
    }

    [UnityTest]
    public IEnumerator UniversalDoorPadlock_CanBeAttachedToAnyDoorAndBlocksOpeningUntilUnlocked()
    {
        var padlockService = scope.Container.Resolve<DoorPadlockService>();
        var session = scope.Container.Resolve<GameSessionController>();
        var attachedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Game/Items/Content/Padlock/DoorPadlockAttached.prefab");
        var doors = Object.FindObjectsByType<Door>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        Assert.NotNull(padlockService);
        Assert.NotNull(attachedPrefab);
        Assert.GreaterOrEqual(doors.Length, 2);

        // Pick a normal door (not already locked) — e.g. Toilet_Door or Door_1
        Door targetDoor = doors.FirstOrDefault(d => !d.IsLocked && d.name.Contains("Door_1")) ?? doors.First(d => !d.IsLocked);
        Collider col = targetDoor.GetComponentInChildren<Collider>();
        Assert.NotNull(col);

        // Attach padlock to this door
        Assert.IsTrue(padlockService.TryAttach(targetDoor, attachedPrefab, col.bounds.center, Vector3.forward, out var attachment));
        Assert.NotNull(attachment);
        Assert.IsTrue(targetDoor.IsLocked, "Attached padlock must lock the door.");
        Assert.IsFalse(targetDoor.CanInteract, "Locked door must reject normal open interaction.");
        Assert.IsFalse(padlockService.CanAttach(targetDoor), "Cannot attach a second padlock to the same door.");
        Assert.AreEqual(InteractionAction.Unlock, attachment.Action);

        // Verify NavMeshObstacle is carving while locked
        var obstacle = Object.FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(o => o.name.Contains($"PadlockObstacle_{targetDoor.name}"));
        Assert.NotNull(obstacle, "DoorPadlockAttachment must spawn a carving NavMeshObstacle.");
        Assert.IsTrue(obstacle.enabled && obstacle.carving);

        // Press F on padlock -> unlocks door & disables NavMeshObstacle
        Assert.IsTrue(attachment.TryInteract());
        Assert.IsFalse(targetDoor.IsLocked);
        Assert.IsFalse(obstacle.enabled);
        Assert.AreEqual(InteractionAction.Lock, attachment.Action);

        // Press F again -> relocks door
        Assert.IsTrue(attachment.TryInteract());
        Assert.IsTrue(targetDoor.IsLocked);
        Assert.IsTrue(obstacle.enabled);

        // Session reset removes runtime padlock & unlocks door cleanly
        session.ReturnToMainMenu();
        yield return null;
        Assert.AreEqual(0, padlockService.ActivePadlockCount);
        Assert.IsFalse(targetDoor.IsLocked, "Door must be unlocked after session reset.");
    }

    [UnityTest]
    public IEnumerator ThiefInWarehouseCameraZone_TriggersHudMotionAlertAndClearsOnExit()
    {
        var alertView = Object.FindAnyObjectByType<WarehouseMotionAlertView>(FindObjectsInactive.Include);
        var warehouseCam = Object.FindObjectsByType<CameraController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.AlertOnIntruder);
        var thiefPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Actors/Content/Thief.prefab");

        Assert.NotNull(alertView, "WarehouseMotionAlertView must exist in Store.unity.");
        Assert.NotNull(warehouseCam, "Warehouse CameraController must have alertOnIntruder=true.");
        Assert.NotNull(thiefPrefab, "Thief.prefab must exist.");
        Assert.IsFalse(alertView.IsAlertVisible, "Alert must start hidden when no thief is in warehouse.");

        // Place an injected thief inside the warehouse camera zone bounds
        Collider zoneCol = warehouseCam.Zones[0].GetComponent<Collider>();
        Assert.NotNull(zoneCol);
        Vector3 insideWarehouse = new(zoneCol.bounds.center.x, zoneCol.bounds.min.y + 0.2f, zoneCol.bounds.center.z);
        var thiefInstance = scope.Container.Instantiate(thiefPrefab, insideWarehouse, Quaternion.identity);
        try
        {
            // Force immediate check
            Assert.IsTrue(warehouseCam.EvaluateIntruderPresence(), "Warehouse camera must detect thief inside its zone.");
            yield return null;
            Assert.IsTrue(alertView.IsAlertVisible, "WarehouseMotionAlertView must show motion alert when thief enters warehouse.");

            // Move thief outside warehouse zone -> alert clears cleanly
            thiefInstance.transform.position = new Vector3(0f, 0f, 50f);
            Assert.IsFalse(warehouseCam.EvaluateIntruderPresence(), "Warehouse camera must clear when thief leaves.");
            yield return null;
            Assert.IsFalse(alertView.IsAlertVisible, "WarehouseMotionAlertView must hide once thief exits warehouse.");
        }
        finally
        {
            if (thiefInstance != null) Object.DestroyImmediate(thiefInstance);
            warehouseCam.ClearIntruderAlert();
        }
    }

    private static void SetField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(
            fieldName,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        Assert.NotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }
}
#endif
