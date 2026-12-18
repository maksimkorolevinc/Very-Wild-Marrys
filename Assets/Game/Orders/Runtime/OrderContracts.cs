using System;
using Core;

namespace Orders
{
    public enum DeskRequestType { Pickup, Return }

    public readonly struct CustomerSessionId : IEquatable<CustomerSessionId>
    {
        public readonly Guid Value;
        public CustomerSessionId(Guid value) => Value = value;
        public static CustomerSessionId New() => new(Guid.NewGuid());
        public bool Equals(CustomerSessionId other) => Value.Equals(other.Value);
        public override bool Equals(object obj) => obj is CustomerSessionId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("N");
    }

    public sealed class DeskSession
    {
        public CustomerSessionId SessionId { get; }
        public string ActorRuntimeId { get; }
        public int ExpectedOrderId { get; }
        public DeskRequestType RequestType { get; }
        public bool PhoneScanned { get; private set; }
        public bool IsResolved { get; private set; }
        public DeskSession(CustomerSessionId id, string actorId, int orderId, DeskRequestType type)
        { SessionId = id; ActorRuntimeId = actorId; ExpectedOrderId = orderId; RequestType = type; }
        public bool ConfirmPhoneScan()
        {
            if (PhoneScanned || IsResolved) return false;
            PhoneScanned = true; return true;
        }
        internal bool TryResolve()
        {
            if (IsResolved || !PhoneScanned) return false;
            IsResolved = true; return true;
        }
        internal bool TryDismiss()
        {
            if (IsResolved) return false;
            IsResolved = true; return true;
        }
    }

    public readonly struct ServeOrderResult
    {
        public readonly bool HasCustomer, IsCorrect;
        public readonly DeskSession Session;
        public ServeOrderResult(bool accepted, bool correct, DeskSession session)
        { HasCustomer = accepted; IsCorrect = correct; Session = session; }
    }

    public readonly struct DeskRequestCompletedEvent : IDomainEvent
    {
        public readonly CustomerSessionId SessionId;
        public readonly bool Success;
        public DeskRequestCompletedEvent(CustomerSessionId sessionId, bool success)
        { SessionId = sessionId; Success = success; }
    }

    public readonly struct DeskDisplayData
    {
        public readonly CustomerSessionId SessionId;
        public readonly int OrderId;
        public readonly DeskRequestType RequestType;
        public DeskDisplayData(DeskSession visit)
        { SessionId = visit.SessionId; OrderId = visit.ExpectedOrderId; RequestType = visit.RequestType; }
    }

    public readonly struct CustomerDismissedEvent : IDomainEvent
    {
        public readonly CustomerSessionId SessionId;
        public CustomerDismissedEvent(CustomerSessionId sessionId) => SessionId = sessionId;
    }

    public interface IOrderAssignmentGateway
    {
        bool TryAssignRegisteredOrder(string actorRuntimeId, out int orderId);
        void ReleaseAssignment(int orderId);
    }
    public interface IOrderCompletionGateway { void MarkOrderCompleted(int orderId); }
    public interface IOrderLossGateway { void MarkOrderLost(int orderId); }
}
