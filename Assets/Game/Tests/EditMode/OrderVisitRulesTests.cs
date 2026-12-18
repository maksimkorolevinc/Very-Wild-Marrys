using System;
using System.Collections.Generic;
using Actors;
using Core;
using NUnit.Framework;
using Orders;
using UnityEngine;

public sealed class OrderVisitRulesTests
{
    private sealed class RecordingLogger : IGameLogger
    {
        public readonly List<string> Errors = new();
        public void Info(string category, string message) { }
        public void Warning(string category, string message) { }
        public void Error(string category, string message) => Errors.Add(category + ": " + message);
    }
    private sealed class RandomChoice : IRandomSource
    {
        private readonly bool last;
        public RandomChoice(bool last = false) => this.last = last;
        public float Value01() => 0f;
        public int Range(int min, int max) => last ? max - 1 : min;
        public float Range(float min, float max) => min;
    }
    private sealed class Harness
    {
        public readonly OrderRepository Orders = new();
        public readonly DeskService Desk = new(new RandomChoice());
        public readonly DeskDisplayService Display = new();
        public readonly DomainEventBus Events = new();
        public readonly CustomerVisitFactory Visits;
        public readonly ServeOrderUseCase Pickup;
        public readonly ProcessReturnUseCase Return;
        public readonly DismissCustomerUseCase Dismiss;
        public Harness()
        {
            Visits = new(Orders, Desk, Display, Events, new RandomChoice());
            Pickup = new(Desk, Orders, Events); Return = new(Desk, Orders, Events);
            Dismiss = new(Desk, Events);
        }
        public CustomerVisit ArriveForPickup(string actor, int id)
        {
            Orders.AddCreated(id); Orders.Register(id);
            Assert.IsTrue(Visits.TryBeginPickup(actor, out var visit));
            visit.ReportArrival(1); Desk.CommitArrivals(); return visit;
        }
        public CustomerVisit ArriveForReturn(string actor, int id)
        {
            var pickup = ArriveForPickup(actor, id); pickup.ScanPhone();
            Assert.IsTrue(Pickup.Execute(pickup.Session.SessionId, id).IsCorrect); pickup.Dispose();
            Assert.IsTrue(Visits.TryBeginReturn(actor, id, out var visit));
            visit.ReportArrival(2); Desk.CommitArrivals(); return visit;
        }
    }

