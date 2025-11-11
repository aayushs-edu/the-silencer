using UnityEngine;

public class Gun : MonoBehaviour
{
    [SerializeField] private GameObject wavePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private ParticleSystem muzzleParticles;
    [SerializeField] private UnityEngine.Rendering.Universal.Light2D chargeLight;

    [Header("Charge Settings")]
    [SerializeField] private float maxChargeTime = 2f;
    [SerializeField] private float[] amplitudeStages = { 2f, 5f, 8f, 12f }; // 4 discrete stages
    [SerializeField] private float[] wavelengthStages = { 10f, 8f, 6f, 4f }; // 4 wavelengths (smaller for higher amplitude)
    [SerializeField] private Sprite[] chargeSprites; // 4 sprites for each charge level

    [Header("Recoil Settings")]
    [SerializeField] private float[] recoilAngles = { 5f, 10f, 15f, 25f }; // 4 recoil angles for each stage (in degrees)
    [SerializeField] private float[] recoilDistances = { 0.1f, 0.2f, 0.3f, 0.5f }; // 4 recoil translation distances
    [SerializeField] private float recoilRecoverySpeed = 5f;

    [Header("Particle Settings")]
    [SerializeField] private Vector2[] particleSpeedRanges =
    {
        new Vector2(2f, 4f),   // Stage 1: Min 2, Max 4
        new Vector2(4f, 6f),   // Stage 2: Min 4, Max 6
        new Vector2(6f, 8f),   // Stage 3: Min 6, Max 8
        new Vector2(8f, 12f)   // Stage 4: Min 8, Max 12
    };

    [Header("Light Settings")]
    [SerializeField] private float[] chargeLightIntensities = { 1f, 2f, 3f, 4f }; // 4 light intensities for each stage

    private float chargeStartTime;
    private bool isCharging;
    private int currentChargeStage;
    private WaveType pendingWaveType; // Store which wave type to shoot
    private float recoilRotation;
    private Vector3 recoilOffset;
    private Vector3 originalPosition;
    private bool isFlipped;
    private Vector3 firePointOriginalLocalPos;

    void Start()
    {
        // Get main camera if not assigned
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        // Get sprite renderer if not assigned
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        // Set initial default sprite
        ResetToDefaultSprite();

        // Store original position for recoil
        originalPosition = transform.localPosition;

        // Store firePoint's original local position
        if (firePoint != null)
        {
            firePointOriginalLocalPos = firePoint.localPosition;
        }

        // Initialize charge light to off
        if (chargeLight != null)
        {
            chargeLight.intensity = 0f;
        }
    }

    void Update()
    {
        RotateTowardMouse();

        // Start charging when left mouse button is pressed (Constructive wave)
        if (Input.GetMouseButtonDown(0))
        {
            isCharging = true;
            chargeStartTime = Time.time;
            currentChargeStage = 0;
            pendingWaveType = WaveType.Constructive; // Left click = Con wave
            UpdateChargeSprite();
            UpdateChargeLight();
        }

        // Start charging when right mouse button is pressed (Destructive wave)
        if (Input.GetMouseButtonDown(1))
        {
            isCharging = true;
            chargeStartTime = Time.time;
            currentChargeStage = 0;
            pendingWaveType = WaveType.Destructive; // Right click = De wave
            UpdateChargeSprite();
            UpdateChargeLight();
        }

        // Update charge level while holding
        if (isCharging)
        {
            float chargeTime = Time.time - chargeStartTime;
            int newStage = GetChargeStage(chargeTime);

            // Update sprite if stage changed
            if (newStage != currentChargeStage)
            {
                currentChargeStage = newStage;
                UpdateChargeSprite();
                UpdateChargeLight();
            }
        }

        // Shoot when left mouse button is released
        if (Input.GetMouseButtonUp(0) && isCharging && pendingWaveType == WaveType.Constructive)
        {
            float chargeTime = Time.time - chargeStartTime;
            Shoot(chargeTime);
            isCharging = false;
            ResetToDefaultSprite();
            TurnOffChargeLight();
        }

        // Shoot when right mouse button is released
        if (Input.GetMouseButtonUp(1) && isCharging && pendingWaveType == WaveType.Destructive)
        {
            float chargeTime = Time.time - chargeStartTime;
            Shoot(chargeTime);
            isCharging = false;
            ResetToDefaultSprite();
            TurnOffChargeLight();
        }

        // Recover from recoil rotation
        if (Mathf.Abs(recoilRotation) > 0.1f)
        {
            recoilRotation = Mathf.Lerp(recoilRotation, 0f, recoilRecoverySpeed * Time.deltaTime);
        }
        else if (recoilRotation != 0f)
        {
            recoilRotation = 0f;
        }

        // Recover from recoil translation
        if (recoilOffset.magnitude > 0.01f)
        {
            recoilOffset = Vector3.Lerp(recoilOffset, Vector3.zero, recoilRecoverySpeed * Time.deltaTime);
            transform.localPosition = originalPosition + recoilOffset;
        }
        else if (recoilOffset != Vector3.zero)
        {
            recoilOffset = Vector3.zero;
            transform.localPosition = originalPosition;
        }
    }

