using System;
using System.Collections.Generic;

namespace Core
{
    /// <summary>
    /// Простая реализация типизированной шины событий.
    ///
    /// Хранится в VContainer как Singleton, то есть на одну игровую сессию
    /// существует один экземпляр шины.
    /// </summary>
    public sealed class DomainEventBus : IDomainEventBus
    {
        // Ключ — конкретный тип domain event.
        // Значение — список всех обработчиков, которые подписаны именно на этот тип.
        private readonly Dictionary<Type, List<Delegate>> _handlers = new();
        // Copy-on-Write cached snapshots: rebuilt only on Subscribe/Unsubscribe so Publish allocates 0 bytes.
        private readonly Dictionary<Type, Delegate[]> _snapshots = new();
        private readonly IGameLogger logger;
        public DomainEventBus(IGameLogger logger = null) => this.logger = logger ?? NullGameLogger.Instance;

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
            where TEvent : IDomainEvent
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            Type eventType = typeof(TEvent);

            if (!_handlers.TryGetValue(eventType, out List<Delegate> listeners))
            {
                listeners = new List<Delegate>();
                _handlers.Add(eventType, listeners);
            }

            listeners.Add(handler);
            _snapshots[eventType] = listeners.ToArray();

            // Возвращаем IDisposable вместо отдельного Unsubscribe наружу.
            // Благодаря этому consumer хранит один "билет подписки" и в Dispose()
            // гарантированно отписывается, не вспоминая точную сигнатуру события.
            return new Subscription(() => Unsubscribe(handler));
        }

        public void Publish<TEvent>(TEvent evt)
            where TEvent : IDomainEvent
        {
            if (!_snapshots.TryGetValue(typeof(TEvent), out Delegate[] snapshot) || snapshot.Length == 0)
                return;

            // Snapshot is immutable per Subscribe/Unsubscribe, so listeners can safely unsubscribe
            // during Publish() with zero per-publish managed allocations.
            CommittedObservers.Notify(snapshot, evt, logger, "Events");
        }

        private void Unsubscribe<TEvent>(Action<TEvent> handler)
            where TEvent : IDomainEvent
        {
            Type eventType = typeof(TEvent);

            if (!_handlers.TryGetValue(eventType, out List<Delegate> listeners))
                return;

            listeners.Remove(handler);

            // Пустые списки удаляем, чтобы словарь не рос бесконечно
            // после уничтожения временных систем/экранов/actor'ов.
            if (listeners.Count == 0)
            {
                _handlers.Remove(eventType);
                _snapshots.Remove(eventType);
            }
            else
            {
                _snapshots[eventType] = listeners.ToArray();
            }
        }

        /// <summary>
        /// Маленький объект, который выполняет действие отписки ровно один раз.
        /// </summary>
        private sealed class Subscription : IDisposable
        {
            private Action _disposeAction;

            public Subscription(Action disposeAction)
            {
                _disposeAction = disposeAction;
            }

            public void Dispose()
            {
                Action action = _disposeAction;
                _disposeAction = null;
                action?.Invoke();
            }
        }
    }
}
