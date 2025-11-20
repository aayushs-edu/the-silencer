using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum WaveType
{
    Constructive, // Con wave
    Destructive   // De wave
}

public class Wave : MonoBehaviour
{
    [SerializeField] private float dx = 10f;
    [SerializeField] private float amplitude = 5f;
    [SerializeField] private float raycastDistance = 0.5f; // How far ahead to check for walls
    [SerializeField] private float frequency = 2f; // Frequency of oscillation (waves per second)
    private Transform waveChild; // Reference to the visual Wave child
    private TrailRenderer waveChildTrailRenderer; // Reference to the wave child's trail renderer

    [Header("Wave Type")]
    [SerializeField] private WaveType waveType = WaveType.Constructive;

    [Header("Stage Configuration")]
    [SerializeField] private float[] amplitudeStages = { 0.5f, 1f, 1.5f, 2f }; // 4 discrete stages
    [SerializeField] private float[] wavelengthStages = { 10f, 10f, 10f, 10f }; // 4 wavelengths
    [SerializeField] private float[] damagePerStage = { 10f, 20f, 30f, 50f }; // Damage for each stage (0-3)

    [Header("Interference Settings")]
    [SerializeField] private float overlapDetectionRadius = 1.5f; // Overlap circle radius
    [SerializeField] private Color constructiveColor = Color.green;
    [SerializeField] private Color destructiveColor = Color.red;
    [SerializeField] private Color conWaveColor = Color.cyan;
    [SerializeField] private Color deWaveColor = Color.magenta;

    [Header("Wave Decay")]
    [SerializeField] private float maxTravelDistance = 20f; // Distance before wave fully decays
    [SerializeField] private float minAmplitudeThreshold = 0.1f; // Destroy wave below this amplitude
    [SerializeField] private bool decayOverDistance = true; // Enable distance-based decay
    [SerializeField] private bool decayOnBounce = true; // Lose amplitude on wall bounces
    [SerializeField] private float bounceDecayAmount = 0.15f; // Amplitude lost per bounce
    [SerializeField] private float fadeOutDuration = 0.3f; // Time to fade trail before destroying

    private float startTime;
    private LayerMask wallLayerMask; // Layer mask for walls
    private Vector2 previousPosition; // Track previous frame position for swept collision
    private Vector2 spawnPosition; // Track where wave was created
    private float initialAmplitude; // Store initial amplitude for decay calculation
    private int bounceCount = 0;
    private bool isFadingOut = false;
    private float fadeOutStartTime;
    private float initialTrailWidth;

    // Interference state
    private static List<Wave> allWaves = new List<Wave>();
    private bool isInterferingNow = false;
    private float interferenceStartTime;
    [SerializeField] private float interferenceDuration = 1f;
    [SerializeField] private float interferenceSlowSpeed = 2f; // Speed during interference
    private float targetAmplitude;
    private float startAmplitude;
    private Color interferenceColor;
    private float originalSpeed; // Store original dx value

    // Method to set amplitude when spawned
    public void SetAmplitude(float newAmplitude)
    {
        amplitude = newAmplitude;
    }

    // Method to set wavelength (dx) when spawned
    public void SetWavelength(float newDx)
    {
        dx = newDx;
        originalSpeed = newDx; // Store original speed
    }

    // Method to set wave type when spawned
    public void SetWaveType(WaveType type)
    {
        waveType = type;
        UpdateTrailColorForWaveType();
    }

    void Start()
    {
        // Auto-find the wave child if not assigned
        if (waveChild == null && transform.childCount > 0)
        {
            waveChildTrailRenderer = transform.GetComponentInChildren<TrailRenderer>();
            waveChild = waveChildTrailRenderer.transform;
        }

        wallLayerMask = LayerMask.GetMask("Walls");

        startTime = Time.time;

        // Store original speed if not already set
        if (originalSpeed == 0f)
        {
            originalSpeed = dx;
        }

        // Register this wave in the global list
        if (!allWaves.Contains(this))
        {
            allWaves.Add(this);
        }

        // Set initial trail color based on wave type
        UpdateTrailColorForWaveType();

        // Initialize previous position
        previousPosition = transform.position;

        // Initialize decay tracking
        spawnPosition = transform.position;
        initialAmplitude = amplitude;

        // Store initial trail width for fade out
        if (waveChildTrailRenderer != null)
        {
            initialTrailWidth = waveChildTrailRenderer.widthMultiplier;
        }

        // Set entrance effect color and detach it
        Transform entranceEffect = transform.Find("EntranceEffect");
        if (entranceEffect != null)
        {
            // Get the particle system and set its color based on wave type
            ParticleSystem entranceParticles = entranceEffect.GetComponent<ParticleSystem>();
            if (entranceParticles != null)
            {
                var main = entranceParticles.main;
                Color effectColor = (waveType == WaveType.Constructive) ? conWaveColor : deWaveColor;
                main.startColor = effectColor;
            }

            // Detach from parent
            entranceEffect.SetParent(null);
        }
    }

