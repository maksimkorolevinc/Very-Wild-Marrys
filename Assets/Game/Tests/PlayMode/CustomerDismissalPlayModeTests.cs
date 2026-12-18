#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Actors;
using Core;
using Debugging;
using DialogueSystem;
using Economy;
using Encounters;
using Infrastructure.Unity;
using Infrastructure.Unity.Dialogue;
using Infrastructure.Unity.Input;
using NUnit.Framework;
using Orders;
using Progression;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

public sealed class CustomerDismissalPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator WrongPhysicalDeliveryDisplaysOneRedCross()
    {
        var actor = SpawnCustomer(920, 1); var brain = actor.GetComponent<OrderCustomerBrain>();
        yield return Until(() => brain.CanScanPhone, 12f);
        FinishDialogue(); Assert.IsTrue(actor.GetComponentInChildren<ActorPhoneScannable>(true).TryScan()); yield return null;
        var id = brain.Session.SessionId; var feedback = Object.FindAnyObjectByType<ActionFeedbackView>();
        var delivery = Object.FindAnyObjectByType<DeskOrderDeliveryZone>(); var center = delivery.GetComponent<Collider>().bounds.center;
        var shipment = Object.FindAnyObjectByType<UnityOrderBoxSpawner>().DebugSpawnBoxAt(921, center + Vector3.up * 4f, Quaternion.identity, true);
        shipment.GetComponent<Rigidbody>().useGravity = false; shipment.gameObject.AddComponent<SphereCollider>().radius = 0.1f;
        yield return new WaitForFixedUpdate(); shipment.transform.position = center; Physics.SyncTransforms();
        yield return new WaitForFixedUpdate(); yield return null;
        Assert.IsTrue(shipment == null || shipment.IsRemoved); Assert.AreEqual(1, feedback.ShowCount);
        Assert.AreEqual(ActionFeedbackResult.Failure, feedback.LastResult);
        Assert.IsFalse(scope.Container.Resolve<ServeOrderUseCase>().Execute(id, 921).HasCustomer); Assert.AreEqual(1, feedback.ShowCount);
        yield return new WaitForSecondsRealtime(0.25f);
        var symbol = Reference<ActionResultGraphic>(feedback, "symbol");
        Canvas.ForceUpdateCanvases(); Assert.Greater(symbol.canvasRenderer.GetMesh().vertexCount, 0);
        Assert.AreEqual(ActionFeedbackResult.Failure, symbol.Result); Assert.Greater(symbol.color.r, symbol.color.g * 2f);
        StringAssert.Contains("ОШИБКА", Reference<TMP_Text>(feedback, "label").text);
        yield return Capture("WrongDelivery");
        session.ReturnToMainMenu(); Assert.IsFalse(feedback.IsVisible); session.StartGame(); Assert.AreEqual(0, feedback.ShowCount);
    }

    [UnityTest]
    public IEnumerator PickupDismissalButtonPenalizesOnceAndNextCustomerKeepsTheirDialogue()
    {
        scope.Container.Resolve<IReputationDebugControl>().SetFrozen(false);
        var actor = SpawnCustomer(930, 1); var brain = actor.GetComponent<OrderCustomerBrain>();
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>();
        var desk = scope.Container.Resolve<DeskService>();
        int outcomeEvents = 0;
        using var outcomes = scope.Container.Resolve<IDomainEventBus>().Subscribe<ActorOutcomeResolvedEvent>(_ => outcomeEvents++);
        yield return Until(() => brain.CanScanPhone && presenter.HasActions, 12f);
        var action = presenter.Actions.Single(); var id = brain.Session.SessionId;
        Assert.IsFalse(brain.HasPhoneBeenScanned); Assert.IsTrue(action.IsAvailable);
        var next = SpawnCustomer(931, 2); var nextBrain = next.GetComponent<OrderCustomerBrain>();
        yield return Until(() => desk.Count == 2, 12f);
        var view = Object.FindAnyObjectByType<DialogueActionsView>(); var button = DismissButton(view);
        Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
        Assert.IsFalse(Object.FindAnyObjectByType<PlayerInputRouter>().Player.enabled);
        yield return Capture("Pickup-Dismissal-Choice");
        var mouse = InputSystem.AddDevice<Mouse>(); UseInputDevice(mouse);
        try { yield return ClickWithMouse(mouse, button); }
        finally { InputSystem.RemoveDevice(mouse); }
        Assert.AreEqual(95f, scope.Container.Resolve<IReputationService>().Current);
        Assert.IsTrue(brain.MustLeave); Assert.AreSame(nextBrain.Session, desk.Current);
        Assert.IsFalse(nextBrain.Session.PhoneScanned); Assert.AreEqual(0, desk.IndexOf(nextBrain.Session));
        Assert.IsFalse(action.TryExecute()); Assert.IsFalse(scope.Container.Resolve<DismissCustomerUseCase>().Execute(id));
        Assert.AreEqual(95f, scope.Container.Resolve<IReputationService>().Current); Assert.AreEqual(0, outcomeEvents);
        Assert.AreEqual(0, scope.Container.Resolve<IMoneyService>().Current);
        Assert.IsTrue(scope.Container.Resolve<OrderRepository>().TryGet(930, out var order)); Assert.AreEqual(OrderState.Registered, order.State);
        Assert.IsFalse(brain.ReturnScheduled); Assert.AreEqual(0, Object.FindAnyObjectByType<ActionFeedbackView>().ShowCount);
        yield return Until(() => nextBrain.CanScanPhone, 12f);
        if (!presenter.HasActions) FinishDialogue();
        yield return Until(() => presenter.HasActions, 3f);
        Assert.IsTrue(presenter.Actions.Single().IsAvailable);
        yield return Until(() => actor == null || actor.IsResolved, 18f);
        Assert.AreSame(nextBrain.Session, desk.Current);
    }

    [UnityTest]
    public IEnumerator ReturnDismissalClearsItsParcelWithoutCompletingAReturnOrDuplicatingThePickupOutcome()
    {
        scope.Container.Resolve<IReputationDebugControl>().SetFrozen(false);
        var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CustomerReturnSettings>("Assets/Game/Actors/Content/Customer/CustomerReturns.asset"));
        settings.Rule(CustomerReturnOrigin.Home).chance = 1f; settings.Rule(CustomerReturnOrigin.Home).delaySeconds = Vector2.one * 0.3f;
        var actor = SpawnCustomer(940, 1); var brain = actor.GetComponent<OrderCustomerBrain>();
        var serialized = new SerializedObject(brain); serialized.FindProperty("returnSettings").objectReferenceValue = settings;
        serialized.FindProperty("postServiceChance").floatValue = 0f; serialized.ApplyModifiedPropertiesWithoutUndo();
        int outcomeEvents = 0;
        using var outcomes = scope.Container.Resolve<IDomainEventBus>().Subscribe<ActorOutcomeResolvedEvent>(_ => outcomeEvents++);
        Time.timeScale = 3f;
        try
        {
            yield return Until(() => brain.CanScanPhone, 12f); FinishDialogue();
            Assert.IsTrue(actor.GetComponentInChildren<ActorPhoneScannable>(true).TryScan()); yield return null;
            Assert.IsTrue(scope.Container.Resolve<ServeOrderUseCase>().Execute(brain.Session.SessionId, 940).IsCorrect);
            yield return Until(() => brain.IsReturning && brain.CanScanPhone && Object.FindAnyObjectByType<DialoguePresenter>().HasActions, 25f);
            Assert.AreEqual(1, outcomeEvents);
            var parcel = Object.FindObjectsByType<WorldOrderBox>().Single(x => x.Purpose == WorldBoxPurpose.ReturnedItem);
            var id = brain.Session.SessionId; var action = Object.FindAnyObjectByType<DialoguePresenter>().Actions.Single();
            int money = scope.Container.Resolve<IMoneyService>().Current; float reputation = scope.Container.Resolve<IReputationService>().Current;
            Time.timeScale = 1f; yield return Capture("Return-Dismissal-Choice");
            Click(DismissButton(Object.FindAnyObjectByType<DialogueActionsView>())); yield return null; yield return null;
            Assert.AreEqual(reputation - 5f, scope.Container.Resolve<IReputationService>().Current);
            Assert.AreEqual(money, scope.Container.Resolve<IMoneyService>().Current); Assert.AreEqual(1, outcomeEvents);
            Assert.IsTrue(parcel == null || parcel.IsRemoved); Assert.IsTrue(brain.MustLeave); Assert.IsFalse(brain.ReturnScheduled);
            Assert.IsFalse(action.TryExecute()); Assert.IsFalse(scope.Container.Resolve<ProcessReturnUseCase>().Execute(id));
            Assert.IsTrue(scope.Container.Resolve<OrderRepository>().TryGet(940, out var order)); Assert.AreEqual(OrderState.Completed, order.State);
            Assert.IsNull(scope.Container.Resolve<DeskDisplayService>().VisibleRequest);
            Assert.AreEqual(0, scope.Container.Resolve<DeskService>().Count);
            Time.timeScale = 3f; yield return Until(() => actor == null || actor.IsResolved, 18f);
        }
        finally { Time.timeScale = 1f; Object.Destroy(settings); }
    }

    [UnityTest]
    public IEnumerator KeyboardChoicesUseTheDialogueButtonsWithoutLeakingToWorldInput()
    {
        scope.Container.Resolve<IReputationDebugControl>().SetFrozen(false);
        var actor = SpawnCustomer(945, 1);
        var brain = actor.GetComponent<OrderCustomerBrain>();
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>();
        var router = Object.FindAnyObjectByType<PlayerInputRouter>();
        var body = Reference<TMP_Text>(presenter, "bodyText");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var slowDialogue = ScriptableObject.CreateInstance<DialogueDefinition>();
        slowDialogue.EditorConfigure("test.keyboard.dialogue", new[]
        {
            new DialogueLine("Покупатель", "Здравствуйте! Вот телефон с кодом.", 1f)
        });

        int worldPresses = 0;
        void OnWorldPress() => worldPresses++;
        router.GrabPressed += OnWorldPress;
        router.InteractPressed += OnWorldPress;
        UseInputDevice(keyboard);

        try
        {
            yield return Until(() => brain.CanScanPhone && presenter.HasActions, 12f);
            var visit = brain.Session;
            presenter.Play(slowDialogue, presenter.Actions);

            session.PauseGame();
            int visibleDuringPause = body.maxVisibleCharacters;
            Assert.IsFalse(router.Input.Dialogue.enabled);
            yield return SetKeys(keyboard, Key.E, Key.F);
            Assert.IsTrue(presenter.HasActions);
            Assert.AreEqual(visibleDuringPause, body.maxVisibleCharacters);
            session.ResumeGame();
            yield return null;
            Assert.IsTrue(presenter.HasActions, "Keys held through resume must not make a choice.");
            yield return SetKeys(keyboard);
            Assert.AreEqual(100f, scope.Container.Resolve<IReputationService>().Current);

            Assert.Less(body.maxVisibleCharacters, body.textInfo.characterCount);
            yield return SetKeys(keyboard, Key.E);
            Assert.AreEqual(body.textInfo.characterCount, body.maxVisibleCharacters);
            Assert.IsTrue(presenter.HasActions, "Holding E must reveal the line without closing the dialogue.");
            yield return SetKeys(keyboard);
            yield return SetKeys(keyboard, Key.E);
            Assert.IsFalse(presenter.IsBusy);
            Assert.AreSame(visit, scope.Container.Resolve<DeskService>().Current);
            Assert.IsTrue(router.Player.enabled);
            Assert.IsFalse(router.Input.Dialogue.enabled);
            yield return SetKeys(keyboard);

            var participant = actor.GetComponent<DialogueParticipant>();
            Assert.IsTrue(participant.Trigger(Reference<GameplayCue>(brain, "arrivedCue")));
            Assert.IsTrue(presenter.HasActions);
            yield return SetKeys(keyboard, Key.F);
            Assert.IsFalse(presenter.HasActions);
            Assert.IsTrue(brain.MustLeave);
            Assert.AreEqual(95f, scope.Container.Resolve<IReputationService>().Current);
            Assert.AreEqual(0, worldPresses, "The press that closes the dialogue must not grab or use anything.");
        }
        finally
        {
            router.GrabPressed -= OnWorldPress;
            router.InteractPressed -= OnWorldPress;
            InputSystem.RemoveDevice(keyboard);
            Object.Destroy(slowDialogue);
        }
    }

    [UnityTest]
    public IEnumerator PausingAndStoppingDialogueActionsReleaseControlsAndInvalidateTheOldVisit()
    {
        scope.Container.Resolve<IReputationDebugControl>().SetFrozen(false);
        var actor = SpawnCustomer(950, 1); var brain = actor.GetComponent<OrderCustomerBrain>();
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>();
        yield return Until(() => brain.CanScanPhone && presenter.HasActions, 12f);
        var action = presenter.Actions.Single(); var view = Object.FindAnyObjectByType<DialogueActionsView>();
        var group = Reference<CanvasGroup>(view, "root"); var button = DismissButton(view);
        var retiredClick = button.onClick;
        session.PauseGame(); yield return null;
        Assert.IsFalse(button.IsInteractable()); button.onClick.Invoke(); Assert.AreEqual(100f, scope.Container.Resolve<IReputationService>().Current);
        Assert.IsTrue(action.IsAvailable); Assert.IsFalse(brain.MustLeave);
        session.ResumeGame(); yield return null; Assert.IsTrue(button.IsInteractable());
        view.enabled = false; yield return null;
        Assert.IsFalse(presenter.IsBusy); Assert.AreEqual(0f, group.alpha); Assert.IsFalse(group.blocksRaycasts);
        Assert.IsTrue(Object.FindAnyObjectByType<PlayerInputRouter>().Player.enabled);
        Assert.IsFalse(Object.FindAnyObjectByType<PlayerInputRouter>().HandsBlocked);
        view.enabled = true;
        Assert.IsTrue(actor.GetComponent<DialogueParticipant>().Trigger(Reference<GameplayCue>(brain, "arrivedCue")));
        yield return null;
        Assert.IsTrue(presenter.HasActions); retiredClick.Invoke();
        Assert.AreEqual(100f, scope.Container.Resolve<IReputationService>().Current, "A retired UI callback must not run in a new dialogue.");
        session.ReturnToMainMenu(); yield return null;
        Assert.IsFalse(presenter.IsBusy); Assert.AreEqual(0f, group.alpha); Assert.IsFalse(group.blocksRaycasts);
        Assert.IsFalse(action.TryExecute()); Assert.AreEqual(0, scope.Container.Resolve<DeskService>().Count);
        session.StartGame(); yield return null;
        Assert.IsTrue(Object.FindAnyObjectByType<PlayerInputRouter>().Player.enabled);
        Assert.AreEqual(100f, scope.Container.Resolve<IReputationService>().Current);
    }

    private ActorRoot SpawnCustomer(int orderId, int index)
    {
        var orders = scope.Container.Resolve<OrderRepository>(); orders.AddCreated(orderId); orders.Register(orderId);
        var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset");
        return scope.Container.Resolve<UnityEncounterSpawner>().DebugSpawnActorAt(definition,
            Object.FindAnyObjectByType<DeskQueueLayout>().GetPositionForQueueIndex(index), Quaternion.identity);
    }
    private static Button DismissButton(DialogueActionsView view) => view.GetComponentsInChildren<Button>(true)
        .Single(b => b.gameObject.activeInHierarchy && b.GetComponentInChildren<TMP_Text>(true).text.StartsWith("Послать клиента"));
    private static IEnumerator Until(Func<bool> condition, float seconds)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), "The expected customer lifecycle step did not complete.");
    }
    private static void FinishDialogue()
    {
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>();
        for (int i=0;i<20 && presenter.IsBusy;i++) presenter.Advance();
        Assert.IsFalse(presenter.IsBusy);
    }
    private static PointerEventData Pointer(Button button)
    {
        var rect = (RectTransform)button.transform; var canvas = button.GetComponentInParent<Canvas>();
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)) };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer,hits);
        Assert.IsTrue(hits.Any(x => x.gameObject == button.gameObject), "The authored dialogue button is not reachable.");
        return pointer;
    }
    private static void Click(Button button) => ExecuteEvents.Execute(button.gameObject, Pointer(button), ExecuteEvents.pointerClickHandler);
    private static IEnumerator SetKeys(Keyboard keyboard, params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        yield return null;
        yield return null;
    }

    private static IEnumerator ClickWithMouse(Mouse mouse, Button button)
    {
        var pointer = Pointer(button);
        InputSystem.QueueStateEvent(mouse, new MouseState {position = pointer.position}); yield return null; yield return null;
        InputSystem.QueueStateEvent(mouse, new MouseState {position = pointer.position}.WithButton(MouseButton.Left)); yield return null; yield return null;
        InputSystem.QueueStateEvent(mouse, new MouseState {position = pointer.position}); yield return null; yield return null;
    }
    private static IEnumerator Capture(string name)
    {
        string directory = Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory)) yield break;
        yield return new WaitForEndOfFrame();
        var texture = ScreenCapture.CaptureScreenshotAsTexture(); Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory,name + ".png"),texture.EncodeToPNG()); Object.Destroy(texture);
    }
}
#endif
