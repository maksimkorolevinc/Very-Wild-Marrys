using System;

namespace Delivery
{
    /// <summary>
    /// Application layer видит truck как маленький порт lifecycle.
    /// SplineAnimate/GameObject остаются деталями TruckController.
    /// </summary>
    public interface IDeliveryTruck
    {
        event Action ReadyToUnload;
        event Action DeliveryCompleted;

        bool IsBusy { get; }

        void StartDelivery();
        void Pause();
        void Resume();
        void Cancel();
    }
}
