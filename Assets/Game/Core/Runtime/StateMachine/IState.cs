namespace Core.StateMachine
{
    /// <summary>
    /// Один state твоей FSM.
    ///
    /// Интерфейс намеренно почти один-в-один повторяет старую StateMachine,
    /// чтобы при миграции Actor Brain не пришлось менять привычную модель.
    /// </summary>
    public interface IState
    {
        void OnEnter();
        void Update();
        void FixedUpdate();
        void LateUpdate();
        void OnExit();
    }
}
