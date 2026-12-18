using System;
using UnityEngine;
namespace Actors
{
    public enum CustomerReturnOrigin { FittingRoom, Home }

    [Serializable]
    public sealed class CustomerReturnRule
    {
        [Range(0f, 1f)] public float chance = 0.5f;
        public Vector2 delaySeconds;
    }
    [CreateAssetMenu(menuName = "Very Wild Marry's/Actors/Customer Returns")]
    public sealed class CustomerReturnSettings : ScriptableObject
    {
        [SerializeField] private CustomerReturnRule fittingRoom = new() { delaySeconds = new(10f, 20f) };
        [SerializeField] private CustomerReturnRule home = new() { delaySeconds = new(30f, 60f) };
        [SerializeField] private bool limitWaiting = true;
        [SerializeField] private Vector2 waitingSeconds = new(20f, 40f);
        public Vector2 WaitingSeconds => limitWaiting ? waitingSeconds : Vector2.zero;
        public CustomerReturnRule Rule(CustomerReturnOrigin origin) => origin == CustomerReturnOrigin.FittingRoom ? fittingRoom : home;
    }
}