    void OnDestroy()
    {
        // Unregister this wave from the global list
        allWaves.Remove(this);
    }

    void Update()
    {
        // Handle fade out animation
        if (isFadingOut)
        {
            UpdateFadeOut();
            return; // Don't do normal movement/collision during fade
        }

        // Store position before moving, then check collisions after
        MoveRoot();
        CheckForWallAhead();
        CheckForInterference();
        UpdateInterferenceAnimation();

        // Apply distance-based decay
        if (decayOverDistance)
        {
            ApplyDistanceDecay();
        }

        if (waveChild != null)
        {
            OscillateWaveChild();
        }
    }

    private void CheckForWallAhead()
    {
        // SWEPT COLLISION: Cast from previous position to current position
        // This catches walls even if we moved through them in a single frame
        Vector2 currentPos = transform.position;
        Vector2 movementVector = currentPos - previousPosition;
        float movementDistance = movementVector.magnitude;

        // If we moved this frame, check for walls along the path
        if (movementDistance > 0.001f)
        {
            Vector2 movementDirection = movementVector.normalized;

            // Raycast along the movement path
            RaycastHit2D hit = Physics2D.Raycast(previousPosition, movementDirection, movementDistance + raycastDistance, wallLayerMask);

            if (hit.collider != null)
            {
                // Verify we're hitting from the correct side
                float dotProduct = Vector2.Dot(movementDirection, hit.normal);

                // Only reflect if approaching the wall (dot product negative)
                if (dotProduct < -0.01f)
                {
                    Debug.Log($"Wave bounced off {hit.collider.gameObject.name}, dot: {dotProduct:F3}");

                    // Calculate reflection based on our actual movement direction
                    Vector2 normal = hit.normal;
                    Vector2 reflectedDirection = Vector2.Reflect(movementDirection, normal);

                    // Update rotation to match reflected direction
                    float angle = Mathf.Atan2(reflectedDirection.y, reflectedDirection.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, 0f, angle);

                    // Position at the hit point, offset away from wall
                    float offset = 0.2f;
                    transform.position = hit.point + normal * offset;

                    // Update previous position to prevent double-bouncing
                    previousPosition = transform.position;

                    // Apply bounce decay
                    if (decayOnBounce)
                    {
                        bounceCount++;
                        float newAmplitude = amplitude - bounceDecayAmount;

                        if (newAmplitude <= minAmplitudeThreshold)
                        {
                            Debug.Log($"Wave destroyed after {bounceCount} bounces");
                            StartFadeOut();
                            return;
                        }

                        amplitude = newAmplitude;
                        Debug.Log($"Wave bounced! Amplitude reduced to {amplitude:F2}");
                    }
                }
            }
        }

        // Also store position for next frame
        previousPosition = transform.position;
    }

    private void MoveRoot()
    {
        // WaveRoot moves straight to the right (in local space) using transform
        transform.Translate(transform.right * dx * Time.deltaTime, Space.World);
    }

    private void OscillateWaveChild()
    {
        // Calculate wave motion using time for smooth oscillation
        float timeSinceStart = Time.time - startTime;

        // Use angular frequency (2 * PI * frequency) for proper sine wave
        float angularFrequency = 2f * Mathf.PI * frequency;

        // Vertical oscillation (local Y position)
        float yOffset = Mathf.Sin(timeSinceStart * angularFrequency) * amplitude;

        // Set the child's local position (oscillates up and down)
        waveChild.localPosition = new Vector3(0f, yOffset, 0f);
    }

    private void CheckForInterference()
    {
        // Skip if already interfering
        if (isInterferingNow)
            return;

        // Check all other waves for overlap
        foreach (Wave otherWave in allWaves)
        {
            if (otherWave == this || otherWave == null)
                continue;

            // Skip if the other wave is already interfering
            if (otherWave.isInterferingNow)
                continue;

            // Calculate distance between waves
            float distance = Vector3.Distance(transform.position, otherWave.transform.position);

            // Check if waves overlap (within detection radius)
            if (distance <= overlapDetectionRadius)
            {
                // Apply interference
                ApplyInterference(otherWave);
                break; // Only process one interference at a time
            }
        }
    }