    private void RotateTowardMouse()
    {
        // Get mouse position in world space
        Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePosition.z = 0f; // Keep z at 0 for 2D

        // Calculate direction from gun to mouse
        Vector3 direction = mousePosition - transform.position;

        // Calculate angle and rotate the gun
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        // Apply rotation with recoil offset
        transform.rotation = Quaternion.Euler(0f, 0f, angle + recoilRotation);

        // Flip sprite when aiming to the left (angle between 90 and 270 degrees)
        if (spriteRenderer != null)
        {
            bool shouldFlip = angle > 90f || angle < -90f;

            if (shouldFlip != isFlipped)
            {
                isFlipped = shouldFlip;
                spriteRenderer.flipY = isFlipped;

                // Adjust firePoint position when flipped
                if (firePoint != null)
                {
                    Vector3 newPos = firePointOriginalLocalPos;
                    if (isFlipped)
                    {
                        // Mirror the Y position when flipped
                        newPos.y = -firePointOriginalLocalPos.y;
                    }
                    firePoint.localPosition = newPos;
                }
            }
        }
    }

    private void Shoot(float chargeTime)
    {
        if (wavePrefab != null)
        {
            // Calculate which stage based on charge time
            int stage = GetChargeStage(chargeTime);
            float amplitude = amplitudeStages[stage];
            float wavelength = wavelengthStages[stage];

            // Instantiate wave at fire point
            Vector3 spawnPosition = firePoint.position;
            Quaternion spawnRotation = transform.rotation;

            GameObject waveObject = Instantiate(wavePrefab, spawnPosition, spawnRotation);

            // Set the amplitude, wavelength, and wave type on the spawned wave
            Wave wave = waveObject.GetComponent<Wave>();
            if (wave != null)
            {
                wave.SetAmplitude(amplitude);
                wave.SetWavelength(wavelength);
                wave.SetWaveType(pendingWaveType);
            }

            // Apply recoil based on charge stage
            ApplyRecoil(stage);
        }
        else
        {
            Debug.LogWarning("Wave prefab is not assigned in the Gun script!");
        }
    }

    private void ApplyRecoil(int stage)
    {
        // Apply rotational recoil (kick upward)
        float recoilAngle = recoilAngles[stage];

        // Positive angle kicks upward when aiming right, negative when flipped
        recoilRotation = isFlipped ? -recoilAngle : recoilAngle;

        // Apply translational recoil (push backwards)
        float recoilDistance = recoilDistances[stage];
        recoilOffset = -transform.right * recoilDistance;

        // Update particle system speed based on charge stage
        UpdateMuzzleParticles(stage);
    }

    private void UpdateMuzzleParticles(int stage)
    {
        if (muzzleParticles != null && stage < particleSpeedRanges.Length)
        {
            var main = muzzleParticles.main;
            Vector2 speedRange = particleSpeedRanges[stage];

            // Set the start speed to a random value between min and max
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedRange.x, speedRange.y);

            // Play the particle system
            muzzleParticles.Play();
        }
    }

    private int GetChargeStage(float chargeTime)
    {
        // Divide the max charge time into equal segments for each stage
        float timePerStage = maxChargeTime / amplitudeStages.Length;

        // Calculate stage index (0 to 3)
        int stage = Mathf.FloorToInt(chargeTime / timePerStage);

        // Clamp to valid stage range
        stage = Mathf.Clamp(stage, 0, amplitudeStages.Length - 1);

        return stage;
    }

    private void UpdateChargeSprite()
    {
        if (spriteRenderer == null)
        {
            Debug.LogWarning("SpriteRenderer is null! Cannot update charge sprite.");
            return;
        }

        if (chargeSprites == null || chargeSprites.Length == 0)
        {
            Debug.LogWarning("Charge sprites array is empty! Assign sprites in the Inspector.");
            return;
        }

        if (chargeSprites.Length > currentChargeStage)
        {
            spriteRenderer.sprite = chargeSprites[currentChargeStage];
        }
    }

    private void ResetToDefaultSprite()
    {
        if (spriteRenderer != null && chargeSprites != null && chargeSprites.Length > 0)
        {
            spriteRenderer.sprite = chargeSprites[0];
        }
    }

    private void UpdateChargeLight()
    {
        if (chargeLight != null && chargeLightIntensities.Length > currentChargeStage)
        {
            chargeLight.intensity = chargeLightIntensities[currentChargeStage];
        }
    }

    private void TurnOffChargeLight()
    {
        if (chargeLight != null)
        {
            chargeLight.intensity = 0f;
        }
    }
}
