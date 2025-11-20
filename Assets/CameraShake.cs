using UnityEngine;
using Unity.Cinemachine;

public class CameraShake : MonoBehaviour
{
    [Header("Camera Shake")]
    private CinemachineCamera virtualCamera;
    private CinemachineBasicMultiChannelPerlin noise;
    private float shakeTimer;
    private float shakeTimerTotal;
    private float startingIntensity;

    [Header("Crouch Zoom")]
    [SerializeField] private float normalOrthographicSize = 5f; // Default camera size
    [SerializeField] private float crouchOrthographicSize = 4f; // Zoomed in size when crouching
    [SerializeField] private float zoomSpeed = 5f; // Speed of zoom transition
    [SerializeField] private HealthVignette healthVignette; // Reference to vignette for crouch effect

    private float targetOrthographicSize;

    void Awake()
    {
        virtualCamera = GetComponent<CinemachineCamera>();
        if (virtualCamera != null)
        {
            noise = virtualCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();

            // Initialize target size from current Cinemachine lens settings
            targetOrthographicSize = virtualCamera.Lens.OrthographicSize;
            normalOrthographicSize = virtualCamera.Lens.OrthographicSize;
        }
    }

    void Update()
    {
        // Handle camera shake
        if (shakeTimer > 0)
        {
            shakeTimer -= Time.deltaTime;

            if (noise != null)
            {
                // Reduce intensity over time for smooth fade out
                float intensity = Mathf.Lerp(startingIntensity, 0f, 1f - (shakeTimer / shakeTimerTotal));
                noise.AmplitudeGain = intensity;
            }

            if (shakeTimer <= 0f)
            {
                // Reset shake
                if (noise != null)
                {
                    noise.AmplitudeGain = 0f;
                }
            }
        }

        // Handle crouch zoom using Cinemachine lens
        if (virtualCamera != null)
        {
            // Smoothly interpolate to target zoom level
            virtualCamera.Lens.OrthographicSize = Mathf.Lerp(
                virtualCamera.Lens.OrthographicSize,
                targetOrthographicSize,
                Time.deltaTime * zoomSpeed
            );
        }
    }

    public void ShakeCamera(float intensity, float duration)
    {
        if (noise != null)
        {
            noise.AmplitudeGain = intensity;
            startingIntensity = intensity;
            shakeTimer = duration;
            shakeTimerTotal = duration;
        }
    }

    public void StopShake()
    {
        shakeTimer = 0f;
        if (noise != null)
        {
            noise.AmplitudeGain = 0f;
        }
    }

    public void SetCrouching(bool crouching)
    {
        targetOrthographicSize = crouching ? crouchOrthographicSize : normalOrthographicSize;

        // Also notify vignette system
        if (healthVignette != null)
        {
            healthVignette.SetCrouching(crouching);
        }
    }
}
