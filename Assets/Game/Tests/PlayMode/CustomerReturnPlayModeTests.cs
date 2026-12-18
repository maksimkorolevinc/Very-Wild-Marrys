#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Actors;
using Core;
using DialogueSystem;
using Economy;
using Encounters;
using Infrastructure.Unity;
using Infrastructure.Unity.Interaction;
using NUnit.Framework;
using Orders;
using Progression;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

public sealed class CustomerReturnPlayModeTests : StorePlayModeFixture
{
    [UnityTest] public IEnumerator ReturnAfterFittingRoom() => CompleteReturn(CustomerReturnOrigin.FittingRoom);
    [UnityTest] public IEnumerator ReturnAfterHome() => CompleteReturn(CustomerReturnOrigin.Home);

    private IEnumerator CompleteReturn(CustomerReturnOrigin origin)
    {
        var orders = scope.Container.Resolve<OrderRepository>();
        var desk = scope.Container.Resolve<DeskService>();
        var display = scope.Container.Resolve<DeskDisplayService>();
        var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CustomerReturnSettings>(
            "Assets/Game/Actors/Content/Customer/CustomerReturns.asset"));
        settings.Rule(origin).chance = 1f; settings.Rule(origin).delaySeconds = Vector2.one * 1.5f;
        settings.Rule(origin == CustomerReturnOrigin.Home ? CustomerReturnOrigin.FittingRoom : CustomerReturnOrigin.Home).chance = 0f;
        int outcomes = 0;
        using var subscription = scope.Container.Resolve<IDomainEventBus>().Subscribe<ActorOutcomeResolvedEvent>(_ => outcomes++);
        var actor = SpawnCustomer(820, Object.FindAnyObjectByType<DeskQueueLayout>().GetPositionForQueueIndex(1));
        var brain = actor.GetComponent<OrderCustomerBrain>();
        var authoring = new SerializedObject(brain);
        authoring.FindProperty("returnSettings").objectReferenceValue = settings;
        authoring.FindProperty("postServiceChance").floatValue = origin == CustomerReturnOrigin.FittingRoom ? 1f : 0f;
        authoring.ApplyModifiedPropertiesWithoutUndo();
        Time.timeScale = 3f;
        try
        {
            yield return Until(() => brain.CanScanPhone, 15f, "Customer never reached the desk.");
            var phone = actor.GetComponentInChildren<ActorPhoneScannable>(true);
            FinishDialogue(); Assert.IsTrue(phone.TryScan());
            yield return null;
            Assert.AreEqual(DeskRequestType.Pickup, display.VisibleRequest.Value.RequestType);
            var pickupId = brain.Session.SessionId;
            var successFeedback = Object.FindAnyObjectByType<ActionFeedbackView>();
            int successesBeforePickup = successFeedback.ShowCount;
            // A real parcel with two colliders enters the authored delivery trigger.
            var zone = Object.FindAnyObjectByType<DeskOrderDeliveryZone>();
            var center = zone.GetComponent<Collider>().bounds.center;
            var shipment = Object.FindAnyObjectByType<UnityOrderBoxSpawner>().DebugSpawnBoxAt(820,
                center + Vector3.up * 4f, Quaternion.identity, true);
            shipment.GetComponent<Rigidbody>().useGravity = false;
            shipment.gameObject.AddComponent<SphereCollider>().radius = 0.1f;
            yield return new WaitForFixedUpdate();
            shipment.transform.position = center; Physics.SyncTransforms();
            yield return new WaitForFixedUpdate(); yield return null;
            Assert.IsTrue(shipment == null || shipment.IsRemoved);
            Assert.AreEqual(successesBeforePickup + 1, successFeedback.ShowCount, "Physical correct delivery must display one success.");
            Assert.IsFalse(scope.Container.Resolve<ServeOrderUseCase>().Execute(pickupId, 820).HasCustomer);
            var curtains = Object.FindObjectsByType<FittingRoomCurtain>();
            Assert.AreEqual(2, curtains.Length);
            Assert.IsTrue(curtains.All(curtain => curtain.IsOpen));
            if (origin == CustomerReturnOrigin.FittingRoom)
            {
                yield return Until(() => curtains.Count(curtain => !curtain.IsOpen) == 1, 15f,
                    "The ordinary buyer never closed a fitting room on arrival.");
                var occupied = curtains.Single(curtain => !curtain.IsOpen);
                Assert.IsFalse(occupied.TryInteract());
            }
            yield return Until(() => brain.ReturnScheduled && !brain.MustLeave, 25f, "Return delay did not begin after " + origin);
            Assert.IsTrue(curtains.All(curtain => curtain.IsOpen), "The curtain must reopen after fitting or cancellation.");
            Assert.AreEqual(origin == CustomerReturnOrigin.FittingRoom, brain.ReturnFromFittingRoom);
            float remaining = brain.ReturnDelayRemaining;
            session.PauseGame();
            Vector3 pausedPosition = actor.transform.position;
            var agent = actor.GetComponent<UnityEngine.AI.NavMeshAgent>();
            bool linkBefore = agent.isOnOffMeshLink;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(remaining, brain.ReturnDelayRemaining, 0.001f);
            Assert.Less(Vector3.Distance(pausedPosition, actor.transform.position), 0.01f,
                "State=" + session.State + "; brain=" + brain.CurrentStateName + "; stopped=" + agent.isStopped +
                "; offLink=" + linkBefore + "/" + agent.isOnOffMeshLink + "; before=" + pausedPosition + "; after=" + actor.transform.position);
            session.ResumeGame();
            yield return Until(() => brain.IsReturning && brain.CanScanPhone, 20f, "Return customer did not rejoin the queue.");
            Assert.AreNotEqual(pickupId, brain.Session.SessionId);
            Assert.AreEqual(brain.Session, desk.Current);
            var parcel = Object.FindObjectsByType<WorldOrderBox>().Single(b => b.Purpose == WorldBoxPurpose.ReturnedItem);
            Assert.AreEqual(820, parcel.OrderId); Assert.IsFalse(parcel.CanDeliver); Assert.IsFalse(parcel.CanScan);
            Assert.Greater(Vector3.Dot(Vector3.ProjectOnPlane(parcel.GetComponent<Rigidbody>().linearVelocity, Vector3.up).normalized,
                Vector3.ProjectOnPlane(Object.FindAnyObjectByType<DeskQueueLayout>().PlayerTarget.position - actor.transform.position, Vector3.up).normalized), 0.8f);
            Assert.IsNull(display.VisibleRequest, "Return information appears only after scanning the phone again.");
            Assert.IsTrue(phone.TryScan()); FinishDialogue(); yield return null;
            Assert.AreEqual(DeskRequestType.Return, display.VisibleRequest.Value.RequestType);
            Assert.AreEqual(1, outcomes, "The initial pickup produces one reward; return produces none.");
            int money = scope.Container.Resolve<IMoneyService>().Current;
            float reputation = scope.Container.Resolve<IReputationService>().Current;
            var computer = Object.FindAnyObjectByType<OrderComputerView>();
            var button = Reference<Button>(computer, "returnButton");
            Assert.IsTrue(button.gameObject.activeSelf);
            Assert.IsTrue(Object.FindAnyObjectByType<WorldFocusInteraction>().TryInteract());
            Time.timeScale = 1f; yield return new WaitForSecondsRealtime(0.8f);
            yield return GameplayVerificationImage.Capture("Return-" + origin);
            int successesBeforeReturn = successFeedback.ShowCount;
            Click(button);
            yield return null; yield return null;
            Assert.IsTrue(orders.TryGet(820, out var record)); Assert.AreEqual(OrderState.Returned, record.State);
            Assert.AreEqual(successesBeforeReturn + 1, successFeedback.ShowCount, "The return button must display one success after commitment.");
            Assert.IsTrue(parcel == null || parcel.IsRemoved);
            Assert.IsNull(display.VisibleRequest); Assert.AreEqual(0, desk.Count);
            Assert.IsFalse(button.gameObject.activeSelf);
            Assert.AreEqual(money, scope.Container.Resolve<IMoneyService>().Current);
            Assert.AreEqual(reputation, scope.Container.Resolve<IReputationService>().Current);
            Assert.AreEqual(1, outcomes);
            yield return new WaitForSecondsRealtime(0.5f);
            Click(Reference<Button>(Object.FindAnyObjectByType<WorldFocusView>(), "backButton"));
            Time.timeScale = 3f;
            yield return Until(() => actor == null || actor.IsResolved, 20f, "Returned customer did not leave.");
        }
        finally { Time.timeScale = 1f; Object.Destroy(settings); }
    }

    [UnityTest]
    public IEnumerator StoppingTheSessionClearsQueuedVisitorsAndDetachedReturnParcels()
    {
        var actor = SpawnCustomer(830, Object.FindAnyObjectByType<DeskQueueLayout>().GetPositionForQueueIndex(3));
        var parcel = Object.FindAnyObjectByType<UnityOrderBoxSpawner>().SpawnReturnParcel(831,
            actor.transform.position + Vector3.up * 2f, Quaternion.identity);
        parcel.transform.SetParent(null, true);
        yield return null;
        session.ReturnToMainMenu(); yield return null;
        Assert.IsTrue(actor == null || !actor.gameObject.activeInHierarchy);
        Assert.IsTrue(parcel == null || parcel.IsRemoved);
        var desk = scope.Container.Resolve<DeskService>();
        Assert.AreEqual(0, desk.Count); Assert.AreEqual(0, desk.PendingArrivalCount);
        Assert.IsNull(scope.Container.Resolve<DeskDisplayService>().VisibleRequest);
        session.StartGame(); yield return null;
        Assert.AreEqual(0, desk.Count); Assert.IsEmpty(Object.FindObjectsByType<ActorRoot>());
    }

    private ActorRoot SpawnCustomer(int orderId, Vector3 position)
    {
        var orders = scope.Container.Resolve<OrderRepository>(); orders.AddCreated(orderId); orders.Register(orderId);
        var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>("Assets/Game/Actors/Content/DefaultCustomer.asset");
        var spawner = scope.Container.Resolve<UnityEncounterSpawner>();
        Assert.AreSame(spawner, Object.FindAnyObjectByType<UnityEncounterSpawner>(), "The native spawner must be the registered scene component.");
        var actor = spawner.DebugSpawnActorAt(definition, position, Quaternion.identity);
        Assert.NotNull(actor); return actor;
    }
    private static IEnumerator Until(Func<bool> condition, float seconds, string failure)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), failure);
    }
    private static void FinishDialogue()
    {
        var dialogue = Object.FindAnyObjectByType<DialoguePresenter>();
        for (int i = 0; i < 20 && dialogue.IsBusy; i++) dialogue.Advance();
        Assert.IsFalse(dialogue.IsBusy);
    }
    private static void Click(Button button)
    {
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(Camera.main, button.transform.TransformPoint(((RectTransform)button.transform).rect.center)) };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        Assert.IsTrue(hits.Any(h => h.gameObject == button.gameObject), "World-space button is not reachable: " + button.name +
            "; focus=" + Object.FindAnyObjectByType<WorldFocusView>().IsFocused + "; active=" + button.gameObject.activeInHierarchy +
            "; interactable=" + button.IsInteractable() + "; point=" + pointer.position + "; hits=" + string.Join(",", hits.Select(h => h.gameObject.name)));
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
}
#endif
