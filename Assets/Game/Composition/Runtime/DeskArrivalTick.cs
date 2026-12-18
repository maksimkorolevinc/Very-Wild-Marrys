using Orders;
using VContainer.Unity;
namespace Composition
{
    public sealed class DeskArrivalTick : ILateTickable
    {
        private readonly DeskService desk;
        public DeskArrivalTick(DeskService desk) => this.desk = desk;
        public void LateTick() => desk.CommitArrivals();
    }
}
