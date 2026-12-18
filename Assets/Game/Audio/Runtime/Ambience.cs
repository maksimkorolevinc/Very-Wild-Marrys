using System;
using UnityEngine;

public class Ambience : MonoBehaviour
{
    [SerializeField] private Collider area;
    [SerializeField] private Transform player;

    private void Update()
    {
        Vector3 closestPoint = area.ClosestPoint(player.position);
        transform.position = closestPoint;
    }
}
