#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Delivery.Drone;
using Economy;
using Interaction;
using Localization;
using NUnit.Framework;
using Orders;
using Shop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

public sealed class DroneDeliveryPlayModeTests : StorePlayModeFixture
{
    private const string CaptureDir = "Temp/DroneDeliveryVerify";

    [UnityTest]
    public IEnumerator PhoneShopCart_PaysStartsCountdownFliesDroneDropsCrateAndPopsItems()
    {
        Directory.CreateDirectory(CaptureDir);
        var originalLanguage = GameLocale.Language;
        GameLocale.SetLanguage(GameLanguage.Russian);

        var captureCamGo = new GameObject("DroneDeliveryCaptureCam");
        var captureCam = captureCamGo.AddComponent<Camera>();
        captureCam.fieldOfView = 46f;
        captureCam.nearClipPlane = 0.08f;
        captureCam.farClipPlane = 160f;
        captureCam.cullingMask = ~(1 << LayerMask.NameToLayer("Hold"));
        captureCam.enabled = false;

        try
        {
            var money = scope.Container.Resolve<IMoneyService>();
            var resources = scope.Container.Resolve<ResourceInventory>();
            var delivery = scope.Container.Resolve<DroneDeliveryService>();
            var phoneCtrl = Object.FindAnyObjectByType<PhoneController>();
            var shop = Object.FindAnyObjectByType<PhoneShopController>(FindObjectsInactive.Include);

            Assert.NotNull(money);
            Assert.NotNull(delivery, "DroneDeliveryService must be registered in GameLifetimeScope.");
            Assert.NotNull(phoneCtrl);
            Assert.NotNull(shop, "PhoneShopController must be attached to Phone.");
            Assert.NotNull(shop.Catalog, "PhoneShopController.Catalog must be assigned.");
            Assert.AreEqual(9, shop.Catalog.items.Count, "ShopCatalog must contain 9 deliverable items.");

            // Open phone & enter Shop
            phoneCtrl.Toggle();
            Assert.IsTrue(phoneCtrl.IsUsingPhone);
            shop.ShowShop();
            yield return null;

            // Add Ice Cream Crate (200) + Shotgun Shells (240) = 440 RUB
            shop.AddItem(0);
            shop.AddItem(3);
            Assert.AreEqual(2, shop.Cart.TotalItems);
            Assert.AreEqual(440, shop.Cart.TotalPrice);

            // Insufficient funds -> payment rejected
            money.Set(200);
            Assert.IsFalse(shop.TryPayCart(), "Checkout must fail when player has insufficient money.");
            Assert.AreEqual(200, money.Current);
            Assert.AreEqual(DroneDeliveryState.Idle, delivery.State);

            // Fund player & pay -> money deducted, cart cleared, 10s countdown starts!
            money.Set(600);
            Assert.IsTrue(shop.TryPayCart(), "Checkout must succeed when player has enough money.");
            Assert.AreEqual(160, money.Current);
            Assert.IsTrue(shop.Cart.IsEmpty);
            Assert.AreEqual(DroneDeliveryState.Countdown, delivery.State);
            Assert.Greater(delivery.CountdownRemaining, 8.5f);
            Assert.LessOrEqual(delivery.CountdownRemaining, 10.05f);

            var shopBanner = Reference<GameObject>(shop, "shopDeliveryBanner");
            Assert.IsTrue(shopBanner.activeSelf, "Countdown banner must appear on phone after paying.");

            GameLocale.SetLanguage(GameLanguage.English);
            yield return null;
            var shopBannerText = Reference<TMP_Text>(shop, "shopDeliveryText");
            StringAssert.Contains("Drone", shopBannerText.text);
            GameLocale.SetLanguage(GameLanguage.Russian);

            phoneCtrl.CancelPhone();

            // Verify Pause freezes delivery countdown
            float beforePause = delivery.CountdownRemaining;
            session.PauseGame();
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.AreEqual(beforePause, delivery.CountdownRemaining, 0.02f, "Pause must freeze drone countdown.");
            session.ResumeGame();

            // Fast-forward through 10s countdown until drone is Inbound along spline
            Time.timeScale = 8f;
            float guard = 0f;
            while (delivery.State == DroneDeliveryState.Countdown && guard < 10f)
            {
                yield return null;
                guard += Time.unscaledDeltaTime;
            }
            Assert.AreEqual(DroneDeliveryState.Inbound, delivery.State);
            Assert.NotNull(delivery.ActiveDrone);

            // Advance until drone drops crate
            guard = 0f;
            while ((delivery.ActiveCrates.Count == 0 || delivery.State == DroneDeliveryState.Inbound || delivery.State == DroneDeliveryState.Dropping) && guard < 10f)
            {
                yield return null;
                guard += Time.unscaledDeltaTime;
            }
            Assert.AreEqual(1, delivery.ActiveCrates.Count);
            var crate = delivery.ActiveCrates[0];
            Assert.IsNull(crate.GetComponent<WorldOrderBox>(), "Drone delivery crate must NOT have OrderId.");
            Assert.IsNull(crate.GetComponent<BoxHealth>(), "Drone delivery crate must NOT have BoxHealth.");

            guard = 0f;
            while (!crate.HasLanded && guard < 6f)
            {
                yield return null;
                guard += Time.unscaledDeltaTime;
            }
            Assert.IsTrue(crate.HasLanded);
            Assert.IsTrue(crate.CanInteract);
            Assert.AreEqual(InteractionAction.TakeSupplies, crate.Action);

            Time.timeScale = 1f;
            Vector3 cratePos = crate.transform.position;
            captureCamGo.transform.position = cratePos + new Vector3(2.4f, 1.55f, 2.2f);
            captureCamGo.transform.LookAt(cratePos + Vector3.up * 0.45f, Vector3.up);

            // Press F -> crate pops open and launches IceCreamSupply crate + ShotgunAmmoBox!
            Assert.IsTrue(crate.TryInteract());
            Assert.IsFalse(crate.CanInteract);
            yield return new WaitForSeconds(0.28f);
            CaptureCamera(captureCam, "04_crate_icecream_supply_and_ammo.png");

            Assert.AreEqual(2, delivery.SpawnedItems.Count);
            var spawnedIceCreamCrate = delivery.SpawnedItems
                .Select(go => go != null ? go.GetComponent<ItemSupply>() : null)
                .FirstOrDefault(s => s != null);
            Assert.NotNull(spawnedIceCreamCrate, "Ordered Ice Cream Crate (ItemSupply) must pop out of crate.");
            Assert.AreEqual(6, spawnedIceCreamCrate.Quantity);
            Assert.IsTrue(spawnedIceCreamCrate.CanInteract, "Spawned IceCreamSupply must be VContainer-injected and immediately usable.");

            var spawnedAmmoBox = delivery.SpawnedItems
                .Select(go => go != null ? go.GetComponent<ResourcePickup>() : null)
                .FirstOrDefault(p => p != null);
            Assert.NotNull(spawnedAmmoBox, "Ordered ShotgunAmmoBox (ResourcePickup) must pop out of crate.");
            Assert.AreEqual("ShotgunAmmo", spawnedAmmoBox.Resource.name);
            Assert.IsTrue(spawnedAmmoBox.CanInteract, "Spawned ShotgunAmmoBox must be VContainer-injected and usable.");

            int ammoBefore = resources.Count(spawnedAmmoBox.Resource);
            Assert.IsTrue(spawnedAmmoBox.TryInteract(), "Pressing F on ShotgunAmmoBox must add +6 shells.");
            Assert.AreEqual(Mathf.Min(spawnedAmmoBox.Resource.Capacity, ammoBefore + 6), resources.Count(spawnedAmmoBox.Resource));
            yield return null;
            Assert.IsTrue(spawnedAmmoBox == null, "Consumed ShotgunAmmoBox must destroy itself cleanly.");

            // Session stop / reset must clean up crates & spawned items cleanly
            session.ReturnToMainMenu();
            yield return null;
            Assert.AreEqual(DroneDeliveryState.Idle, delivery.State);
            Assert.AreEqual(0, delivery.ActiveCrates.Count);
            Assert.AreEqual(0, delivery.SpawnedItems.Count);
        }
        finally
        {
            Time.timeScale = 1f;
            GameLocale.SetLanguage(originalLanguage);
            Object.Destroy(captureCamGo);
        }
    }

