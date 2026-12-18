using System;
using System.Collections.Generic;

namespace Core.StateMachine
{
    /// <summary>
    /// Твоя FSM, перенесённая в новый Core.
    ///
    /// API остался тем же по смыслу: AddTransition, AddAnyTransition,
    /// SetState, Update/FixedUpdate/LateUpdate.
    ///
    /// Два важных свойства реализации:
    /// 1) transitions хранятся в List, а не HashSet — порядок проверки стабилен;
    /// 2) StateNode индексируется самим экземпляром IState, а не его Type — теперь
    ///    один Brain при необходимости может иметь два state одного класса с
    ///    разными параметрами.
    /// </summary>
    public sealed class StateMachine
    {
        /// <summary>
        /// Диагностическое событие перехода FSM.
        /// ActorBrain подписывается на него и печатает понятный Debug.Log вида:
        /// QueueingState -> ShowingPhoneState.
        /// Сам Core при этом ничего не знает про UnityEngine.Debug.
        /// </summary>
        public event Action<IState, IState> StateChanged;

        private StateNode _current;

        private readonly Dictionary<IState, StateNode> _nodes = new();
        private readonly List<ITransition> _anyTransitions = new();

        public IState CurrentState => _current?.State;

        public void Update()
        {
            if (_current == null)
                return;

            ITransition transition = GetTransition();

            if (transition != null)
                ChangeState(transition.To);

            // После перехода Update получает уже новый state.
            _current?.State?.Update();
        }

        public void FixedUpdate()
        {
            _current?.State?.FixedUpdate();
        }

        public void LateUpdate()
        {
            _current?.State?.LateUpdate();
        }

        public void SetState(IState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            StateNode next = GetOrAddNode(state);

            if (_current != null && ReferenceEquals(_current.State, next.State))
                return;

            IState previous = _current?.State;

            _current?.State?.OnExit();
            _current = next;
            _current.State.OnEnter();

            StateChanged?.Invoke(previous, _current.State);
        }

        public void AddTransition(
            IState from,
            IState to,
            IPredicate condition)
        {
            if (from == null)
                throw new ArgumentNullException(nameof(from));
            if (to == null)
                throw new ArgumentNullException(nameof(to));

            GetOrAddNode(from).AddTransition(
                GetOrAddNode(to).State,
                condition);
        }

        public void AddAnyTransition(
            IState to,
            IPredicate condition)
        {
            if (to == null)
                throw new ArgumentNullException(nameof(to));

            _anyTransitions.Add(
                new Transition(
                    GetOrAddNode(to).State,
                    condition));
        }

        private void ChangeState(IState state)
        {
            StateNode next = GetOrAddNode(state);

            if (_current != null && ReferenceEquals(_current.State, next.State))
                return;

            IState previous = _current?.State;

            _current?.State?.OnExit();
            _current = next;
            _current.State?.OnEnter();

            StateChanged?.Invoke(previous, _current?.State);
        }

        private ITransition GetTransition()
        {
            // AnyTransition проверяется первым — это удобный "аварийный" путь:
            // смерть, game over, удар, срочное бегство и т.п.
            for (int i = 0; i < _anyTransitions.Count; i++)
            {
                ITransition transition = _anyTransitions[i];

                // КРИТИЧЕСКАЯ ЗАЩИТА ОТ STARVATION:
                // AnyTransition может вести в тот state, в котором FSM УЖЕ находится.
                // Например OrderCustomer имеет Any(... -> Leaving), пока MustLeave=true.
                // Если не пропустить такой self-transition, GetTransition() будет каждый
                // кадр возвращать его первым и НИКОГДА не дойдёт до локального
                // Leaving -> Finished. Визуально Actor приходит к выходу и навсегда
                // остаётся стоять там.
                //
                // Сам ChangeState() уже умеет игнорировать переход в текущий state,
                // но этого недостаточно: локальные transitions всё равно были бы
                // "голодными". Поэтому self-transition отбрасываем именно здесь.
                if (_current != null &&
                    ReferenceEquals(transition.To, _current.State))
                {
                    continue;
                }

                if (transition.Condition.Evaluate())
                    return transition;
            }

            if (_current == null)
                return null;

            // List делает приоритет явным: transition, который добавили раньше,
            // будет проверен раньше. У HashSet такой гарантии не было.
            for (int i = 0; i < _current.Transitions.Count; i++)
            {
                ITransition transition = _current.Transitions[i];

                // Та же защита для обычных transitions. Сейчас таких переходов
                // почти нет, но FSM должна быть устойчивой и к будущему контенту.
                if (ReferenceEquals(transition.To, _current.State))
                    continue;

                if (transition.Condition.Evaluate())
                    return transition;
            }

            return null;
        }

        private StateNode GetOrAddNode(IState state)
        {
            if (_nodes.TryGetValue(state, out StateNode node))
                return node;

            node = new StateNode(state);
            _nodes.Add(state, node);
            return node;
        }

        private sealed class StateNode
        {
            public IState State { get; }
            public List<ITransition> Transitions { get; } = new();

            public StateNode(IState state)
            {
                State = state;
            }

            public void AddTransition(IState to, IPredicate condition)
            {
                Transitions.Add(new Transition(to, condition));
            }
        }
    }
}
