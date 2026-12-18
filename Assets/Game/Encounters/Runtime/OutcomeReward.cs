using System;
using Actors;
using UnityEngine;
namespace Encounters
{
    [Serializable]
    public sealed class OutcomeReward
    {
        [SerializeField] private ActorOutcomeDefinition outcome;
        [SerializeField] private float reputation;
        [SerializeField, Min(0)] private int minimumPayment, maximumPayment;
        public ActorOutcomeDefinition Outcome => outcome;
        public float Reputation => reputation;
        public int MinimumPayment => Math.Max(0, minimumPayment);
        public int MaximumPayment => Math.Max(MinimumPayment, maximumPayment);
    }
}
