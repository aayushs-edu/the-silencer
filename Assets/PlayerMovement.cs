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

    [Header("Wave Shooting")]
    [SerializeField] private GameObject wavePrefab;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private float maxChargeTime = 2f;
    [SerializeField] private float autoShootTime = 1.25f; // Automatically shoot after this many seconds
    [SerializeField] private float[] amplitudeStages = { 0.5f, 1f, 1.5f, 2f }; // 4 discrete stages
    [SerializeField] private float[] wavelengthStages = { 10f, 10f, 10f, 10f }; // 4 wavelengths (smaller for higher amplitude)

    private Rigidbody2D rb;
    private bool isGrounded;
    private bool isOnSlope;
    private float slopeAngle;
    private Vector2 slopeNormal;
    private float horizontalInput;
    private bool isCrouching;

    // Wave shooting state
    private float chargeStartTime;
    private bool isCharging;
    private int currentChargeStage;
    private WaveType pendingWaveType;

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
    }

    void Update()
    {
        // Get horizontal input (A/D or Left/Right arrow keys)
        horizontalInput = Input.GetAxisRaw("Horizontal");

        // Check for crouch input (Shift key)
        isCrouching = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // Check if player is on the ground
        isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        // Jump input (Space or W key) - can't jump while crouching
        if (Input.GetButtonDown("Jump") && isGrounded && !isCrouching)
        {
            Jump();
        }

        // Wave shooting input
        HandleWaveShooting();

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
            int newStage = GetChargeStage(chargeTime);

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

            ShootWave(chargeTime);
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

            ShootWave(chargeTime);
            isCharging = false;
        }
    }

    void ShootWave(float chargeTime)
    {
        if (wavePrefab != null && mainCamera != null)
        {
            // Calculate which stage based on charge time
            int stage = GetChargeStage(chargeTime);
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

    int GetChargeStage(float chargeTime)
    {
        // Divide the max charge time into equal segments for each stage
        float timePerStage = maxChargeTime / amplitudeStages.Length;

        // Calculate stage index (0 to 3)
        int stage = Mathf.FloorToInt(chargeTime / timePerStage);

        // Clamp to valid stage range
        stage = Mathf.Clamp(stage, 0, amplitudeStages.Length - 1);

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
