namespace Actors
{

    public interface IActorResolutionService
    {
        bool ResolveOutcome(ActorRoot actor, ActorOutcomeDefinition outcome);
        void Forget(string actorRuntimeId);
    }

    /// <summary>
    /// Capability для телефона покупателя.
    /// Scanner видит scannable-компонент, а тот сообщает Brain'у о факте scan.
    /// </summary>
    public interface IPhoneScanReceiver
    {
        bool HasPhoneBeenScanned { get; }
        bool CanScanPhone { get; }
        void OnPhoneScanned();
    }

    public interface ICustomerReturnPresentation
    {
        void ShowReturn(int orderId, UnityEngine.Transform player);
        void ClearReturn();
    }

    /// <summary>
    /// Порт для звуковой/визуальной обратной связи Actor'а.
    /// Actors module не знает конкретную Unity audio implementation, поэтому
    /// Brain остаётся неизменным при добавлении новых видов Actor presentation.
    /// </summary>
    public interface IActorFeedback
    {
        void PlayOrderScanned();
        void PlayHit();
        void PlayAngry();
        void PlayGrab();
        void PlayEat();
    }

    /// <summary>
    /// Нужен Thief Brain, чтобы показать world-space indicator,
    /// не импортируя Unity presentation implementation в Actors assembly.
    /// </summary>
    public interface IActorIndicatorService
    {
        void Show(UnityEngine.Transform target);
    }

    /// <summary>
    /// Абстракция над коробкой в мире. Actors module не зависит от конкретного
    /// WorldOrderBox/registry implementation.
    /// </summary>
    public interface IBoxTarget
    {
        UnityEngine.Transform Transform { get; }
        bool IsValid { get; }

        /// <summary>
        /// Прикрепляет коробку к Actor. localPosition позволяет сохранить старые
        /// визуальные позы Pig/Thief без знания конкретного prefab в provider'е.
        /// </summary>
        bool Attach(
            UnityEngine.Transform carrier,
            UnityEngine.Vector3 localPosition,
            bool colliderAsTrigger);

        void Drop();
        void ConsumeOrRemove();

        /// <summary>
        /// Освобождает logical reservation без изменения физического состояния
        /// коробки. Нужен, когда Actor передумал идти к выбранной коробке.
        /// </summary>
        void ReleaseReservation();
    }

    public interface IBoxTargetProvider
    {
        /// <summary>
        /// Возвращает И СРАЗУ РЕЗЕРВИРУЕТ случайную свободную коробку.
        /// Поэтому две свиньи (или свинья и вор) не смогут выбрать один target.
        /// </summary>
        IBoxTarget AcquireRandom(string reservationOwnerId, bool forTheft = false);
    }

}
