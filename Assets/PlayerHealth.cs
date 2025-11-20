using UnityEngine;
using Unity.Cinemachine;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;

    [Header("Animation")]
    [SerializeField] private Animator animator;

    [Header("Damage Settings")]
    [SerializeField] private float damageCooldown = 0.5f; // Invincibility frames
    private float lastDamageTime = -Mathf.Infinity;

    [Header("Death Settings")]
    [SerializeField] private float deathDelay = 2f; // Time before destroying player after death

    [Header("Visual Effects")]
    [SerializeField] private HealthBar healthBar;
    [SerializeField] private GameObject damageParticlePrefab;
    [SerializeField] private Transform damageParticleSpawnPoint;
    [SerializeField] private CameraShake cameraShake;
    [SerializeField] private HealthVignette healthVignette;

    [Header("Camera Shake Settings")]
    [SerializeField] private float damageShakeIntensity = 3f;
    [SerializeField] private float damageShakeDuration = 0.2f;
    [SerializeField] private float deathShakeIntensity = 5f;
    [SerializeField] private float deathShakeDuration = 0.5f;

    [Header("Death Camera Zoom")]
    [SerializeField] private CinemachineCamera playerCam;
    [SerializeField] private float deathZoomSize = 3f; // Smaller = more zoomed in
    [SerializeField] private float deathZoomSpeed = 2f;
    private float originalCameraSize;
    private bool isZoomingOnDeath = false;

    private bool isDead = false;

    void Start()
    {
        currentHealth = maxHealth;

        // Get animator if not assigned
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        // Auto-find components if not assigned
        if (cameraShake == null)
        {
            cameraShake = FindFirstObjectByType<CameraShake>();
        }

        if (healthVignette == null)
        {
            healthVignette = FindFirstObjectByType<HealthVignette>();
        }

        if (healthBar == null)
        {
            healthBar = FindFirstObjectByType<HealthBar>();
        }

        if (playerCam == null)
        {
            playerCam = FindFirstObjectByType<CinemachineCamera>();
        }

        // Store original camera size
        if (playerCam != null)
        {
            originalCameraSize = playerCam.Lens.OrthographicSize;
        }

        // Initialize health bar
        if (healthBar != null)
        {
            healthBar.SetHealth(1f);
        }

        // Initialize vignette
        if (healthVignette != null)
        {
            healthVignette.UpdateHealthVignette(1f);
        }
    }

    void Update()
    {
        // Handle death camera zoom
        if (isZoomingOnDeath && playerCam != null)
        {
            float currentSize = playerCam.Lens.OrthographicSize;
            float newSize = Mathf.Lerp(currentSize, deathZoomSize, Time.deltaTime * deathZoomSpeed);
            playerCam.Lens.OrthographicSize = newSize;
        }
    }

    public void TakeDamage(float damage)
    {
        if (isDead) return;

        // Check damage cooldown (invincibility frames)
        if (Time.time - lastDamageTime < damageCooldown)
            return;

        lastDamageTime = Time.time;
        currentHealth -= damage;

        Debug.Log($"Player took {damage} damage. Health: {currentHealth}/{maxHealth}");

        // Update health percentage
        float healthPercentage = GetHealthPercentage();

        // Update health bar
        if (healthBar != null)
        {
            healthBar.SetHealth(healthPercentage);
        }

        // Update vignette effect
        if (healthVignette != null)
        {
            healthVignette.UpdateHealthVignette(healthPercentage);
            healthVignette.FlashDamage();
        }

        // Camera shake
        if (cameraShake != null)
        {
            cameraShake.ShakeCamera(damageShakeIntensity, damageShakeDuration);
        }

        // Spawn damage particles
        if (damageParticlePrefab != null)
        {
            Vector3 spawnPos = damageParticleSpawnPoint != null ? damageParticleSpawnPoint.position : transform.position;
            GameObject particles = Instantiate(damageParticlePrefab, spawnPos, Quaternion.identity);
            Destroy(particles, 2f);
        }

        // Play damage animation
        if (animator != null)
        {
            animator.SetTrigger("TakeDamage");
        }

        // Check for death
        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        currentHealth = 0;

        Debug.Log("Player died!");

        // Update health bar to zero
        if (healthBar != null)
        {
            healthBar.SetHealth(0f);
        }

        // Death camera shake
        if (cameraShake != null)
        {
            cameraShake.ShakeCamera(deathShakeIntensity, deathShakeDuration);
        }

        // Start death camera zoom
        if (playerCam != null)
        {
            isZoomingOnDeath = true;
            playerCam.GetComponent<CinemachinePositionComposer>().TargetOffset = new Vector3(0, 0, 0);
        }

        // Play death animation
        if (animator != null)
        {
            animator.SetTrigger("Death");
        }

        // Disable player controls
        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.enabled = false;
        }

        // Optional: Destroy player after delay or trigger game over
        // Destroy(gameObject, deathDelay);
    }

    public void Heal(float amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        Debug.Log($"Player healed {amount}. Health: {currentHealth}/{maxHealth}");

        // Update health percentage
        float healthPercentage = GetHealthPercentage();

        // Update health bar
        if (healthBar != null)
        {
            healthBar.SetHealth(healthPercentage);
        }

        // Update vignette effect
        if (healthVignette != null)
        {
            healthVignette.UpdateHealthVignette(healthPercentage);
        }
    }

    public bool IsDead()
    {
        return isDead;
    }

    public float GetCurrentHealth()
    {
        return currentHealth;
    }

    public float GetMaxHealth()
    {
        return maxHealth;
    }

    public float GetHealthPercentage()
    {
        return currentHealth / maxHealth;
    }
}
