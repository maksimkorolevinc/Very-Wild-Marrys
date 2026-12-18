using System;

namespace Core
{
    /// <summary>
    /// Обёртка над случайностью.
    ///
    /// Зачем она нужна:
    /// если gameplay-класс вызывает UnityEngine.Random напрямую,
    /// в тесте мы не можем заранее знать, какое значение выпадет.
    /// Через этот интерфейс в игре используется настоящий Random,
    /// а в unit-тесте можно подставить FakeRandomSource с фиксированными значениями.
    /// </summary>
    public interface IRandomSource
    {
        float Value01();

        int Range(int minInclusive, int maxExclusive);

        float Range(float minInclusive, float maxInclusive);
    }

    /// <summary>
    /// Scaled simulation time. Consumers that model movement, AI timeouts or other
    /// simulation behaviour must not also gain access to real/unscaled time.
    /// </summary>
    public interface ISimulationClock
    {
        float Time { get; }
        float DeltaTime { get; }
    }

    /// <summary>
    /// Real/unscaled time. Used only by mechanics whose duration must not change
    /// when simulation speed changes (for example a ten-real-second Slow Time).
    /// </summary>
    public interface IRealTimeClock
    {
        float Time { get; }
        float DeltaTime { get; }
    }

    /// <summary>
    /// Stateful scene-lifetime services implement this when their data belongs to
    /// one gameplay run. Composition resets them at the session boundary.
    /// The contract lives in Core so feature modules do not depend on GameFlow.
    /// </summary>
    public interface ISessionResettable
    {
        void ResetSessionState();
    }

    /// <summary>
    /// Маркерный интерфейс для событий домена игры.
    /// Сам по себе ничего не делает, а только не даёт публиковать в шину
    /// случайные типы, которые не являются игровыми событиями.
    /// </summary>
    public interface IDomainEvent
    {
    }

    /// <summary>
    /// Типизированная шина событий для слабосвязанных систем.
    ///
    /// Важно: это НЕ замена обычным вызовам методов.
    /// Если один класс явно должен попросить другой выполнить действие,
    /// лучше вызвать метод напрямую. Event Bus нужен именно для фактов вида
    /// "заказ обслужен", "actor погиб", "деньги изменились" и т.п.
    /// </summary>
    public interface IDomainEventBus
    {
        IDisposable Subscribe<TEvent>(Action<TEvent> handler)
            where TEvent : IDomainEvent;

        void Publish<TEvent>(TEvent evt)
            where TEvent : IDomainEvent;
    }

    /// <summary>
    /// Абстракция игрового логгера.
    ///
    /// Core остаётся pure C# и не ссылается на UnityEngine.Debug напрямую.
    /// Благодаря этому важные сервисы могут писать подробные runtime-логи,
    /// а unit tests при необходимости подставляют Fake/Null logger.
    /// </summary>
    public interface IGameLogger
    {
        void Info(string category, string message);
        void Warning(string category, string message);
        void Error(string category, string message);
    }

    /// <summary>
    /// Безопасная заглушка. Используется там, где logger не передали явно,
    /// например в маленьком unit test. Никаких сообщений она не печатает.
    /// </summary>
    public sealed class NullGameLogger : IGameLogger
    {
        public static readonly NullGameLogger Instance = new();

        private NullGameLogger() { }

        public void Info(string category, string message) { }
        public void Warning(string category, string message) { }
        public void Error(string category, string message) { }
    }
}
