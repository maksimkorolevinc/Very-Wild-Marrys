#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Actors;
using Core;
using DG.Tweening;
using Infrastructure.Unity;
using Infrastructure.Unity.Input;
using Interaction;
using NUnit.Framework;
using Orders;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using VContainer;
using WorldCleaning;
using Object = UnityEngine.Object;

public sealed class CleaningPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator CleaningPreservesAChargeFallbacksPauseReleaseAndCompletion()
    {
        var tool = new GameObject("Cleaning fallback lifecycle");
        var use = tool.AddComponent<CleaningUseStrategy>(); var charge = tool.AddComponent<CleaningTestChargeStrategy>();
        var authoring = new SerializedObject(use); authoring.FindProperty("fallbackUse").objectReferenceValue = charge;
        authoring.ApplyModifiedPropertiesWithoutUndo();
        use.Construct(null, scope.Container.Resolve<IHandsUseAvailability>());
        try
        {
            use.Activate(); use.UsePressed(); use.Tick(0.2f); Assert.AreEqual(0.2f, charge.Charge, 0.001f);
            use.SetPaused(true); use.Tick(10f); Assert.AreEqual(0.2f, charge.Charge, 0.001f);
            use.SetPaused(false); use.Tick(0.35f); use.UseReleased();
            Assert.IsTrue(use.IsComplete, "A successfully released charged fallback must retain its completion contract.");
            use.CancelUse(); Assert.AreEqual(0f, charge.Charge); Assert.IsFalse(use.IsComplete);
            yield return null;
        }
        finally { Object.Destroy(tool); }
    }

    [UnityTest]
    public IEnumerator HoldingTheMouseCleansTheRealDecalAndReleasePreservesProgress()
    {
        yield return new WaitForSecondsRealtime(2.2f);
        var patch = InitialPatch(); var camera = AimAt(patch); var mouse = MouseForBroom();
        try
        {
            yield return null; yield return null;
            var look = camera.GetComponent<PlayerLookDetector>();
            Assert.AreSame(patch, look.CurrentCleanable, "The real ray must recognize the authored floor trigger.");
            Assert.IsFalse(look.IsLookingAtInteractable, "Dirt is used with the broom, not the F command.");
            var hud = Object.FindAnyObjectByType<CleaningProgressView>();
            Assert.Greater(Reference<CanvasGroup>(hud, "prompt").alpha, 0.9f);
            yield return Capture("Cleaning-Hint");
            Press(mouse); yield return new WaitForSeconds(0.7f);
            Assert.Greater(patch.Progress, 0.15f); Assert.Less(patch.Progress, 0.5f);
            Assert.IsTrue(hud.IsShowingProgress); Assert.AreEqual(patch.Progress, hud.Progress, 0.04f);
            AssertGraphicDraws(Reference<ProgressRingGraphic>(hud, "progress"));
            Assert.AreEqual(1f - patch.Progress, patch.GetComponent<DecalProjector>().fadeFactor, 0.001f);
            var view = Object.FindAnyObjectByType<BroomItemView>(); var pivot = Reference<Transform>(view, "sweepPivot");
            Assert.IsTrue(DOTween.IsTweening(pivot), "The broom must own a real back-and-forth tween.");
            Vector3 sweepStart = pivot.localPosition; float swept = 0f;
            float sweepDeadline = Time.time + 0.3f;
            while (Time.time < sweepDeadline)
            {
                yield return null; swept = Mathf.Max(swept, Vector3.Distance(sweepStart, pivot.localPosition));
            }
            Assert.Greater(swept, 0.06f, "Verify motion over time rather than one potentially resting point of the yoyo cycle.");
            yield return Capture("Cleaning-Progress");
            Release(mouse); float saved = patch.Progress;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(saved, patch.Progress, 0.0001f); Assert.IsFalse(hud.IsShowingProgress);
            Assert.IsFalse(DOTween.IsTweening(pivot)); Assert.AreEqual(Vector3.zero, pivot.localPosition);
            Press(mouse); yield return new WaitForSeconds(0.2f);
            Assert.Greater(patch.Progress, saved);
            camera.transform.rotation = Quaternion.Euler(0, 90, 0);
            yield return null; yield return null; saved = patch.Progress;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(saved, patch.Progress, 0.0001f, "Looking away must keep already cleaned progress.");
            AimAt(patch); yield return null; yield return null;
            Assert.GreaterOrEqual(patch.Progress, saved, "Looking back must use the same patch's saved progress.");
        }
        finally { Release(mouse); InputSystem.RemoveDevice(mouse); }
    }

    [UnityTest]
    public IEnumerator PauseHandBlockingAndDroppingTheBroomStopCleaningWithoutResettingDirt()
    {
        yield return new WaitForSecondsRealtime(2.2f);
        var patch = InitialPatch(); AimAt(patch); var mouse = MouseForBroom();
        var router = Object.FindAnyObjectByType<PlayerInputRouter>(); var blocker = new object();
        try
        {
            yield return null; yield return null; Press(mouse); yield return new WaitForSeconds(0.4f);
            Assert.Greater(patch.Progress, 0.05f);
            session.PauseGame(); float saved = patch.Progress;
            var pivot = Reference<Transform>(Object.FindAnyObjectByType<BroomItemView>(), "sweepPivot");
            Vector3 pausedPose = pivot.localPosition;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(saved, patch.Progress, 0.0001f); Assert.AreEqual(pausedPose, pivot.localPosition);
            Release(mouse); session.ResumeGame(); yield return null; Press(mouse);
            yield return new WaitForSeconds(0.2f); Assert.Greater(patch.Progress, saved);
            router.SetHandsBlocked(blocker, true); yield return null; saved = patch.Progress;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(saved, patch.Progress, 0.0001f);
            Assert.IsFalse(Object.FindAnyObjectByType<CleaningProgressView>().IsShowingProgress);
            router.SetHandsBlocked(blocker, false); Release(mouse); yield return null; Press(mouse);
            yield return new WaitForSeconds(0.2f); Assert.Greater(patch.Progress, saved);
            items.UnequipCurrent(); saved = patch.Progress;
            yield return null; yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(saved, patch.Progress, 0.0001f);
            var hud = Object.FindAnyObjectByType<CleaningProgressView>();
            Assert.IsFalse(hud.IsShowingProgress); Assert.AreEqual(0f, Reference<CanvasGroup>(hud, "prompt").alpha);
            Assert.IsFalse(DOTween.IsTweening(pivot));
        }
        finally { router.SetHandsBlocked(blocker, false); Release(mouse); InputSystem.RemoveDevice(mouse); }
    }

    [UnityTest]
    public IEnumerator CompletionShowsOneAnimatedCheckmarkAndTheNextSessionResetsTheScenePatch()
    {
        yield return new WaitForSecondsRealtime(2.2f);
        var patch = InitialPatch(); AimAt(patch); var mouse = MouseForBroom();
        var success = Object.FindAnyObjectByType<ActionFeedbackView>();
        try
        {
            yield return null; yield return null; Press(mouse);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (patch.CanClean && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(patch.CanClean); Assert.AreEqual(1f, patch.Progress);
            Assert.AreEqual(0f, patch.GetComponent<DecalProjector>().fadeFactor);
            Assert.IsFalse(patch.gameObject.activeSelf); Assert.AreEqual(1, success.ShowCount);
            Assert.IsTrue(success.IsVisible); Assert.IsFalse(Object.FindAnyObjectByType<CleaningProgressView>().IsShowingProgress);
            yield return new WaitForSecondsRealtime(0.3f); yield return Capture("Cleaning-Success");
            Assert.IsFalse(patch.Clean(100f)); Assert.AreEqual(1, success.ShowCount);
            yield return new WaitForSecondsRealtime(1.2f); Assert.IsFalse(success.IsVisible);
            Release(mouse); session.ReturnToMainMenu(); yield return null;
            Assert.IsFalse(patch.gameObject.activeSelf); session.StartGame(); yield return null;
            Assert.IsTrue(patch.CanClean); Assert.AreEqual(0f, patch.Progress);
            Assert.AreEqual(1f, patch.GetComponent<DecalProjector>().fadeFactor);
            Assert.AreEqual(0, success.ShowCount);
        }
        finally { Release(mouse); InputSystem.RemoveDevice(mouse); }
    }

    [UnityTest]
    public IEnumerator BroomStillHitsOutsideDirtAndDoesNotHitWhileCleaning()
    {
        yield return new WaitForSecondsRealtime(2.2f);
        var patch = InitialPatch(); var camera = AimAt(patch); var mouse = MouseForBroom();
        var target = new GameObject("Broom fallback hit receiver");
        var broom = Object.FindAnyObjectByType<EquippedItem>();
        target.transform.position = broom.transform.position + broom.transform.forward;
        target.AddComponent<BoxCollider>().size = Vector3.one * 0.05f;
        var receiver = target.AddComponent<CleaningTestHitReceiver>();
        try
        {
            target.transform.position += camera.transform.right * 0.5f;
            Physics.SyncTransforms(); yield return null; yield return null;
            Assert.AreSame(patch, camera.GetComponent<PlayerLookDetector>().CurrentCleanable);
            Press(mouse); yield return new WaitForSeconds(0.15f); Release(mouse);
            Assert.Greater(patch.Progress, 0f); Assert.AreEqual(0, receiver.Count);
            camera.transform.rotation = Quaternion.Euler(0, 90, 0); yield return null; yield return null;
            Press(mouse); yield return null; Release(mouse);
            Assert.AreEqual(1, receiver.Count, "One click outside dirt must retain the original melee attack.");
            Assert.AreEqual(50f, receiver.Damage);
        }
        finally { Release(mouse); InputSystem.RemoveDevice(mouse); Object.Destroy(target); }
    }

    [UnityTest]
    public IEnumerator SpawnedDirtUsesOnlyTheStoreFloorAndReleasesItsObjectsOnCleanAndStop()
    {
        var dirt = scope.Container.Resolve<DirtSpawner>();
        var initial = InitialPatch();
        Assert.IsFalse(dirt.TrySpawn(new Vector3(600, 4, 600), 0));
        Assert.IsTrue(dirt.TrySpawn(initial.transform.position, 25));
        var first = dirt.GetComponentsInChildren<DirtPatch>().Single();
        Assert.IsTrue(first.GetComponent<DecalProjector>().IsValid());
        Assert.Greater(Vector3.Dot(first.transform.forward, Vector3.down), 0.99f);
        Assert.AreEqual(1.25f, first.transform.position.y, 0.02f);
        Assert.IsTrue(first.Clean(3f)); Assert.AreEqual(0, dirt.SpawnedCount);
        yield return null; Assert.IsTrue(first == null, "A finished runtime patch must not accumulate inactive objects.");
        Assert.IsTrue(dirt.TrySpawn(initial.transform.position, 0));
        session.PauseGame(); Assert.IsFalse(dirt.TrySpawn(initial.transform.position, 0)); session.ResumeGame();
        session.ReturnToMainMenu(); yield return null;
        Assert.AreEqual(0, dirt.SpawnedCount); Assert.IsEmpty(dirt.GetComponentsInChildren<DirtPatch>(true));
        Assert.IsFalse(initial.CanClean); session.StartGame(); yield return null; Assert.IsTrue(initial.CanClean);
    }

    [UnityTest] public IEnumerator ASelectedWalkingCustomerLeavesOnlyOnePatch() => CheckCustomerTrail(0.099f, true);
    [UnityTest] public IEnumerator ACleanCustomerDoesNotLeaveDirt() => CheckCustomerTrail(0.1f, false);

    private IEnumerator CheckCustomerTrail(float roll, bool expected)
    {
        var dirt = scope.Container.Resolve<DirtSpawner>();
        var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset");
        var layout = Object.FindAnyObjectByType<DeskQueueLayout>();
        var actor = scope.Container.Resolve<UnityEncounterSpawner>().DebugSpawnActorAt(definition, layout.GetPositionForQueueIndex(5), Quaternion.identity);
        actor.GetComponent<OrderCustomerBrain>().enabled = false;
        var motor = actor.GetComponent<NavigationMotor>(); var trail = actor.GetComponent<ActorDirtTrail>();
        var settings = Object.Instantiate(dirt.Settings);
        var authoring = new SerializedObject(settings);
        authoring.FindProperty("walkingDistance").vector2Value = Vector2.one * 0.25f; authoring.ApplyModifiedPropertiesWithoutUndo();
        authoring = new SerializedObject(trail); authoring.FindProperty("settings").objectReferenceValue = settings; authoring.ApplyModifiedPropertiesWithoutUndo();
        var random = new TrailRandom(roll); trail.Construct(dirt, random); motor.Stop();
        try
        {
            yield return new WaitForSeconds(0.3f); Assert.AreEqual(0, dirt.SpawnedCount, "A standing customer cannot produce a trail.");
            session.PauseGame(); yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(0, dirt.SpawnedCount); session.ResumeGame();
            motor.MoveTo(layout.GetPositionForQueueIndex(0));
            float deadline = Time.realtimeSinceStartup + 7f;
            while (Time.realtimeSinceStartup < deadline && (!expected || dirt.SpawnedCount == 0)) yield return null;
            Assert.AreEqual(expected ? 1 : 0, dirt.SpawnedCount);
            Assert.AreEqual(1, random.Rolls, "The 10% chance must be checked only once per customer.");
            if (expected)
            {
                dirt.GetComponentsInChildren<DirtPatch>().Single().Clean(3f); yield return null;
                motor.MoveTo(layout.GetPositionForQueueIndex(5)); yield return new WaitForSeconds(1f);
                Assert.AreEqual(0, dirt.SpawnedCount, "Cleaning the first patch must not give this customer another patch.");
            }
        }
        finally { Object.Destroy(settings); }
    }

    [UnityTest]
    public IEnumerator ActionFeedbackUsesCommittedOrdersAndReturnsAndRejectsRepeatedRequests()
    {
        var desk = scope.Container.Resolve<DeskService>(); var orders = scope.Container.Resolve<OrderRepository>();
        var success = Object.FindAnyObjectByType<ActionFeedbackView>();
        var serve = scope.Container.Resolve<ServeOrderUseCase>(); var returns = scope.Container.Resolve<ProcessReturnUseCase>();
        var wrong = desk.CreateVisit("wrong-feedback", 890, DeskRequestType.Pickup);
        wrong.ConfirmPhoneScan();
        desk.ReportArrival(wrong, Time.frameCount); desk.CommitArrivals();
        var wrongResult = serve.Execute(wrong.SessionId, 891);
        Assert.IsTrue(wrongResult.HasCustomer); Assert.IsFalse(wrongResult.IsCorrect); Assert.AreEqual(1, success.ShowCount);
        Assert.AreEqual(ActionFeedbackResult.Failure, success.LastResult);
        yield return new WaitForSecondsRealtime(0.3f);
        var failureSymbol = Reference<ActionResultGraphic>(success, "symbol");
        Assert.Greater(failureSymbol.Progress, 0.99f); AssertGraphicDraws(failureSymbol);
        Assert.Greater(failureSymbol.color.r, failureSymbol.color.g * 2f);
        yield return Capture("WrongOrder-Cross");
        Assert.IsFalse(serve.Execute(wrong.SessionId, 891).HasCustomer); Assert.AreEqual(1, success.ShowCount);
        orders.AddCreated(892); orders.Register(892);
        Assert.IsTrue(orders.TryAssignRegisteredOrder("success-feedback", out int assigned)); Assert.AreEqual(892, assigned);
        var pickup = desk.CreateVisit("success-feedback", 892, DeskRequestType.Pickup);
        pickup.ConfirmPhoneScan();
        desk.ReportArrival(pickup, Time.frameCount); desk.CommitArrivals();
        Assert.IsTrue(serve.Execute(pickup.SessionId, 892).IsCorrect); Assert.AreEqual(2, success.ShowCount);
        Assert.AreEqual(ActionFeedbackResult.Success, success.LastResult);
        Assert.IsFalse(serve.Execute(pickup.SessionId, 892).HasCustomer); Assert.AreEqual(2, success.ShowCount);
        var returned = desk.CreateVisit("success-feedback", 892, DeskRequestType.Return);
        returned.ConfirmPhoneScan();
        desk.ReportArrival(returned, Time.frameCount); desk.CommitArrivals();
        Assert.IsFalse(returns.Execute(pickup.SessionId)); Assert.AreEqual(2, success.ShowCount);
        Assert.IsTrue(returns.Execute(returned.SessionId)); Assert.AreEqual(3, success.ShowCount);
        Assert.IsFalse(returns.Execute(returned.SessionId)); Assert.AreEqual(3, success.ShowCount);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.IsTrue(success.IsVisible); Assert.Greater(Reference<ActionResultGraphic>(success, "symbol").Progress, 0.99f);
        AssertGraphicDraws(Reference<ActionResultGraphic>(success, "symbol"));
        session.ReturnToMainMenu(); Assert.IsFalse(success.IsVisible);
    }

    private static DirtPatch InitialPatch() => Object.FindObjectsByType<DirtPatch>().Single(x => x.transform.parent == null || x.transform.parent.GetComponent<DirtSpawner>() == null);
    private static Camera AimAt(DirtPatch patch)
    {
        var detector = Object.FindAnyObjectByType<PlayerLookDetector>(); var camera = detector.GetComponent<Camera>();
        camera.GetComponent<CinemachineBrain>().enabled = false;
        Object.FindAnyObjectByType<PlayerLookController>().enabled = false;
        var feel = Object.FindAnyObjectByType<FPCameraFeel>(); if (feel != null) feel.enabled = false;
        foreach (var move in Object.FindObjectsByType<MoveCamera>()) move.enabled = false;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        var ground = patch.transform.position + Vector3.down * 0.26f;
        var position = ground + new Vector3(0, 1.7f, -1.7f);
        var rotation = Quaternion.LookRotation(ground - position);
        camera.transform.SetPositionAndRotation(position, rotation);
        // Normal Cinemachine follows CharCam; align the equipped model's mount when
        // deliberately positioning the render camera without the Cinemachine brain.
        var mount = Reference<Transform>(Object.FindAnyObjectByType<Infrastructure.Unity.Player.PlayerItemController>(), "equipmentMount");
        mount.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms(); return camera;
    }
    private Mouse MouseForBroom()
    {
        Assert.IsTrue(items.TryAcquire(AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/Content/Broom/Broom.asset")));
        var mouse = InputSystem.AddDevice<Mouse>(); UseInputDevice(mouse); return mouse;
    }
    private static void Press(Mouse mouse) { InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 }); InputSystem.Update(); }
    private static void Release(Mouse mouse) { InputSystem.QueueStateEvent(mouse, new MouseState()); InputSystem.Update(); }
    private static void AssertGraphicDraws(UnityEngine.UI.Graphic graphic)
    {
        Assert.IsTrue(graphic.GetComponent<CanvasRenderer>() != null, "Authored UI graphics must retain their required renderer.");
        Canvas.ForceUpdateCanvases(); var mesh = graphic.canvasRenderer.GetMesh();
        Assert.IsTrue(mesh != null);
        Assert.Greater(mesh.vertexCount, 0, "A visible progress/checkmark graphic must submit actual geometry.");
        Assert.Greater(mesh.bounds.size.sqrMagnitude, 1f);
    }
    private static IEnumerator Capture(string name)
    {
        string directory = Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY");
        if (string.IsNullOrEmpty(directory)) yield break;
        // Capture the native composited Game view, including Screen Space Overlay feedback.
        yield return new WaitForEndOfFrame();
        var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
        try { Directory.CreateDirectory(directory); File.WriteAllBytes(Path.Combine(directory, name + ".png"), screenshot.EncodeToPNG()); }
        finally { Object.Destroy(screenshot); }
    }
    private sealed class TrailRandom : IRandomSource
    {
        private readonly float roll; public int Rolls { get; private set; }
        public TrailRandom(float value) => roll = value;
        public float Value01() { Rolls++; return roll; }
        public int Range(int minInclusive, int maxExclusive) => minInclusive;
        public float Range(float minInclusive, float maxInclusive) => minInclusive;
    }
}
public sealed class CleaningTestHitReceiver : MonoBehaviour, IHitReceiver
{
    public int Count { get; private set; } public float Damage { get; private set; }
    public void ReceiveHit(Hit hit) { Count++; Damage += hit.Damage; }
}
public sealed class CleaningTestChargeStrategy : ItemUseStrategy
{
    private bool ready, held, paused, completed;
    public float Charge { get; private set; }
    public override bool IsComplete => completed;
    public override void Activate() => ready = true;
    public override void UsePressed() { if (ready) held = true; }
    public override void Tick(float deltaTime) { if (held && !paused) Charge += deltaTime; }
    public override void SetPaused(bool value) => paused = value;
    public override void UseReleased() { completed = Charge >= 0.5f; held = false; }
    public override void CancelUse() { Charge = 0f; held = completed = false; }
}
#endif
