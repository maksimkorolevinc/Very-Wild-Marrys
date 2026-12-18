using System;
using Core;
using Orders;
using VContainer.Unity;
using WorldCleaning;
namespace Composition
{
    public sealed class ActionFeedbackEntryPoint : IStartable, IDisposable
    {
        private readonly IDomainEventBus events;
        private readonly ActionFeedbackView view;
        private IDisposable cleaned, served;
        public ActionFeedbackEntryPoint(IDomainEventBus eventBus, ActionFeedbackView feedbackView) { events = eventBus; view = feedbackView; }
        public void Start()
        {
            cleaned = events.Subscribe<DirtCleanedEvent>(_ => view.Show(ActionFeedbackResult.Success));
            served = events.Subscribe<DeskRequestCompletedEvent>(result => view.Show(result.Success ? ActionFeedbackResult.Success : ActionFeedbackResult.Failure));
        }
        public void Dispose() { cleaned?.Dispose(); served?.Dispose(); }
    }
}
