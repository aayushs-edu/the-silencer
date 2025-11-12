using UnityEngine;

public class GunPivot : MonoBehaviour
{
    [Header("Pivot Settings")]
    [SerializeField] private float pivotRadius = 0.5f;
    [SerializeField] private Transform gunTransform;

    [Header("Camera Reference")]
    [SerializeField] private Camera mainCamera;

    private void Start()
    {
        // Get main camera if not assigned
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        // Try to find gun transform if not assigned
        if (gunTransform == null && transform.childCount > 0)
        {
            gunTransform = transform.GetChild(0);
        }
    }

    private void Update()
    {
        RotatePivotTowardMouse();
        PositionGunOnCircle();
    }

    private void RotatePivotTowardMouse()
    {
        if (mainCamera == null) return;

        // Get mouse position in world space
        Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePosition.z = 0f;

        // Calculate direction from pivot to mouse
        Vector3 direction = mousePosition - transform.position;

        // Calculate angle and rotate the pivot
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void PositionGunOnCircle()
    {
        if (gunTransform == null) return;

        // Position the gun at the configured radius along the pivot's right direction
        gunTransform.localPosition = Vector3.right * pivotRadius;
    }

    // Visualize the pivot radius in the editor
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, pivotRadius);

        // Draw a line from pivot center to the gun position
        if (gunTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, gunTransform.position);
        }
    }
}
