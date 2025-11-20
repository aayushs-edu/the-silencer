using UnityEngine;

public class Skull : Enemy
{
    [Header("Movement")]
    [SerializeField] private Rigidbody2D rb;

    [Header("Burst Movement Settings")]
    [SerializeField] private float burstSpeed = 5f; // Speed during burst movement
    [SerializeField] private float burstDuration = 0.5f; // How long each burst lasts
    [SerializeField] private float burstCooldown = 1f; // Time between bursts
    [SerializeField] private int burstsBeforeAttack = 3; // Number of bursts before attacking

    private bool isBursting = false;
    private float burstStartTime;
    private int burstCount = 0;
    private float lastBurstTime = -Mathf.Infinity;
    private Vector2 burstDirection;

    [Header("Hover Settings")]
    [SerializeField] private float hoverRadius = 1f; // How far to wander while hovering
    [SerializeField] private float hoverSpeed = 1f; // Speed of idle hovering movement
    [SerializeField] private float hoverChangeInterval = 2f; // Time before changing hover direction

    [Header("Oscillation Settings")]
    [SerializeField] private float verticalOscillationAmplitude = 0.3f; // How much to bob up/down
    [SerializeField] private float verticalOscillationSpeed = 1.5f; // Speed of vertical bobbing
    [SerializeField] private float horizontalNoiseScale = 0.5f; // How much horizontal drift
    [SerializeField] private float noiseFrequency = 0.5f; // Speed of Perlin noise changes

    private Vector2 hoverTarget;
    private Vector2 startPosition;
    private float lastHoverChangeTime;
    private float noiseOffsetX; // Unique offset for Perlin noise
    private float noiseOffsetY;

    [Header("Player Detection")]
    [SerializeField] private float detectionRange = 8f;
    [SerializeField] private Transform player;
    [SerializeField] private float horizontalOffset = 2f; // Stay this far horizontally from player (not directly above)

    [Header("Aggro System")]
    [SerializeField] private float aggroRange = 15f; // Extended detection range when aggro'd
    [SerializeField] private float aggroDuration = 10f; // How long aggro lasts after being hit
    [SerializeField] private float aggroDecayRate = 1f; // How fast aggro decays per second when player is far
    private float currentAggroTime = 0f;
    private bool isAggro = false;

    [Header("Ground Height Maintenance")]
    [SerializeField] private float desiredHeightAboveGround = 3f;
    [SerializeField] private float groundCheckDistance = 10f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Wave Shooting")]
    [SerializeField] private GameObject wavePrefab;
    [SerializeField] private Transform shootPoint;
    [SerializeField] private float waveAmplitude = 1f;
    [SerializeField] private float waveWavelength = 10f;

    [Header("Attack Visual Feedback")]
    [SerializeField] private Transform cloudChild; // The animated cloud visual
    [SerializeField] private UnityEngine.Rendering.Universal.Light2D spotLight; // Purple spot light
    [SerializeField] private float minCloudScale = 0.4f;
    [SerializeField] private float maxCloudScale = 0.8f;
    [SerializeField] private float minLightIntensity = 0.3f;
    [SerializeField] private float maxLightIntensity = 1.5f;

    [Header("Attack Animation")]
    [SerializeField] private float attackWindupDuration = 0.3f; // Time to rotate back
    [SerializeField] private float attackWindupRotation = -25f; // Degrees to rotate back
    [SerializeField] private float attackForwardDuration = 0.1f; // Time to jerk forward
    [SerializeField] private float attackForwardRotation = 15f; // Degrees to rotate forward on attack
    [SerializeField] private float attackRecoverDuration = 0.2f; // Time to return to neutral

    private bool playerDetected = false;
    private bool isAttacking = false;
    private float currentCloudScale;
    private float currentLightIntensity;

    // Attack animation state
    private float attackAnimationStartTime;
    private enum AttackAnimationPhase { None, Windup, Forward, Recover }
    private AttackAnimationPhase attackPhase = AttackAnimationPhase.None;
    private Quaternion originalRotation;
    private bool hasShot; // Track if wave has been shot during this attack

