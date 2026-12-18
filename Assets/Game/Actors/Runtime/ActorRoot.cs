using System;
using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Корень конкретного runtime Actor'а.
    ///
    /// Это не Brain и не тип покупателя. ActorRoot только хранит общую identity
    /// экземпляра и сообщает Encounter-системе, когда этот Actor закончил свою роль.
    /// Поведение позже будет жить в ActorBrain + твоей FSM.
    /// </summary>
    public sealed class ActorRoot : MonoBehaviour
    {
        public event Action<ActorRoot> Resolved;

        public string RuntimeId { get; private set; }
        public ActorDefinition Definition { get; private set; }
        public bool IsResolved { get; private set; }

        /// <summary>
        /// Точка, из которой был создан именно этот экземпляр Actor'а.
        /// Для обычного покупателя/вора она одновременно служит точкой выхода.
        /// Храним Vector3, а не Transform, чтобы Actor не зависел от lifetime
        /// scene spawn-point GameObject.
        /// </summary>
        public Vector3 SpawnPosition { get; private set; }
        public Vector3 ExitPosition { get; private set; }

        public void Initialize(
            ActorDefinition definition,
            Vector3 spawnPosition, Vector3 exitPosition)
        {
            Definition = definition;
            SpawnPosition = spawnPosition;
            ExitPosition = exitPosition;

            // RuntimeId уникален именно для этого spawned экземпляра.
            // StableId у ActorDefinition, наоборот, одинаков для всех экземпляров одного типа.
            RuntimeId = Guid.NewGuid().ToString("N");
            IsResolved = false;
        }

        public void MarkResolved()
        {
            if (IsResolved)
                return;

            IsResolved = true;
            Resolved?.Invoke(this);
        }

        /// <summary>
        /// Проверка "Actor действительно дошёл до своей точки выхода".
        ///
        /// Сравниваем горизонтальное расстояние отдельно от Y. Spawn point может быть
        /// authoring Transform чуть выше/ниже NavMesh, а Agent при этом честно дошёл
        /// до правильного места на полу. Обычный Vector3.Distance из-за разницы по Y
        /// иногда не давал завершить Encounter, хотя Actor визуально уже стоял у выхода.
        /// </summary>
        public bool IsNearExit(
            float horizontalTolerance = 2f,
            float verticalTolerance = 3f)
        {
            Vector3 delta = transform.position - ExitPosition;

            if (Mathf.Abs(delta.y) > Mathf.Max(0.1f, verticalTolerance))
                return false;

            delta.y = 0f;
            return delta.sqrMagnitude <=
                   Mathf.Max(0.1f, horizontalTolerance) *
                   Mathf.Max(0.1f, horizontalTolerance);
        }

        private void OnDestroy()
        {
            // Если Actor уничтожили каким-то внешним способом и Brain не успел
            // вызвать MarkResolved(), Encounter всё равно должен завершиться,
            // иначе его active-count/tag зависнет навсегда.
            if (!IsResolved)
                MarkResolved();
        }
    }
}
