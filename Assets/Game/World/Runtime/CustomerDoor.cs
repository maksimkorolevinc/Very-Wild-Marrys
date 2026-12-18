using System.Collections.Generic;
using Actors;
using UnityEngine;
using VContainer;

/// <summary>A stationary presence sensor. Door owns the open state across all sensors.</summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class CustomerDoor : MonoBehaviour
{
    [SerializeField] private Door door;
    [SerializeField] private SoundData doorBell;
    [SerializeField, Min(0f)] private float closeDelay = 0.3f;
    private AudioService audio;
    private readonly Dictionary<Collider, ActorRoot> occupants = new();
    private readonly List<Collider> gone = new();
    private bool requested;
    private float emptyElapsed;
    [Inject] public void Construct(AudioService service) => audio = service;
    private void Awake()
    {
        if (door == null) door = GetComponentInParent<Door>();
        var body = GetComponent<Rigidbody>();
        if (body != null) { body.isKinematic = true; body.useGravity = false; }
    }

    private void OnTriggerEnter(Collider other)
    {
        var actor = other.GetComponentInParent<ActorRoot>();
        if (actor == null || door == null || occupants.ContainsKey(other)) return;
        occupants.Add(other, actor); emptyElapsed = 0f; requested = true;
        if (door.RequestOpen(this, true))
            audio?.CreateSound().WithSoundData(doorBell).WithPosition(transform.position + Vector3.up * 3f).WithVolume(0.6f).Play();
    }
    private void OnTriggerExit(Collider other) => occupants.Remove(other);

    private void Update()
    {
        if (!requested) return;
        gone.Clear();
        foreach (var pair in occupants)
            if (pair.Key == null || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy ||
                pair.Value == null || !pair.Value.gameObject.activeInHierarchy) gone.Add(pair.Key);
        foreach (var collider in gone) occupants.Remove(collider);
        if (occupants.Count > 0) { emptyElapsed = 0f; return; }
        emptyElapsed += Time.deltaTime;
        if (emptyElapsed < closeDelay) return;
        requested = false; door?.RequestOpen(this, false);
    }
    private void OnDisable()
    {
        occupants.Clear(); emptyElapsed = 0f; requested = false;
        door?.RequestOpen(this, false, immediate: true);
    }
}
