using System.Numerics;
using Unity.Cinemachine;
using UnityEngine;

public static class CinemachinExtensions
{
    private const int DefaultActivePriority = 100;
    private const int DefaultInactivePriority = 0;

    
    public static void SwitchTo(this CinemachineCamera selectedCamera, params CinemachineCamera[] otherCameras)
    {
        SwitchTo(selectedCamera, DefaultActivePriority, DefaultInactivePriority, otherCameras);
    }

    public static void SwitchTo(this CinemachineCamera selectedCamera, 
        int activePriority, 
        int inactivePriority, 
        params CinemachineCamera[] otherCameras)
    {
        if (selectedCamera == null)
        {
            Debug.LogWarning("CinemachinExtensions.SwitchTo was called with a null selectedCamera.");
            return;
        }

        SetState(selectedCamera, true, activePriority);

        if (otherCameras == null || otherCameras.Length == 0)
        {
            return;
        }

        foreach (var camera in otherCameras)
        {
            if (camera == null || ReferenceEquals(camera, selectedCamera))
            {
                continue;
            }

            SetState(camera, false, inactivePriority);
        }
    }

    private static void SetState(CinemachineCamera camera, bool isActive, int priority)
    {
        if (camera == null)
        {
            return;
        }

        camera.Priority = priority;
        camera.enabled = isActive;
    }
}