    private void ApplyInterference(Wave otherWave)
    {
        bool sameType = (waveType == otherWave.waveType);

        if (sameType)
        {
            // CONSTRUCTIVE INTERFERENCE: Same type waves combine
            // The newer wave (shot last) survives and absorbs the older wave
            float totalAmplitude = amplitude + otherWave.amplitude;

            // Determine which wave is newer based on start time
            bool thisIsNewer = startTime > otherWave.startTime;

            if (thisIsNewer)
            {
                // This wave is newer - it absorbs the other wave
                StartInterference(totalAmplitude, constructiveColor);
                otherWave.StartInterference(0f, constructiveColor);
                Debug.Log($"Constructive interference! Newer wave absorbs older. Total amplitude: {totalAmplitude}");
            }
            else
            {
                // Other wave is newer - it absorbs this wave
                otherWave.StartInterference(totalAmplitude, constructiveColor);
                StartInterference(0f, constructiveColor);
                Debug.Log($"Constructive interference! Newer wave absorbs older. Total amplitude: {totalAmplitude}");
            }
        }
        else
        {
            // DESTRUCTIVE INTERFERENCE: Opposite waves cancel
            // De-wave shrinks to zero, Con-wave loses De-wave's amplitude

            Wave conWave = (waveType == WaveType.Constructive) ? this : otherWave;
            Wave deWave = (waveType == WaveType.Destructive) ? this : otherWave;

            float newConAmplitude = conWave.amplitude - deWave.amplitude;

            if (newConAmplitude <= 0f)
            {
                // De-wave completely cancels Con-wave
                conWave.StartInterference(0f, destructiveColor);
                deWave.StartInterference(0f, destructiveColor);
                Debug.Log($"Destructive interference! Both waves cancelled out");
            }
            else
            {
                // Con-wave reduced, De-wave destroyed
                conWave.StartInterference(newConAmplitude, destructiveColor);
                deWave.StartInterference(0f, destructiveColor);
                Debug.Log($"Destructive interference! Con wave reduced to {newConAmplitude}");
            }
        }
    }

    private void StartInterference(float targetAmp, Color color)
    {
        isInterferingNow = true;
        interferenceStartTime = Time.time;
        startAmplitude = amplitude;
        targetAmplitude = targetAmp;
        interferenceColor = color;

        // Set trail gradient immediately
        SetTrailGradient(color);
    }

    private void UpdateInterferenceAnimation()
    {
        if (!isInterferingNow)
            return;

        float elapsedTime = Time.time - interferenceStartTime;
        float t = Mathf.Clamp01(elapsedTime / interferenceDuration);

        // Smoothly interpolate amplitude over 1 second
        amplitude = Mathf.Lerp(startAmplitude, targetAmplitude, t);

        // Smoothly interpolate speed: slow down to interferenceSlowSpeed, then speed back up
        // First half: slow down from original to slow speed
        // Second half: speed back up from slow speed to original
        if (t < 0.5f)
        {
            // First half: slow down (t goes 0 to 0.5, remap to 0 to 1)
            float slowDownT = t * 2f;
            dx = Mathf.Lerp(originalSpeed, interferenceSlowSpeed, slowDownT);
        }
        else
        {
            // Second half: speed back up (t goes 0.5 to 1, remap to 0 to 1)
            float speedUpT = (t - 0.5f) * 2f;
            dx = Mathf.Lerp(interferenceSlowSpeed, originalSpeed, speedUpT);
        }

        // When animation is complete
        if (t >= 1f)
        {
            isInterferingNow = false;
            dx = originalSpeed; // Ensure we're back to original speed

            // If amplitude reached zero, destroy this wave
            if (targetAmplitude <= 0f)
            {
                Debug.Log($"Wave interference complete - destroying wave");
                Destroy(gameObject);
            }
            else
            {
                // Return to normal wave type color
                UpdateTrailColorForWaveType();
            }
        }
    }

    private void ApplyDistanceDecay()
    {
        // Calculate distance traveled from spawn point
        float distanceTraveled = Vector2.Distance(spawnPosition, transform.position);

        // Calculate decay percentage based on distance
        float decayPercentage = Mathf.Clamp01(distanceTraveled / maxTravelDistance);

        // Calculate target amplitude (lerp from initial to minimum threshold)
        float targetAmplitude = Mathf.Lerp(initialAmplitude, minAmplitudeThreshold, decayPercentage);

        // Only reduce amplitude, never increase it
        if (targetAmplitude < amplitude)
        {
            amplitude = targetAmplitude;
        }

        // Destroy wave if amplitude is too low
        if (amplitude <= minAmplitudeThreshold)
        {
            Debug.Log($"Wave decayed after traveling {distanceTraveled:F2} units");
            StartFadeOut();
        }
    }

    private void StartFadeOut()
    {
        if (isFadingOut) return; // Already fading

        isFadingOut = true;
        fadeOutStartTime = Time.time;
    }

