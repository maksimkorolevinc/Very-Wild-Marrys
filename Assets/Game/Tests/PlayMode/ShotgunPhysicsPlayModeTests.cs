#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Debugging;
using GameFlow;
using Infrastructure.Unity.Player;
using Interaction;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;

public sealed class ShotgunPhysicsPlayModeTests
{
    private GameLifetimeScope scope;
    private GameSessionController session;
    private PlayerItemController items;
    private ResourceInventory resources;
    private RuntimeDebugActions debug;
    private ItemDefinition shotgunDef;
    private ResourceDefinition shotgunAmmo;

    [UnitySetUp]
    public IEnumerator Prepare()
    {
        Time.timeScale = 1f;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Game/Scenes/Game/Store.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        scope = Object.FindAnyObjectByType<GameLifetimeScope>();
        Assert.NotNull(scope);
        Assert.NotNull(scope.Container);
        session = scope.Container.Resolve<GameSessionController>();
        resources = scope.Container.Resolve<ResourceInventory>();
        items = Object.FindAnyObjectByType<PlayerItemController>();
        debug = scope.Container.Resolve<RuntimeDebugActions>();

        session.StartGame();
        debug.SetEncounterAutomatic(false);
        debug.SetEventAutomatic(false);
        debug.SetTruckAutomatic(false);
        debug.FreezeReputation(true);

        shotgunDef = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Content/Shotgun/Shotgun.asset");
        shotgunAmmo = AssetDatabase.LoadAssetAtPath<ResourceDefinition>("Assets/Game/Items/Content/Resources/ShotgunAmmo.asset");
        Assert.NotNull(shotgunDef);
        Assert.NotNull(shotgunAmmo);
        resources.Add(shotgunAmmo, 8, false);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        session?.ReturnToMainMenu();
        Time.timeScale = 1f;
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShotgunAdsZoomsAlignsSightsTightensSpreadAndRestoresOnReleaseAndPause()
    {
        var crosshair = Object.FindAnyObjectByType<CrosshairUI>();
        Assert.NotNull(crosshair);

        Assert.IsTrue(items.TryAcquire(shotgunDef));
        // Wait for intro fade-in & camera transition so HUD and Game View are fully live
        yield return new WaitForSeconds(1.5f);

        var view = Object.FindObjectsByType<ShotgunItemView>().First();
        var charCam = Object.FindObjectsByType<Unity.Cinemachine.CinemachineCamera>(FindObjectsInactive.Include)
            .First(c => c.name == "CharCam");
        float baseFov = charCam.Lens.FieldOfView;

        Assert.IsNotNull(items.CurrentAimState);
        Assert.IsNotNull(items.CurrentWeaponReticle);
        Assert.IsTrue(crosshair.IsWeaponReticleVisible, "Barrel cursor + spread ring must show when shotgun is equipped.");
        Assert.IsFalse(view.IsAiming);
        float hipSpreadPx = crosshair.CurrentSpreadRadiusPixels;

        // Hold RMB (SecondaryUse) -> enter ADS
        items.SecondaryUsePressed();
        yield return new WaitForSeconds(0.45f);

        Assert.IsTrue(view.IsAiming);
        Assert.Greater(view.AimProgress, 0.85f);
        Assert.Less(charCam.Lens.FieldOfView, baseFov - 8f, "ADS should noticeably zoom CharCam Cinemachine FOV.");
        float adsSpreadPx = crosshair.CurrentSpreadRadiusPixels;
        Assert.Less(adsSpreadPx, hipSpreadPx * 0.72f, "Spread ring should tighten significantly in ADS.");

        // Pause must release ADS cleanly
        session.PauseGame();
        yield return null;
        Assert.IsFalse(view.IsAiming);
        session.ResumeGame();
        yield return null;

        // Re-enter ADS then release normally
        items.SecondaryUsePressed();
        yield return new WaitForSeconds(0.25f);
        Assert.IsTrue(view.IsAiming);

        items.SecondaryUseReleased();
        yield return new WaitForSeconds(0.5f);
        Assert.IsFalse(view.IsAiming);
        Assert.Less(view.AimProgress, 0.1f);
        Assert.Greater(charCam.Lens.FieldOfView, baseFov - 3f, "Releasing ADS should restore CharCam FOV.");

        // Unequipping shotgun hides weapon barrel reticle
        items.UnequipCurrent();
        yield return new WaitForSeconds(0.35f);
        Assert.IsFalse(crosshair.IsWeaponReticleVisible, "Weapon barrel reticle must hide after unequipping shotgun.");
    }

    [UnityTest]
    public IEnumerator ShotgunFiresMultiPelletAggregatedHitAndMovesBarrelReticleWithRecoil()
    {
        var crosshair = Object.FindAnyObjectByType<CrosshairUI>();
        Assert.IsTrue(items.TryAcquire(shotgunDef));
        yield return new WaitForSeconds(1.5f);

        var view = Object.FindObjectsByType<ShotgunItemView>().First();
        var model = view.transform.Find("Shotgun");

        // Spawn a test target directly in front of CharCam (view.transform) at close range (3m)
        var targetGo = new GameObject("ShotgunTestTarget");
        targetGo.transform.position = view.transform.position + view.transform.forward * 3.0f;
        var col = targetGo.AddComponent<BoxCollider>();
        col.size = new Vector3(2.2f, 2.2f, 0.6f);
        var receiver = targetGo.AddComponent<SpyHitReceiver>();
        Physics.SyncTransforms();

        Vector3 preShotLocalPos = model.localPosition;
        Vector2 preShotCursor = crosshair.BarrelCursorAnchoredPosition;
        float preShotSpread = crosshair.CurrentSpreadRadiusPixels;
        int ammoBefore = resources.Count(shotgunAmmo);

        items.PrimaryUsePressed();
        yield return null;
        yield return null;
        yield return null;

        try
        {
            Assert.AreEqual(ammoBefore - 1, resources.Count(shotgunAmmo), "Should spend 1 shell.");
            Assert.AreEqual(1, receiver.HitCount, "All pellets hitting the same receiver should aggregate into 1 ReceiveHit call.");
            Assert.Greater(receiver.TotalDamage, 35f, "Close-range shotgun blast should deal heavy damage.");
            Assert.Less(model.localPosition.z, preShotLocalPos.z - 0.02f, "Spring recoil should kick shotgun model backward.");
            Assert.Greater(crosshair.BarrelCursorAnchoredPosition.y, preShotCursor.y + 8f,
                "Live barrel cursor should climb upward separately from center screen during recoil.");
            Assert.Greater(crosshair.CurrentSpreadRadiusPixels, preShotSpread + 3f,
                "Spread ring should bloom outward after firing.");
        }
        finally
        {
            Object.Destroy(targetGo);
        }

        // Wait for spring recovery
        yield return new WaitForSeconds(0.6f);
        Assert.Greater(model.localPosition.z, preShotLocalPos.z - 0.03f, "Spring recoil should recover back toward pose.");
    }

    [UnityTest]
    public IEnumerator ShotgunPullsBarrelBackNearWall()
    {
        var crosshair = Object.FindAnyObjectByType<CrosshairUI>();
        Assert.IsTrue(items.TryAcquire(shotgunDef));
        yield return new WaitForSeconds(0.25f);

        var view = Object.FindObjectsByType<ShotgunItemView>().First();
        var model = view.transform.Find("Shotgun");

        float openSpaceZ = model.localPosition.z;

        // Place a solid wall 0.45m in front of CharCam (view.transform), oriented perpendicular to view
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "ShotgunWallCheckTest";
        wall.transform.SetPositionAndRotation(
            view.transform.position + view.transform.forward * 0.45f,
            view.transform.rotation);
        wall.transform.localScale = new Vector3(3f, 3f, 0.2f);
        Physics.SyncTransforms();

        try
        {
            yield return new WaitForSeconds(0.3f);
            Assert.Less(model.localPosition.z, openSpaceZ - 0.12f, "Barrel should physically pull back when pressed near a wall.");
            Assert.Greater(crosshair.BarrelCursorAnchoredPosition.magnitude, 15f,
                "Live barrel cursor should deflect off-center when wall pushes the barrel aside.");
        }
        finally
        {
            Object.Destroy(wall);
        }
    }

    private sealed class SpyHitReceiver : MonoBehaviour, IHitReceiver
    {
        public int HitCount { get; private set; }
        public float TotalDamage { get; private set; }

        public void ReceiveHit(Hit hit)
        {
            HitCount++;
            TotalDamage += hit.Damage;
        }
    }
}
#endif
