using System;

namespace Core.StateMachine
{
    /// <summary>
    /// Удобная обёртка над Func&lt;bool&gt;.
    /// Благодаря ей transition можно описывать прямо рядом со сборкой Brain:
    /// At(waiting, leaving, () => WasServed || TimedOut).
    /// </summary>
    public sealed class FuncPredicate : IPredicate
    {
        private readonly Func<bool> _func;

        public FuncPredicate(Func<bool> func)
        {
            _func = func ?? throw new ArgumentNullException(nameof(func));
        }

        public bool Evaluate() => _func.Invoke();
    }
}
