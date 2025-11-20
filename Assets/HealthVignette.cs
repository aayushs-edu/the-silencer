using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class HealthVignette : MonoBehaviour
{
    [Header("Vignette Settings")]
    [SerializeField] private Volume postProcessVolume;
    [SerializeField] private float maxVignetteIntensity = 0.5f;
    [SerializeField] private Color damageColor = new Color(1f, 0f, 0f, 1f); // Red
    [SerializeField] private float vignetteSmoothSpeed = 5f;

    [Header("Flash Effect")]
    [SerializeField] private float flashIntensity = 0.7f;
    [SerializeField] private float flashDuration = 0.1f;

    [Header("Crouch Vignette")]
    [SerializeField] private float crouchVignetteIntensity = 0.3f;
    [SerializeField] private Color crouchColor = new Color(0f, 0f, 0f, 1f); // Black

    private Vignette vignette;
    private float targetHealthVignetteIntensity;
    private float targetCrouchVignetteIntensity;
    private float currentFlashTimer;
    private bool isFlashing;
    private bool isCrouching;

    void Start()
    {
        // Get vignette from post-process volume
        if (postProcessVolume != null && postProcessVolume.profile.TryGet(out vignette))
        {
            vignette.intensity.value = 0f;
            vignette.color.value = damageColor;
        }
        else
        {
            Debug.LogWarning("HealthVignette: No Vignette found in post-process volume!");
        }
    }

    void Update()
    {
        if (vignette == null) return;

        // Handle flash effect
        if (isFlashing)
        {
            currentFlashTimer -= Time.deltaTime;
            if (currentFlashTimer <= 0f)
            {
                isFlashing = false;
            }
        }

        // Determine which vignette effect takes priority
        float targetIntensity;
        Color targetColor;

        if (isFlashing)
        {
            // Flash takes highest priority
            targetIntensity = flashIntensity;
            targetColor = damageColor;
        }
        else if (isCrouching)
        {
            // Crouch vignette takes priority over health when crouching
            targetIntensity = Mathf.Max(targetCrouchVignetteIntensity, targetHealthVignetteIntensity);
            targetColor = isCrouching ? crouchColor : damageColor;
        }
        else
        {
            // Normal health vignette
            targetIntensity = targetHealthVignetteIntensity;
            targetColor = damageColor;
        }

        // Smoothly lerp to target intensity and color
        vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, targetIntensity, Time.deltaTime * vignetteSmoothSpeed);
        vignette.color.value = Color.Lerp(vignette.color.value, targetColor, Time.deltaTime * vignetteSmoothSpeed);
    }

    public void UpdateHealthVignette(float healthPercentage)
    {
        if (vignette == null) return;

        // Calculate vignette intensity based on missing health
        // 100% health = 0 intensity, 0% health = max intensity
        targetHealthVignetteIntensity = Mathf.Lerp(maxVignetteIntensity, 0f, healthPercentage);
    }

    public void FlashDamage()
    {
        if (vignette == null) return;

        isFlashing = true;
        currentFlashTimer = flashDuration;
    }

    public void ResetVignette()
    {
        if (vignette == null) return;

        targetHealthVignetteIntensity = 0f;
        targetCrouchVignetteIntensity = 0f;
        vignette.intensity.value = 0f;
        isFlashing = false;
        isCrouching = false;
    }

    public void SetCrouching(bool crouching)
    {
        if (vignette == null) return;

        isCrouching = crouching;
        targetCrouchVignetteIntensity = crouching ? crouchVignetteIntensity : 0f;
    }
}
