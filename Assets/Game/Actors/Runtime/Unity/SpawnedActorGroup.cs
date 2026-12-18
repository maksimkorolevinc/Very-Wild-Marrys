using System.Collections.Generic;
using Actors;
using Encounters;
using UnityEngine;
namespace Infrastructure.Unity
{
    /// <summary>Owns the active actors created by one spawner for the current session.</summary>
    internal sealed class SpawnedActorGroup
    {
        private readonly HashSet<ActorRoot> actors = new();
        private bool paused;
        public int Count => actors.Count;
        public void Track(ActorRoot actor)
        {
            if (actor == null || actor.IsResolved || !actors.Add(actor)) return;
            actor.Resolved += Forget; SetPaused(actor, paused);
        }
        private void Forget(ActorRoot actor) { actor.Resolved -= Forget; actors.Remove(actor); }
        public void SetPaused(bool value)
        {
            paused = value;
            foreach (var actor in actors) SetPaused(actor, value);
        }
        private static void SetPaused(ActorRoot actor, bool value)
        {
            if (actor == null) return;
            foreach (var brain in actor.GetComponents<ActorBrain>()) brain.SetSimulationPaused(value);
            actor.GetComponent<NavigationMotor>()?.SetPaused(value);
            actor.GetComponent<ActorDeparture>()?.SetPaused(value);
        }
        public void Clear(EncounterActorMembershipRegistry membership)
        {
            var snapshot = new List<ActorRoot>(actors); actors.Clear();
            foreach (var actor in snapshot)
            {
                if (actor == null) continue;
                actor.Resolved -= Forget;
                actor.GetComponent<ActorActivityRunner>()?.Cancel();
                actor.gameObject.SetActive(false); actor.MarkResolved();
                membership?.Forget(actor.RuntimeId); Object.Destroy(actor.gameObject);
            }
            paused = false;
        }
    }
}
