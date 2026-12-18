using UnityEngine;

// Attach this to a child GameObject with a Collider set as Trigger
[RequireComponent(typeof(Collider))]
public class CameraZone : MonoBehaviour
{
    [Tooltip("Reference to the parent CameraController. Auto-assigned by parent on Awake.")]
    [SerializeField] private CameraController parentCamera;

    [Header("Player Detection")]
    [Tooltip("Optional: Use a specific tag for detecting the player. Leave empty to auto-detect by PlayerMotor component.")]
    public string playerTag = "Player"; // e.g., "Player"

    private Collider _col;

    private void Reset()
    {
        _col = GetComponent<Collider>();
        if (_col != null) _col.isTrigger = true;
    }

    private void Awake()
    {
        _col = GetComponent<Collider>();
        if (_col != null && !_col.isTrigger)
        {
            _col.isTrigger = true;
            //Debug.LogWarning($"[CameraZone] Collider on '{name}' was not set as Trigger. Auto-setting to Trigger.");
        }

        if (parentCamera == null)
        {
            parentCamera = GetComponentInParent<CameraController>();
            if (parentCamera == null)
            {
                //Debug.LogWarning($"[CameraZone] No parent CameraController found for zone '{name}'.");
            }
        }

        //Debug.Log($"[CameraZone] Awake - Zone '{name}' under camera '{(parentCamera ? parentCamera.name : "<none>")}'.");
    }

    public void SetParentCamera(CameraController cam)
    {
        parentCamera = cam;
    }

    public bool ContainsPoint(Vector3 worldPoint)
    {
        if (_col == null) _col = GetComponent<Collider>();
        return _col != null && _col.enabled && _col.bounds.Contains(worldPoint);
    }

    private bool IsPlayerCollider(Collider other)
    {
        if (!string.IsNullOrWhiteSpace(playerTag))
        {
            if (other.CompareTag(playerTag)) return true;
        }

        // Fallback: detect via PlayerMotor component somewhere on the hierarchy
        return other.GetComponentInParent<PlayerMotor>() != null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayerCollider(other)) return;
        if (parentCamera == null)
        {
            //Debug.LogWarning($"[CameraZone] OnTriggerEnter but parent camera is null on zone '{name}'.");
            return;
        }

        parentCamera.NotifyPlayerEntered();
        //Debug.Log($"[CameraZone] Player ENTERED zone '{name}' (camera '{parentCamera.name}').");
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayerCollider(other)) return;
        if (parentCamera == null)
        {
            //Debug.LogWarning($"[CameraZone] OnTriggerExit but parent camera is null on zone '{name}'.");
            return;
        }

        parentCamera.NotifyPlayerExited();
        //Debug.Log($"[CameraZone] Player EXITED zone '{name}' (camera '{parentCamera.name}').");
    }
}