    [UnityTest]
    public IEnumerator ShotgunAmmo_ConsumesShellsBlocksWhenEmptyAndRefillsFromAmmoBox()
    {
        var resources = scope.Container.Resolve<ResourceInventory>();
        var ammo = AssetDatabase.LoadAssetAtPath<ResourceDefinition>("Assets/Game/Items/Content/Resources/ShotgunAmmo.asset");
        var shotgunDef = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Content/Shotgun/Shotgun.asset");
        var ammoBoxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Items/Content/Shotgun/ShotgunAmmoBox.prefab");
        Assert.NotNull(ammo);
        Assert.NotNull(shotgunDef);
        Assert.NotNull(ammoBoxPrefab);

        // Player starts shift with 4/12 shells and HUD shows "4/12"
        Assert.AreEqual(4, resources.Count(ammo), "Player should start shift with 4 shotgun shells.");
        var ammoHudLabel = GameObject.Find("Canvas/In game/General Gameplay/Shotgun Ammo Counter/Ammo Amount Text")?.GetComponent<TMP_Text>();
        Assert.NotNull(ammoHudLabel, "Shotgun Ammo Counter HUD label must exist.");
        Assert.AreEqual("4/12", ammoHudLabel.text);

        // Equip shotgun & fire all 4 shells
        Assert.IsTrue(items.TryAcquire(shotgunDef));
        var equipped = Object.FindObjectsByType<EquippedItem>().Single(e => e.GetComponent<HitscanUseStrategy>() != null);
        for (int shot = 0; shot < 4; shot++)
        {
            items.PrimaryUsePressed();
            equipped.Tick(0.25f);
        }
        Assert.AreEqual(0, resources.Count(ammo), "Firing 4 times must deplete all 4 starting shells.");
        Assert.AreEqual("0/12", ammoHudLabel.text, "HUD must show 0/12 when out of shells.");

        // 5th shot at 0 ammo -> blocked (remains 0)
        items.PrimaryUsePressed();
        Assert.AreEqual(0, resources.Count(ammo));

        // Pick up a ShotgunAmmoBox (+6 shells) -> refills to 6/12 & allows firing again!
        var boxGo = scope.Container.Instantiate(ammoBoxPrefab, Vector3.zero, Quaternion.identity);
        var pickup = boxGo.GetComponent<ResourcePickup>();
        Assert.IsTrue(pickup.CanInteract);
        Assert.IsTrue(pickup.TryInteract());
        Assert.AreEqual(6, resources.Count(ammo));
        Assert.AreEqual("6/12", ammoHudLabel.text);
        yield return null;
        Assert.IsTrue(boxGo == null, "Consumed ammo box must destroy itself.");

        // Advance past dry-fire cooldown & fire 1 shell -> 5/12
        equipped.Tick(0.35f);
        items.PrimaryUsePressed();
        Assert.AreEqual(5, resources.Count(ammo));
        Assert.AreEqual("5/12", ammoHudLabel.text);

        // At full 12/12 capacity, ammo box must NOT be wasted
        resources.Add(ammo, 12, fillToCapacity: true);
        Assert.AreEqual("12/12", ammoHudLabel.text);
        var fullBoxGo = scope.Container.Instantiate(ammoBoxPrefab, Vector3.zero, Quaternion.identity);
        try
        {
            Assert.IsFalse(fullBoxGo.GetComponent<ResourcePickup>().CanInteract, "Full ammo must prevent wasting an extra ammo box.");
        }
        finally
        {
            if (fullBoxGo != null) Object.Destroy(fullBoxGo);
        }
    }

    private static void CaptureCamera(Camera cam, string fileName)
    {
        int w = 960;
        int h = 540;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(CaptureDir, fileName), tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = prevActive;
        Object.Destroy(tex);
        rt.Release();
        Object.Destroy(rt);
    }
}
#endif