    [Test]
    public void ArrivalOrderWinsOverCreationOrder()
    {
        var desk = new DeskService(new RandomChoice());
        var first = desk.CreateVisit("slow", 1, DeskRequestType.Pickup);
        var second = desk.CreateVisit("fast", 2, DeskRequestType.Pickup);
        Assert.IsNull(desk.Current);
        desk.ReportArrival(first, 12); desk.ReportArrival(second, 10); desk.CommitArrivals();
        Assert.AreSame(second, desk.Current); Assert.AreEqual(1, desk.IndexOf(first));
    }
    [Test]
    public void EqualFrameArrivalsUseTheRandomTieBreak()
    {
        var results = new HashSet<string>();
        foreach (bool last in new[] { false, true })
        {
            var desk = new DeskService(new RandomChoice(last));
            desk.ReportArrival(desk.CreateVisit("one", 1, DeskRequestType.Pickup), 5);
            desk.ReportArrival(desk.CreateVisit("two", 2, DeskRequestType.Pickup), 5);
            desk.CommitArrivals(); results.Add(desk.Current.ActorRuntimeId);
        }
        CollectionAssert.AreEquivalent(new[] { "one", "two" }, results);
    }
    [Test]
    public void CancellationDuringAdmissionDoesNotAdmitTheCancelledVisit()
    {
        var desk = new DeskService(new RandomChoice(true));
        var first = desk.CreateVisit("one", 1, DeskRequestType.Pickup);
        var second = desk.CreateVisit("two", 2, DeskRequestType.Pickup);
        desk.ReportArrival(first, 5); desk.ReportArrival(second, 5);
        desk.SessionJoined += _ => desk.Remove(second);
        desk.CommitArrivals(); Assert.AreEqual(1, desk.Count); Assert.AreSame(first, desk.Current);
    }
    [Test]
    public void ReturnRequiresTheRecipientAndAScannedPhone()
    {
        var h = new Harness(); var visit = h.ArriveForReturn("buyer", 31);
        Assert.IsFalse(h.Visits.TryBeginReturn("someone-else", 31, out _));
        Assert.IsFalse(h.Return.Execute(visit.Session.SessionId));
        Assert.AreSame(visit.Session, h.Desk.Current);
        Assert.IsTrue(visit.ScanPhone()); Assert.IsTrue(h.Return.Execute(visit.Session.SessionId));
        Assert.IsTrue(visit.Completed); Assert.IsTrue(visit.Succeeded);
        Assert.IsFalse(h.Return.Execute(visit.Session.SessionId));
        Assert.IsFalse(h.Visits.TryBeginReturn("buyer", 31, out _));
        Assert.IsTrue(h.Orders.TryGet(31, out var order)); Assert.AreEqual(OrderState.Returned, order.State);
        visit.Dispose();
    }
    [Test]
    public void AReturnCannotBeCompletedByThePickupCommand()
    {
        var h = new Harness(); using var visit = h.ArriveForReturn("buyer", 31); visit.ScanPhone();
        Assert.IsFalse(h.Pickup.Execute(visit.Session.SessionId, 31).HasCustomer);
        Assert.AreSame(visit.Session, h.Desk.Current); Assert.IsFalse(visit.Completed);
    }
    [Test]
    public void ARepeatedPickupDoesNotResolveTheNextVisit()
    {
        var h = new Harness(); using var first = h.ArriveForPickup("one", 31);
        using var second = h.ArriveForPickup("two", 32);
        first.ScanPhone(); Assert.IsTrue(h.Pickup.Execute(first.Session.SessionId, 31).IsCorrect);
        second.ScanPhone(); Assert.IsFalse(h.Pickup.Execute(first.Session.SessionId, 31).HasCustomer);
        Assert.AreSame(second.Session, h.Desk.Current); Assert.IsFalse(second.Completed);
    }
    [Test]
    public void OldVisitCleanupCannotClearTheNextDisplay()
    {
        var h = new Harness(); var first = h.ArriveForPickup("one", 31);
        using var second = h.ArriveForPickup("two", 32);
        first.ScanPhone(); h.Pickup.Execute(first.Session.SessionId, 31); second.ScanPhone(); first.Dispose();
        Assert.AreEqual(32, h.Display.VisibleOrderId);
    }
    [Test]
    public void VisitCancellationReleasesItsAssignmentAndPendingArrival()
    {
        var h = new Harness(); h.Orders.AddCreated(31); h.Orders.Register(31);
        h.Visits.TryBeginPickup("one", out var visit); visit.ReportArrival(1); visit.Dispose(); h.Desk.CommitArrivals();
        Assert.AreEqual(0, h.Desk.Count); Assert.AreEqual(0, h.Desk.PendingArrivalCount);
        Assert.IsTrue(h.Orders.HasRegisteredAvailable());
    }
    [Test]
    public void AFailedObserverDoesNotBreakCommittedServiceOrOtherObservers()
    {
        var h = new Harness();
        using var failure = h.Events.Subscribe<DeskRequestCompletedEvent>(_ => throw new InvalidOperationException("observer probe"));
        using var visit = h.ArriveForPickup("one", 31); visit.ScanPhone();
        Assert.DoesNotThrow(() => Assert.IsTrue(h.Pickup.Execute(visit.Session.SessionId, 31).IsCorrect));
        Assert.IsTrue(visit.Completed); Assert.IsNull(h.Desk.Current);
    }
    [Test]
    public void PostCommitObserverFailureIsLoggedAndTheNextSubscriberRuns()
    {
        var logger = new RecordingLogger(); var events = new DomainEventBus(logger); int calls = 0;
        using var first = events.Subscribe<DeskRequestCompletedEvent>(_ => throw new InvalidOperationException("observer probe"));
        using var second = events.Subscribe<DeskRequestCompletedEvent>(_ => calls++);
        events.Publish(new DeskRequestCompletedEvent(CustomerSessionId.New(), true));
        Assert.AreEqual(1, calls); Assert.AreEqual(1, logger.Errors.Count);
        StringAssert.Contains("observer probe", logger.Errors[0]);
    }
    [Test]
    public void ReturnDelayUsesTheConfiguredBranchAndCannotRepeat()
    {
        var settings = ScriptableObject.CreateInstance<CustomerReturnSettings>();
        try
        {
            var journey = new CustomerReturnJourney(settings, new RandomChoice());
            Assert.IsTrue(journey.TrySchedule(CustomerReturnOrigin.FittingRoom)); Assert.AreEqual(10f, journey.Remaining);
            journey.Tick(9f); Assert.IsFalse(journey.Ready); journey.Tick(1f); Assert.IsTrue(journey.Ready);
            journey.BeginReturn(); Assert.IsFalse(journey.TrySchedule(CustomerReturnOrigin.Home));
            var home = new CustomerReturnJourney(settings, new RandomChoice());
            Assert.IsTrue(home.TrySchedule(CustomerReturnOrigin.Home)); Assert.AreEqual(30f, home.Remaining);
        }
        finally { UnityEngine.Object.DestroyImmediate(settings); }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DismissalBeforeOrAfterScanningPenalizesOnlyOnceAndReleasesPickup(bool scanned)
    {
        var h = new Harness(); using var first = h.ArriveForPickup("one", 61);
        using var next = h.ArriveForPickup("two", 62);
        if (scanned) first.ScanPhone();
        var settings = ScriptableObject.CreateInstance<CustomerDismissalSettings>();
        var reputation = new Progression.ReputationService(100f, 100f, NullGameLogger.Instance);
        using var penalties = new Composition.CustomerDismissalReputationEntryPoint(h.Events, reputation, settings);
        int completionEvents = 0;
        using var completion = h.Events.Subscribe<DeskRequestCompletedEvent>(_ => completionEvents++);
        penalties.Start();
        try
        {
            Assert.IsTrue(h.Dismiss.Execute(first.Session.SessionId));
            Assert.IsTrue(first.Dismissed); Assert.IsTrue(first.Completed); Assert.IsFalse(first.Succeeded);
            Assert.IsTrue(first.Session.IsResolved); Assert.AreSame(next.Session, h.Desk.Current);
            Assert.AreEqual(95f, reputation.Current); Assert.AreEqual(0, completionEvents);
            Assert.IsFalse(h.Dismiss.Execute(first.Session.SessionId));
            Assert.IsFalse(h.Pickup.Execute(first.Session.SessionId, 61).HasCustomer);
            Assert.AreEqual(95f, reputation.Current); Assert.IsFalse(next.Completed);
            Assert.IsTrue(h.Orders.TryGet(61, out var order)); Assert.AreEqual(OrderState.Registered, order.State);
            Assert.IsNull(order.AssignedActorRuntimeId);
        }
        finally { UnityEngine.Object.DestroyImmediate(settings); }
    }

    [Test]
    public void DismissingAReturnDoesNotRegisterARefundAndDoesNotTouchTheNextDisplay()
    {
        var h = new Harness(); using var first = h.ArriveForReturn("one", 71); first.ScanPhone();
        using var next = h.ArriveForPickup("two", 72);
        h.Desk.SessionRemoved += removed => { if (ReferenceEquals(removed, first.Session)) next.ScanPhone(); };
        Assert.IsTrue(h.Dismiss.Execute(first.Session.SessionId));
        Assert.IsTrue(first.Dismissed); Assert.AreEqual(72, h.Display.VisibleOrderId);
        Assert.IsFalse(h.Return.Execute(first.Session.SessionId));
        Assert.IsTrue(h.Orders.TryGet(71, out var order)); Assert.AreEqual(OrderState.Completed, order.State);
        Assert.AreEqual("one", order.DeliveredToActorRuntimeId); Assert.AreSame(next.Session, h.Desk.Current);
    }

    [Test]
    public void DismissalRejectsQueuedCancelledAndAlreadyServedVisits()
    {
        var h = new Harness(); using var first = h.ArriveForPickup("one", 81);
        var next = h.ArriveForPickup("two", 82); int dismissals = 0;
        using var subscription = h.Events.Subscribe<CustomerDismissedEvent>(_ => dismissals++);
        Assert.IsFalse(h.Dismiss.Execute(next.Session.SessionId));
        next.Dispose(); Assert.IsFalse(h.Dismiss.Execute(next.Session.SessionId));
        first.ScanPhone(); h.Pickup.Execute(first.Session.SessionId, 81);
        Assert.IsFalse(h.Dismiss.Execute(first.Session.SessionId)); Assert.AreEqual(0, dismissals);
    }
}
