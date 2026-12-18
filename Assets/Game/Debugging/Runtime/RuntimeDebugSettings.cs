using System;
using Delivery;
using Encounters;
using GameEvents;
using GameFlow;

namespace Debugging
{
    public enum RuntimeDebugOption
    {
        EncounterAutomatic, EventAutomatic, TruckAutomatic, PrepareActorDependencies,
        IgnoreManualEventRestrictions, FreezeReputation, FreezeStress
    }

    /// <summary>Persistent debug configuration, independent of the dashboard's lifetime.</summary>
    public sealed class RuntimeDebugSettings : IOrderedGameSessionFeature
    {
        private readonly EncounterDirector encounters;
        private readonly GameEventDirector events;
        private readonly DeliveryScheduler deliveries;
        private readonly IReputationDebugControl reputation;
        private readonly PlayerStress stress;
        public int Order => -9500; // Apply after the gameplay reset and before directors start.

        public RuntimeDebugSettings(EncounterDirector encounters, GameEventDirector events,
            DeliveryScheduler deliveries, IReputationDebugControl reputation, PlayerStress stress)
        {
            this.encounters = encounters; this.events = events; this.deliveries = deliveries;
            this.reputation = reputation; this.stress = stress;
        }

        public bool Get(RuntimeDebugOption option, bool fallback) => RuntimeDebugPreferences.GetBool(option, fallback);
        public void Set(RuntimeDebugOption option, bool value)
        {
            RuntimeDebugPreferences.SetBool(option, value);
            Apply(option, value);
        }

        public void ApplySavedSettings()
        {
            foreach (RuntimeDebugOption option in Enum.GetValues(typeof(RuntimeDebugOption)))
                if (RuntimeDebugPreferences.Has(option)) Apply(option, Get(option, false));
        }

        private void Apply(RuntimeDebugOption option, bool value)
        {
            switch (option)
            {
                case RuntimeDebugOption.EncounterAutomatic: encounters.SetAutomaticEnabled(value); break;
                case RuntimeDebugOption.EventAutomatic: events.SetAutomaticEnabled(value); break;
                case RuntimeDebugOption.TruckAutomatic: deliveries.SetAutomaticEnabled(value); break;
                case RuntimeDebugOption.FreezeReputation: reputation.SetFrozen(value); break;
                case RuntimeDebugOption.FreezeStress: stress.SetDebugFrozen(value); break;
                case RuntimeDebugOption.PrepareActorDependencies:
                case RuntimeDebugOption.IgnoreManualEventRestrictions: break;
                default: throw new ArgumentOutOfRangeException(nameof(option));
            }
        }

        public void StartSession() => ApplySavedSettings();
        public void PauseSession() { }
        public void ResumeSession() { }
        public void StopSession() { }
    }
}
