using NUnit.Framework;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 10f;
    [SerializeField] private float crouchSpeedMultiplier = 0.5f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Slope Handling")]
    [SerializeField] private float slopeCheckDistance = 0.6f;
    [SerializeField] private float maxSlopeAngle = 45f;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Ladder Climbing")]
    [SerializeField] private float climbSpeed = 3f;
    [SerializeField] private LayerMask ladderLayer; // Layer for ladder objects
    [SerializeField] private float maxHorizontalClimbDistance = 0.5f; // Maximum horizontal distance from ladder before falling off

    [Header("Footstep Effects")]
    [SerializeField] private GameObject leftFootEffectPrefab; // Left footstep effect prefab
    [SerializeField] private Transform leftFootSpawnPoint; // Where to spawn left foot effect
    [SerializeField] private GameObject rightFootEffectPrefab; // Right footstep effect prefab
    [SerializeField] private Transform rightFootSpawnPoint; // Where to spawn right foot effect
    [SerializeField] private float footstepInterval = 0.5f; // Time between footsteps
    [SerializeField] private float footstepOffset = 0.1f; // Delay between left and right foot
    [SerializeField] private GameObject jumpEffectPrefab; // Landing effect prefab
    [SerializeField] private Transform jumpEffectSpawnPoint; // Where to spawn the landing effect

    [Header("Wave Shooting")]
    [SerializeField] private GameObject wavePrefab;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private float minChargeTime = 0.2f; // Minimum hold time before shooting
    [SerializeField] private float maxChargeTime = 2f;
    [SerializeField] private float autoShootTime = 1.25f; // Automatically shoot after this many seconds

    [Header("Aiming Indicator")]
    [SerializeField] private Transform indicatorPivot; // The pivot transform that rotates toward mouse
    [SerializeField] private SpriteRenderer indicatorRenderer; // The sprite renderer showing the indicator
    [SerializeField] private float indicatorRadius = 0.5f; // Distance from player center
    [SerializeField] private Sprite baseIndicatorSprite; // Default indicator when not charging
    [SerializeField] private Sprite[] conWaveIndicatorSprites; // 4 sprites for constructive wave stages
    [SerializeField] private Sprite[] deWaveIndicatorSprites; // 4 sprites for destructive wave stages

    [Header("Camera")]
    [SerializeField] private CameraShake cameraShake; // Reference to camera shake script for crouch zoom

    private Rigidbody2D rb;
    private bool isGrounded;
    private bool isOnSlope;
    private float slopeAngle;
    private Vector2 slopeNormal;
    private float horizontalInput;
    private bool isCrouching;

    // Ladder climbing state
    private bool isOnLadder;
    private bool isClimbing;
    private Vector2 ladderCenterPosition; // Track the center of the ladder we're climbing

    // Wave shooting state
    private float chargeStartTime;
    private bool isCharging;
    private int currentChargeStage;
    private WaveType pendingWaveType;
    private int numWaveStages = 4; // Default to 4, will be updated from Wave prefab

    // Footstep state
    private float lastFootstepTime;
    private bool wasGrounded; // Track if player was grounded last frame

    // Camera state
    private bool wasCrouching; // Track crouch state changes

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        // CRITICAL: Set gravity scale higher for better slope adherence
        rb.gravityScale = 3f;

        // Get animator if not assigned
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        // Get sprite renderer if not assigned
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        // Get main camera if not assigned
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        // If groundCheck is not assigned, create one
        if (groundCheck == null)
        {
            GameObject groundCheckObj = new GameObject("GroundCheck");
            groundCheckObj.transform.parent = transform;
            groundCheckObj.transform.localPosition = new Vector3(0, -0.5f, 0);
            groundCheck = groundCheckObj.transform;
        }

        // Get number of stages from wave prefab
        if (wavePrefab != null)
        {
            Wave wavePrefabComponent = wavePrefab.GetComponent<Wave>();
            if (wavePrefabComponent != null)
            {
                numWaveStages = wavePrefabComponent.GetAmplitudeStages().Length;
            }
        }
    }

    void Update()
    {
        // Get horizontal input (A/D or Left/Right arrow keys)
        horizontalInput = Input.GetAxisRaw("Horizontal");

        // Check for crouch input (Shift key)
        isCrouching = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // Notify camera if crouch state changed
        if (isCrouching != wasCrouching)
        {
            if (cameraShake != null)
            {
                cameraShake.SetCrouching(isCrouching);
            }
            wasCrouching = isCrouching;
        }

        isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        // Handle ladder climbing
        HandleLadderClimbing();

        // Check for landing (was in air, now grounded)
        if (!wasGrounded && isGrounded)
        {
            // Instantiate landing effect
            if (jumpEffectPrefab != null)
            {
                Vector3 spawnPosition = (jumpEffectSpawnPoint != null) ? jumpEffectSpawnPoint.position : transform.position;
                Instantiate(jumpEffectPrefab, spawnPosition, Quaternion.identity);
            }
        }

        // Update wasGrounded for next frame
        wasGrounded = isGrounded;

        // Jump input (Space or W key) - can't jump while crouching or climbing
        if (Input.GetButtonDown("Jump") && isGrounded && !isCrouching && !isClimbing)
        {
            Jump();
        }

        // Wave shooting input
        HandleWaveShooting();

        // Handle footstep effects
        HandleFootsteps();

        // Update aiming indicator
        UpdateAimingIndicator();

        // Update animator parameters
        UpdateAnimator();
    }

    void FixedUpdate()
    {
        // Check slope before moving
        CheckSlope();

        // Apply horizontal movement
        float currentSpeed = isCrouching ? moveSpeed * crouchSpeedMultiplier : moveSpeed;

        // Handle movement based on slope
        if (Mathf.Abs(horizontalInput) > 0.1f)
        {
            // Unfreeze X when moving
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            if (isOnSlope && isGrounded)
            {
                // Move along the slope surface
                Vector2 slopeDirection = new Vector2(slopeNormal.y, -slopeNormal.x).normalized;
                Vector2 moveVelocity = slopeDirection * horizontalInput * currentSpeed;

                // Apply movement velocity
                rb.linearVelocity = new Vector2(moveVelocity.x, moveVelocity.y);

                // Apply extra downward force to stick to slope
                rb.AddForce(Vector2.down * slopeAngle * 0.5f, ForceMode2D.Impulse);
            }
            else
            {
                // Normal horizontal movement
                rb.linearVelocity = new Vector2(horizontalInput * currentSpeed, rb.linearVelocity.y);
            }
        }
        else
        {
            // Stop movement when no input
            if (isGrounded)
            {
                // Freeze X position to prevent sliding
                rb.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
                rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            }
        }
    }

    private void CheckSlope()
    {
        // Cast straight down from player center
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, slopeCheckDistance, groundLayer);

        if (hit)
        {
            slopeNormal = hit.normal;
            slopeAngle = Vector2.Angle(slopeNormal, Vector2.up);
            isOnSlope = slopeAngle > 0.1f && slopeAngle <= maxSlopeAngle;
        }
        else
        {
            isOnSlope = false;
            slopeAngle = 0f;
            slopeNormal = Vector2.up;
        }
    }

    void Jump()
    {
        // Apply upward force for jumping
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
    }

    void HandleLadderClimbing()
    {
        // Check if player is overlapping with a ladder
        Collider2D ladderCollider = Physics2D.OverlapBox(transform.position, new Vector2(0.5f, 1f), 0f, ladderLayer);
        isOnLadder = ladderCollider != null;

        // Get vertical input (W/S or Up/Down arrow keys)
        float verticalInput = Input.GetAxisRaw("Vertical");

        // Store ladder center position when first detecting a ladder
        if (isOnLadder)
        {
            float verticalVelocity = 0f;

            if (Mathf.Abs(verticalInput) > 0.1f)
            {
                if (!isClimbing)
                {
                    ladderCenterPosition = ladderCollider.transform.position;
                    // Enter climbing mode
                    isClimbing = true;
                    rb.gravityScale = 0f; // Disable gravity while climbing
                    rb.linearVelocity = Vector2.zero; // Reset velocity
                }

                verticalVelocity = verticalInput * climbSpeed;
                animator.speed = 1f;
            } else {
                if (isClimbing) {
                    // No vertical input - stop vertical movement
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);

                    animator.speed = 0f;
                }
            }
            
            if (isClimbing) {
                // Calculate horizontal velocity
                float horizontalVelocity = horizontalInput * moveSpeed * 0.5f;

                // Apply both velocities together
                rb.linearVelocity = new Vector2(horizontalVelocity, verticalVelocity);
            }

            if (isClimbing && isGrounded && verticalInput < 0)
            {
                isClimbing = false;
                rb.gravityScale = 3f; // Re-enable gravity
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                // Reset animator speed
                if (animator != null)
                {
                    animator.speed = 1f;
                }
            }

            float horizontalDistance = Mathf.Abs(transform.position.x - ladderCenterPosition.x);
            if (isClimbing && horizontalDistance > maxHorizontalClimbDistance)
            {
                isClimbing = false;
                rb.gravityScale = 3f; // Re-enable gravity
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                // Reset animator speed
                if (animator != null)
                {
                    animator.speed = 1f;
                }
                return;
            }


        } else
        {
            if (isClimbing)
            {
                // Exit climbing mode
                isClimbing = false;
                rb.gravityScale = 3f; // Re-enable gravity
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                // Reset animator speed
                if (animator != null)
                {
                    animator.speed = 1f;
                }
            }
        }
    }

    void UpdateAnimator()
    {
        if (animator == null) return;

        // Update Speed parameter based on horizontal velocity
        float speed = Mathf.Abs(rb.linearVelocity.x);
        animator.SetFloat("Speed", speed);

        // Update Crouching parameter
        animator.SetBool("Crouching", isCrouching);

        // Update IsGrounded parameter
        animator.SetBool("IsGrounded", isGrounded);

        // Update Climbing parameter
        animator.SetBool("Climbing", isClimbing);

        // Flip sprite based on movement direction
        FlipSprite();
    }

    void FlipSprite()
    {
        if (spriteRenderer == null) return;

        // Only flip if there's horizontal input
        if (horizontalInput > 0)
        {
            // Moving right - face right
            spriteRenderer.flipX = false;
        }
        else if (horizontalInput < 0)
        {
            // Moving left - face left
            spriteRenderer.flipX = true;
        }
        // If horizontalInput is 0, keep current facing direction
    }

    void HandleWaveShooting()
    {
        // Start charging when left mouse button is pressed (Constructive wave)
        if (Input.GetMouseButtonDown(0))
        {
            isCharging = true;
            chargeStartTime = Time.time;
            currentChargeStage = 0;
            pendingWaveType = WaveType.Constructive; // Left click = Con wave

            // Start the charging animation
            if (animator != null)
            {
                animator.SetBool("IsCharging", true);
            }
        }

        // Start charging when right mouse button is pressed (Destructive wave)
        if (Input.GetMouseButtonDown(1))
        {
            isCharging = true;
            chargeStartTime = Time.time;
            currentChargeStage = 0;
            pendingWaveType = WaveType.Destructive; // Right click = De wave

            // Start the charging animation
            if (animator != null)
            {
                animator.SetBool("IsCharging", true);
            }
        }

        // Update charge level while holding
        if (isCharging)
        {
            float chargeTime = Time.time - chargeStartTime;
            int newStage = GetChargeStage(chargeTime, numWaveStages);

            // Update stage if it changed
            if (newStage != currentChargeStage)
            {
                currentChargeStage = newStage;

                // Update stage parameter in animator
                if (animator != null)
                {
                    animator.SetInteger("Stage", newStage);
                }
            }

            // Auto-shoot if held for longer than autoShootTime
            if (chargeTime >= autoShootTime)
            {
                // Stop charging animation
                if (animator != null)
                {
                    animator.SetBool("IsCharging", false);
                }

                ShootWave(chargeTime);
                isCharging = false;
            }
        }

        // Shoot when left mouse button is released
        if (Input.GetMouseButtonUp(0) && isCharging && pendingWaveType == WaveType.Constructive)
        {
            float chargeTime = Time.time - chargeStartTime;

            // Stop charging animation
            if (animator != null)
            {
                animator.SetBool("IsCharging", false);
            }

            // Only shoot if held for minimum time
            if (chargeTime >= minChargeTime)
            {
                ShootWave(chargeTime);
            }

            isCharging = false;
        }

        // Shoot when right mouse button is released
        if (Input.GetMouseButtonUp(1) && isCharging && pendingWaveType == WaveType.Destructive)
        {
            float chargeTime = Time.time - chargeStartTime;

            // Stop charging animation
            if (animator != null)
            {
                animator.SetBool("IsCharging", false);
            }

            // Only shoot if held for minimum time
            if (chargeTime >= minChargeTime)
            {
                ShootWave(chargeTime);
            }

            isCharging = false;
        }
    }

    void HandleFootsteps()
    {
        // Only play footsteps if moving and grounded
        if (isGrounded && !isCrouching && Mathf.Abs(horizontalInput) > 0.1f)
        {
            // Check if enough time has passed since last footstep
            if (Time.time - lastFootstepTime >= footstepInterval)
            {
                // Instantiate left foot effect first
                if (leftFootEffectPrefab != null)
                {
                    Vector3 spawnPosition = (leftFootSpawnPoint != null) ? leftFootSpawnPoint.position : transform.position;
                    Instantiate(leftFootEffectPrefab, spawnPosition, Quaternion.identity);
                }

                // Schedule right foot with offset
                StartCoroutine(SpawnFootstepWithDelay(rightFootEffectPrefab, rightFootSpawnPoint, footstepOffset));

                // Update time for next cycle
                lastFootstepTime = Time.time;
            }
        }
    }

    void UpdateAimingIndicator()
    {
        if (indicatorPivot == null || mainCamera == null) return;

        // Rotate pivot toward mouse
        Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePosition.z = 0f;

        Vector3 direction = mousePosition - transform.position;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        indicatorPivot.rotation = Quaternion.Euler(0f, 0f, angle);

        // Position indicator at radius distance
        if (indicatorRenderer != null)
        {
            indicatorRenderer.transform.localPosition = Vector3.right * indicatorRadius;

            // Update sprite based on charging state
            if (isCharging)
            {
                // Show charging sprite based on wave type and stage
                Sprite[] stageSprites = (pendingWaveType == WaveType.Constructive) ? conWaveIndicatorSprites : deWaveIndicatorSprites;

                if (stageSprites != null && stageSprites.Length > currentChargeStage)
                {
                    indicatorRenderer.sprite = stageSprites[currentChargeStage];
                }
            }
            else
            {
                // Show base indicator sprite
                if (baseIndicatorSprite != null)
                {
                    indicatorRenderer.sprite = baseIndicatorSprite;
                }
            }
        }
    }

    System.Collections.IEnumerator SpawnFootstepWithDelay(GameObject effectPrefab, Transform spawnPoint, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (effectPrefab != null)
        {
            Vector3 spawnPosition = (spawnPoint != null) ? spawnPoint.position : transform.position;
            Instantiate(effectPrefab, spawnPosition, Quaternion.identity);
        }
    }

    void ShootWave(float chargeTime)
    {
        if (wavePrefab != null && mainCamera != null)
        {
            // Get wave component from prefab to access stage arrays
            Wave wavePrefabComponent = wavePrefab.GetComponent<Wave>();
            if (wavePrefabComponent == null)
            {
                Debug.LogWarning("Wave prefab does not have a Wave component!");
                return;
            }

            float[] amplitudeStages = wavePrefabComponent.GetAmplitudeStages();
            float[] wavelengthStages = wavePrefabComponent.GetWavelengthStages();

            // Calculate which stage based on charge time
            int stage = GetChargeStage(chargeTime, amplitudeStages.Length);
            float amplitude = amplitudeStages[stage];
            float wavelength = wavelengthStages[stage];

            // Get mouse position in world space
            Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            mousePosition.z = 0f;

            // Calculate direction from player to mouse
            Vector3 direction = (mousePosition - transform.position).normalized;

            // Calculate rotation towards mouse
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion spawnRotation = Quaternion.Euler(0f, 0f, angle);

            // Spawn wave at player center
            Vector3 spawnPosition = transform.position;
            GameObject waveObject = Instantiate(wavePrefab, spawnPosition, spawnRotation);

            // Set the amplitude, wavelength, and wave type on the spawned wave
            Wave wave = waveObject.GetComponent<Wave>();
            if (wave != null)
            {
                wave.SetAmplitude(amplitude);
                wave.SetWavelength(wavelength);
                wave.SetWaveType(pendingWaveType);
            }
        }
        else
        {
            if (wavePrefab == null)
                Debug.LogWarning("Wave prefab is not assigned in the PlayerMovement script!");
            if (mainCamera == null)
                Debug.LogWarning("Main camera is not assigned in the PlayerMovement script!");
        }
    }

    int GetChargeStage(float chargeTime, int numStages)
    {
        // Divide the max charge time into equal segments for each stage
        float timePerStage = maxChargeTime / numStages;

        // Calculate stage index (0 to 3)
        int stage = Mathf.FloorToInt(chargeTime / timePerStage);

        // Clamp to valid stage range
        stage = Mathf.Clamp(stage, 0, numStages - 1);

        return stage;
    }

    // Visualize ground check and slope detection in editor
    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }

        // Draw slope check raycast
        Gizmos.color = isOnSlope ? Color.green : Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * slopeCheckDistance);

        // Draw slope normal if on slope
        if (isOnSlope && Application.isPlaying)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)slopeNormal * 2f);
        }
    }
}
