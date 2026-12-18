using System;
using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Unity-side layout очереди у стойки.
    ///
    /// DeskService знает ПОРЯДОК людей, но не должен знать координаты сцены.
    /// Этот компонент делает обратное: знает только точки в мире и ничего не
    /// знает про order/reputation/customer logic.
    /// </summary>
    public sealed class DeskQueueLayout : MonoBehaviour
    {
        [SerializeField] private Transform deskPoint;
        [SerializeField] private Transform[] waitingPoints = Array.Empty<Transform>();
        [SerializeField] private Transform playerTarget;

        public Vector3 DeskPosition =>
            deskPoint != null ? deskPoint.position : transform.position;

        /// <summary>
        /// Scene anchor of the real service desk.
        ///
        /// Infrastructure may use this Transform as a connectivity target when it
        /// validates NavMesh spawn positions. Exposing the authored point is safer
        /// than making the spawner guess which NavMesh island belongs to gameplay.
        /// </summary>
        public Transform DeskTransform => deskPoint;

        public Transform PlayerTarget => playerTarget;

        /// <summary>
        /// queueIndex=0 — стойка. queueIndex=1 — первый ожидающий и т.д.
        /// Если клиентов больше подготовленных точек, продолжаем линию очереди
        /// по направлению последних двух points вместо того, чтобы ставить всех
        /// в одну и ту же позицию.
        /// </summary>
        public Vector3 GetPositionForQueueIndex(int queueIndex)
        {
            if (queueIndex <= 0 || waitingPoints == null || waitingPoints.Length == 0)
                return DeskPosition;

            int waitIndex = queueIndex - 1;

            if (waitIndex < waitingPoints.Length && waitingPoints[waitIndex] != null)
                return waitingPoints[waitIndex].position;

            Transform last = waitingPoints[waitingPoints.Length - 1];

            if (last == null)
                return DeskPosition;

            Vector3 direction;

            if (waitingPoints.Length >= 2 &&
                waitingPoints[waitingPoints.Length - 2] != null)
            {
                direction =
                    last.position -
                    waitingPoints[waitingPoints.Length - 2].position;
            }
            else
            {
                direction = last.position - DeskPosition;
            }

            if (direction.sqrMagnitude < 0.01f)
                direction = transform.forward;

            float spacing = Mathf.Max(1.25f, direction.magnitude);
            int extraIndex = waitIndex - waitingPoints.Length + 1;

            return last.position +
                   direction.normalized * spacing * extraIndex;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            Transform configuredDeskPoint,
            Transform[] configuredWaitingPoints,
            Transform configuredPlayerTarget)
        {
            deskPoint = configuredDeskPoint;
            waitingPoints = configuredWaitingPoints ?? Array.Empty<Transform>();
            playerTarget = configuredPlayerTarget;
        }
#endif
    }
}