    protected override void Start()
    {
        base.Start();

        // Get rigidbody if not assigned
        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }

        // Set rigidbody to kinematic initially
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        // Find player if not assigned
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                player = playerObj.transform;
            }
        }

        // Store start position for hovering
        startPosition = transform.position;
        GenerateNewHoverTarget();
        lastHoverChangeTime = Time.time;

        // Generate unique noise offsets for this skull
        noiseOffsetX = Random.Range(0f, 1000f);
        noiseOffsetY = Random.Range(0f, 1000f);

        // Initialize visual feedback to minimum
        currentCloudScale = minCloudScale;
        currentLightIntensity = minLightIntensity;
        UpdateAttackVisuals();

        // Store original rotation
        originalRotation = transform.rotation;
    }

    protected override void Update()
    {
        base.Update();

        if (isDead) return;

        // Check for player detection
        CheckPlayerDetection();

        if (playerDetected)
        {
            // Burst movement system
            HandleBurstMovement();
        }
        else
        {
            // Idle hovering behavior
            IdleHover();
        }

        // Maintain height above ground
        MaintainGroundHeight();

        // Update attack animation
        UpdateAttackAnimation();

        // Smoothly lerp visual effects
        SmoothUpdateVisuals();
    }

    private void CheckPlayerDetection()
    {
        if (player == null) return;

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);

        // Update aggro state
        if (isAggro)
        {
            // Decay aggro over time if player is outside aggro range
            if (distanceToPlayer > aggroRange)
            {
                currentAggroTime -= Time.deltaTime * aggroDecayRate;
                if (currentAggroTime <= 0f)
                {
                    isAggro = false;
                    currentAggroTime = 0f;
                }
            }

            // Use extended aggro range when aggro'd
            playerDetected = distanceToPlayer <= aggroRange;
        }
        else
        {
            // Normal detection range when not aggro'd
            playerDetected = distanceToPlayer <= detectionRange;
        }
    }

    private void IdleHover()
    {
        Vector2 currentPos = transform.position;

        // Change hover target periodically or if reached
        float timeSinceLastChange = Time.time - lastHoverChangeTime;
        float distanceToTarget = Vector2.Distance(currentPos, hoverTarget);

        if (timeSinceLastChange >= hoverChangeInterval || distanceToTarget < 0.3f)
        {
            GenerateNewHoverTarget();
            lastHoverChangeTime = Time.time;
        }

        // Add Perlin noise for natural drift
        float noiseX = Mathf.PerlinNoise(Time.time * noiseFrequency + noiseOffsetX, 0f);
        float noiseY = Mathf.PerlinNoise(Time.time * noiseFrequency + noiseOffsetY, 100f);

        // Convert noise from 0-1 to -1 to 1
        noiseX = (noiseX - 0.5f) * 2f;
        noiseY = (noiseY - 0.5f) * 2f;

        // Calculate base direction toward hover target
        Vector2 direction = (hoverTarget - currentPos);
        direction.y = 0; // Don't affect vertical movement initially

        Vector2 velocity = rb.linearVelocity;

        // Horizontal movement: blend target-seeking with noise
        if (direction.magnitude > 0.1f)
        {
            direction = direction.normalized;
            // Combine intentional movement with noise-based drift
            velocity.x = (direction.x * hoverSpeed) + (noiseX * horizontalNoiseScale);
        }
        else
        {
            // Only noise-based drift when at target
            velocity.x = noiseX * horizontalNoiseScale;
        }

        // Vertical oscillation: sine wave + noise for natural bobbing
        float sineOscillation = Mathf.Sin(Time.time * verticalOscillationSpeed) * verticalOscillationAmplitude;
        float verticalOffset = sineOscillation + (noiseY * verticalOscillationAmplitude * 0.5f);

        // Store the desired vertical offset for ground height maintenance to use
        velocity.y = verticalOffset;

        rb.linearVelocity = velocity;
    }

    private void GenerateNewHoverTarget()
    {
        // Generate random position within hover radius of start position (horizontal only)
        Vector2 randomOffset = Random.insideUnitCircle * hoverRadius;
        randomOffset.y = 0; // Keep at same height, only move horizontally
        hoverTarget = startPosition + randomOffset;
    }

    private void HandleBurstMovement()
    {
        if (isAttacking)
        {
            // Stop all movement during attack
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (isBursting)
        {
            // Continue burst movement
            float burstElapsed = Time.time - burstStartTime;

            if (burstElapsed >= burstDuration)
            {
                // Burst finished
                EndBurst();
            }
            else
            {
                // Apply burst movement
                rb.linearVelocity = burstDirection * burstSpeed;
            }
        }
        else
        {
            // Check if we can start a new burst
            float timeSinceLastBurst = Time.time - lastBurstTime;

            if (timeSinceLastBurst >= burstCooldown)
            {
                // Check if it's time to attack
                if (burstCount >= burstsBeforeAttack)
                {
                    StartAttack();
                }
                else
                {
                    StartBurst();
                }
            }
            else
            {
                // Not bursting, stop movement
                rb.linearVelocity = Vector2.zero;
            }
        }

        // Always face the player when detected
        FacePlayer();
    }

    private void StartBurst()
    {
        if (player == null) return;

        isBursting = true;
        burstStartTime = Time.time;
        burstCount++;

        // Update visual feedback based on burst count
        UpdateAttackVisuals();

        // Calculate direction primarily in x-direction toward player
        Vector2 currentPos = transform.position;
        Vector2 playerPos = player.position;

        // Determine x-direction toward player (with slight randomness)
        float xDirection = playerPos.x > currentPos.x ? 1f : -1f;

        // Add some randomness to make bursts unpredictable (-15% to +15% variation)
        float randomVariation = Random.Range(-0.15f, 0.15f);

        // Very small y component (5% of natural + small random variation)
        float yDirection = (playerPos.y - currentPos.y) * 0.05f + randomVariation;

        // Create burst direction with strong x-bias and minimal y
        burstDirection = new Vector2(xDirection, yDirection).normalized;
    }

    private void EndBurst()
    {
        isBursting = false;
        lastBurstTime = Time.time;
        rb.linearVelocity = Vector2.zero;
    }

    private void StartAttack()
    {
        isAttacking = true;
        burstCount = 0;
        rb.linearVelocity = Vector2.zero;
        hasShot = false; // Reset shot flag

        // Start attack animation sequence
        attackPhase = AttackAnimationPhase.Windup;
        attackAnimationStartTime = Time.time;

        // Reset visual feedback after attack
        UpdateAttackVisuals();
    }

    private void EndAttack()
    {
        isAttacking = false;
        attackPhase = AttackAnimationPhase.None;
        lastBurstTime = Time.time;

        // Reset rotation to original
        transform.rotation = originalRotation;
    }

    private void UpdateAttackAnimation()
    {
        if (attackPhase == AttackAnimationPhase.None) return;

        float elapsed = Time.time - attackAnimationStartTime;

        switch (attackPhase)
        {
            case AttackAnimationPhase.Windup:
                // Rotate back (windup)
                float windupProgress = Mathf.Clamp01(elapsed / attackWindupDuration);
                float windupAngle = Mathf.Lerp(0f, attackWindupRotation, windupProgress);
                transform.rotation = originalRotation * Quaternion.Euler(0f, 0f, windupAngle);

                // Transition to forward phase
                if (windupProgress >= 1f)
                {
                    attackPhase = AttackAnimationPhase.Forward;
                    attackAnimationStartTime = Time.time;
                }
                break;

            case AttackAnimationPhase.Forward:
                // Jerk forward quickly
                float forwardProgress = Mathf.Clamp01(elapsed / attackForwardDuration);
                float forwardAngle = Mathf.Lerp(attackWindupRotation, attackForwardRotation, forwardProgress);
                transform.rotation = originalRotation * Quaternion.Euler(0f, 0f, forwardAngle);

                // Shoot wave at the start of the forward motion (only once)
                if (!hasShot && forwardProgress > 0.1f)
                {
                    ShootWave();
                    hasShot = true;
                }

                // Transition to recover phase
                if (forwardProgress >= 1f)
                {
                    attackPhase = AttackAnimationPhase.Recover;
                    attackAnimationStartTime = Time.time;
                }
                break;

            case AttackAnimationPhase.Recover:
                // Return to neutral rotation
                float recoverProgress = Mathf.Clamp01(elapsed / attackRecoverDuration);
                float recoverAngle = Mathf.Lerp(attackForwardRotation, 0f, recoverProgress);
                transform.rotation = originalRotation * Quaternion.Euler(0f, 0f, recoverAngle);

                // End attack when recovery is complete
                if (recoverProgress >= 1f)
                {
                    EndAttack();
                }
                break;
        }
    }

    private void UpdateAttackVisuals()
    {
        // Calculate charge progress (0 to 1) based on burst count
        float chargeProgress = burstsBeforeAttack > 0 ? (float)burstCount / burstsBeforeAttack : 0f;

        // Set target values for smooth lerping
        currentCloudScale = Mathf.Lerp(minCloudScale, maxCloudScale, chargeProgress);
        currentLightIntensity = Mathf.Lerp(minLightIntensity, maxLightIntensity, chargeProgress);
    }

    private void SmoothUpdateVisuals()
    {
        // Smoothly lerp cloud scale
        if (cloudChild != null)
        {
            float targetScale = currentCloudScale;
            float newScale = Mathf.Lerp(cloudChild.localScale.x, targetScale, Time.deltaTime * 8f);
            cloudChild.localScale = Vector3.one * newScale;
        }

        // Smoothly lerp light intensity
        if (spotLight != null)
        {
            float targetIntensity = currentLightIntensity;
            spotLight.intensity = Mathf.Lerp(spotLight.intensity, targetIntensity, Time.deltaTime * 8f);
        }
    }

    private void FacePlayer()
    {
        if (player == null || spriteRenderer == null) return;

        // Flip sprite based on player position
        if (player.position.x < transform.position.x)
        {
            spriteRenderer.flipX = true;
        }
        else
        {
            spriteRenderer.flipX = false;
        }
    }

    private void MaintainGroundHeight()
    {
        // Raycast down to find ground
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);

        if (hit.collider != null)
        {
            float currentHeightAboveGround = hit.distance;
            float heightDifference = desiredHeightAboveGround - currentHeightAboveGround;

            if (playerDetected && isBursting)
            {
                // During bursts: only apply very gentle y correction to prevent drifting too far
                // Don't override the burst's y velocity, just nudge it slightly
                if (Mathf.Abs(heightDifference) > 1.5f)
                {
                    // Only correct if very far off (emergency correction)
                    Vector2 velocity = rb.linearVelocity;
                    velocity.y += Mathf.Sign(heightDifference) * Time.deltaTime * 2f;
                    rb.linearVelocity = velocity;
                }
            }
            else if (playerDetected && !isBursting)
            {
                // Between bursts when player detected: maintain height but don't move
                // Apply gentle stabilizing force
                if (Mathf.Abs(heightDifference) > 0.3f)
                {
                    Vector2 velocity = rb.linearVelocity;
                    velocity.y = Mathf.Lerp(velocity.y, heightDifference * 1.5f, Time.deltaTime * 3f);
                    rb.linearVelocity = velocity;
                }
                else
                {
                    // Close to desired height, dampen y velocity
                    Vector2 velocity = rb.linearVelocity;
                    velocity.y = Mathf.Lerp(velocity.y, 0f, Time.deltaTime * 8f);
                    rb.linearVelocity = velocity;
                }
            }
            else
            {
                // During idle: allow oscillation, only correct if too far off
                if (Mathf.Abs(heightDifference) > verticalOscillationAmplitude + 0.5f)
                {
                    Vector2 velocity = rb.linearVelocity;
                    velocity.y += heightDifference * Time.deltaTime * 2f;
                    rb.linearVelocity = velocity;
                }
            }
        }
        else
        {
            // No ground detected, gently descend
            if (!isBursting)
            {
                Vector2 velocity = rb.linearVelocity;
                velocity.y = Mathf.Lerp(velocity.y, -1f, Time.deltaTime * 2f);
                rb.linearVelocity = velocity;
            }
        }
    }

    private void ShootWave()
    {
        // Use shoot point position if available, otherwise use skull position
        Vector3 spawnPosition = (shootPoint != null) ? shootPoint.position : transform.position;

        // Calculate direction toward player
        Vector3 direction = (player.position - spawnPosition).normalized;

        // Calculate rotation toward player
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Quaternion spawnRotation = Quaternion.Euler(0f, 0f, angle);

        // Spawn wave
        GameObject waveObject = Instantiate(wavePrefab, spawnPosition, spawnRotation);

        // Set wave properties (Destructive wave)
        Wave wave = waveObject.GetComponent<Wave>();
        if (wave != null)
        {
            wave.SetAmplitude(waveAmplitude);
            wave.SetWavelength(waveWavelength);
            wave.SetWaveType(WaveType.Destructive); // Skull always shoots De-waves
        }

        // Play shooting animation if available
        if (animator != null)
        {
            animator.SetTrigger("Hit"); // Using Hit trigger for attack animation
        }
    }

    public override void TakeDamage(float damage)
    {
        if (isDead) return;

        // Call base implementation
        base.TakeDamage(damage);

        // Trigger aggro when hit by player
        TriggerAggro();
    }

    private void TriggerAggro()
    {
        isAggro = true;
        currentAggroTime = aggroDuration;
        Debug.Log($"{gameObject.name} is now aggro'd on the player!");
    }

    public override void Die()
    {
        if (isDead) return;

        isDead = true;

        // Switch rigidbody from kinematic to dynamic so it falls
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 1f; // Enable gravity
        }

        // Play death animation
        if (animator != null)
        {
            animator.SetTrigger("Death");
        }

        // Destroy after falling and death animation
        Destroy(gameObject, 3f);
    }

    protected override void UpdateAnimator()
    {
        if (animator == null) return;

        // Update Idle/Move state based on whether skull is bursting
        animator.SetBool("IsMoving", isBursting);

        // Update speed parameter based on velocity
        float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
        animator.SetFloat("Speed", speed);

        // Update attacking state
        animator.SetBool("IsAttacking", isAttacking);
    }

    private void OnDrawGizmosSelected()
    {
        // Draw detection range
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        // Draw hover radius when idle
        if (!Application.isPlaying || !playerDetected)
        {
            Gizmos.color = Color.cyan;
            Vector2 center = Application.isPlaying ? startPosition : (Vector2)transform.position;
            Gizmos.DrawWireSphere(center, hoverRadius);
        }

        // Draw burst direction when bursting
        if (Application.isPlaying && isBursting)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)burstDirection * 2f);
            Gizmos.DrawWireSphere(transform.position + (Vector3)burstDirection * 2f, 0.2f);
        }

        // Draw attack indicator
        if (Application.isPlaying && isAttacking)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, 1f);
        }

        // Draw burst count indicator
        if (Application.isPlaying && playerDetected && !isAttacking)
        {
            #if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.5f, $"Bursts: {burstCount}/{burstsBeforeAttack}");
            #endif
        }

        // Draw ground check
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * groundCheckDistance);

        // Draw desired height line
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        if (hit.collider != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(hit.point, hit.point + Vector2.up * desiredHeightAboveGround);
            Gizmos.DrawWireSphere(hit.point + Vector2.up * desiredHeightAboveGround, 0.2f);
        }

        // Draw shoot point
        if (shootPoint != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(shootPoint.position, 0.15f);
        }
    }
}
