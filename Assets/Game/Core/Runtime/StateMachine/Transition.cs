using System;

namespace Core.StateMachine
{
    /// <summary>
    /// Immutable runtime-связка "куда перейти + при каком условии".
    /// </summary>
    public sealed class Transition : ITransition
    {
        public IState To { get; }
        public IPredicate Condition { get; }

        public Transition(IState to, IPredicate condition)
        {
            To = to ?? throw new ArgumentNullException(nameof(to));
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        }
    }
}
