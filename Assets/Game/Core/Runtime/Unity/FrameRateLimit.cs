using UnityEngine;

public class FrameRateLimit : MonoBehaviour
{
    [SerializeField] private int targetFrameRate = 60;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        QualitySettings.vSyncCount = 0; // Disable VSync
        Application.targetFrameRate = targetFrameRate; // Set the target frame rate
    }

}