    private void UpdateFadeOut()
    {
        float fadeProgress = (Time.time - fadeOutStartTime) / fadeOutDuration;

        if (waveChildTrailRenderer != null)
        {
            // Lerp trail width to 0
            waveChildTrailRenderer.widthMultiplier = Mathf.Lerp(initialTrailWidth, 0f, fadeProgress);
        }

        // Also fade the waveChild scale
        if (waveChild != null)
        {
            float scale = Mathf.Lerp(1f, 0f, fadeProgress);
            waveChild.localScale = new Vector3(waveChild.localScale.x, scale, waveChild.localScale.z);
        }

        // Destroy when fade is complete
        if (fadeProgress >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private void UpdateTrailColorForWaveType()
    {
        if (waveChildTrailRenderer == null)
            return;

        Color color = (waveType == WaveType.Constructive) ? conWaveColor : deWaveColor;
        SetTrailGradient(color);
    }

    private void SetTrailGradient(Color color)
    {
        if (waveChildTrailRenderer == null)
            return;

        // Create gradient that starts with full color and fades to alpha 0
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0.0f), new GradientColorKey(color, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) }
        );
        waveChildTrailRenderer.colorGradient = gradient;
    }

    public float GetAmplitude()
    {
        return amplitude;
    }

    public WaveType GetWaveType()
    {
        return waveType;
    }

    public float[] GetAmplitudeStages()
    {
        return amplitudeStages;
    }

    public float[] GetWavelengthStages()
    {
        return wavelengthStages;
    }

    public float[] GetDamagePerStage()
    {
        return damagePerStage;
    }

    public int GetStageFromAmplitude(float amp)
    {
        // Find which stage this amplitude corresponds to
        for (int i = amplitudeStages.Length - 1; i >= 0; i--)
        {
            if (amp >= amplitudeStages[i])
            {
                Debug.Log($"[Wave.GetStageFromAmplitude] amp={amp:F2}, amplitudeStages[{i}]={amplitudeStages[i]:F2}, returning stage {i}");
                return i;
            }
        }
        Debug.Log($"[Wave.GetStageFromAmplitude] amp={amp:F2}, no stage found, returning 0");
        return 0;
    }

    void OnDrawGizmos()
    {
        Vector2 currentPos = transform.position;
        Vector2 direction = transform.right;

        // Draw previous position to current position (swept path in magenta)
        if (Application.isPlaying && previousPosition != Vector2.zero)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(previousPosition, currentPos);
            Gizmos.DrawWireSphere(previousPosition, 0.08f);
        }

        // Draw the current forward direction (blue)
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(currentPos, currentPos + direction * raycastDistance);
        Gizmos.DrawWireSphere(currentPos + direction * raycastDistance, 0.1f);

        // Perform the swept raycast like in CheckForWallAhead
        LayerMask wallMask = LayerMask.GetMask("Walls");

        if (Application.isPlaying && previousPosition != Vector2.zero)
        {
            Vector2 movementVector = currentPos - previousPosition;
            float movementDistance = movementVector.magnitude;

            if (movementDistance > 0.001f)
            {
                Vector2 movementDirection = movementVector.normalized;
                RaycastHit2D hit = Physics2D.Raycast(previousPosition, movementDirection, movementDistance + raycastDistance, wallMask);

                if (hit.collider != null)
                {
                    float dotProduct = Vector2.Dot(movementDirection, hit.normal);

                    // Draw hit point (yellow)
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawWireSphere(hit.point, 0.15f);

                    // Draw the surface normal (green)
                    Gizmos.color = Color.green;
                    Gizmos.DrawLine(hit.point, hit.point + hit.normal * 1.0f);
                    Gizmos.DrawWireSphere(hit.point + hit.normal * 1.0f, 0.1f);

                    // Draw the reflected direction (red if valid, orange if invalid)
                    Vector2 reflectedDirection = Vector2.Reflect(movementDirection, hit.normal);
                    Gizmos.color = (dotProduct < -0.01f) ? Color.red : new Color(1f, 0.5f, 0f);
                    Gizmos.DrawLine(hit.point, hit.point + reflectedDirection * 1.0f);
                    Gizmos.DrawWireSphere(hit.point + reflectedDirection * 1.0f, 0.1f);

                    // Draw labels
                    #if UNITY_EDITOR
                    UnityEditor.Handles.Label(hit.point + hit.normal * 1.0f, $"Normal\ndot:{dotProduct:F2}");
                    UnityEditor.Handles.Label(hit.point + reflectedDirection * 1.0f, "Reflected");
                    #endif
                }
            }
        }

        // Draw overlap detection radius (cyan wireframe)
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, overlapDetectionRadius);
    }

}
