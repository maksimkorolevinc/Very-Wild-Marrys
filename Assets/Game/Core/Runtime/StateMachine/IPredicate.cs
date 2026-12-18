namespace Core.StateMachine
{
    /// <summary>
    /// Predicate отвечает только на вопрос "переход уже можно выполнить?".
    /// Это Strategy для условия transition.
    /// </summary>
    public interface IPredicate
    {
        bool Evaluate();
    }
}
