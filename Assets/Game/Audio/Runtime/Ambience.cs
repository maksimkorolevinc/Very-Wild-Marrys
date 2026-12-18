using System;
using UnityEngine;

public class Ambience : MonoBehaviour
{
    [SerializeField] private Collider area;
    [SerializeField] private Transform player;

    private Vector3 lastPlayerPosition;
    private bool initialized;

    private void Update()
    {
        if (area == null || player == null) return;
        Vector3 playerPos = player.position;
        if (initialized && (playerPos - lastPlayerPosition).sqrMagnitude < 0.0004f)
            return;

        lastPlayerPosition = playerPos;
        initialized = true;
        transform.position = area.ClosestPoint(playerPos);
    }
}
