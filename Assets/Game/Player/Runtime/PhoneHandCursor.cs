using UnityEngine;

/// <summary>
/// Attach this to the PIVOT object (parent of the hand model).
/// The pivot's origin should be at the index fingertip.
///
/// Hierarchy:
///   Smartphone
///     └─ PhoneCollider (BoxCollider on the screen surface)
///     └─ FingerPivot (this script)
///         └─ hand_obj
///             ├─ Hand_Model (SkinnedMeshRenderer)
///             └─ Hand_Armature
///
/// This script has no dependency on the input router.
/// PhoneAction controls this GameObject as part of phone presentation.
/// When active, the pivot raycasts from camera through cursor onto the
/// phone collider and moves the fingertip to the hit point.
/// </summary>
public class PhoneHandCursor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Collider phoneCollider;
    
    [Header("Smoothing")]
    [SerializeField] private float followSpeed = 15f;
    
    private Vector3 targetWorldPosition;
    
    private void OnEnable()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
            
        targetWorldPosition = transform.position;
    }
    
    private void Update()
    {
        if (mainCamera == null || phoneCollider == null) return;
        
        // Raycast from camera through mouse onto the phone collider
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        
        if (phoneCollider.Raycast(ray, out RaycastHit hit, 100f))
        {
            targetWorldPosition = hit.point;
        }
        
        // Smooth follow
        transform.position = Vector3.Lerp(
            transform.position,
            targetWorldPosition,
            followSpeed * Time.deltaTime
        );
    }
}
