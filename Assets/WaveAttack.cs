using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class WaveAttack : MonoBehaviour
{
    [SerializeField] private Wave wave;

    [SerializeField] private GameObject slashFX;
    [SerializeField] private float slashDelay = 0.5f;

    [Header("Hit/Cooldown")]
    [SerializeField] private float hitCooldown = 1f; // seconds between registering enemy hits for this wave
    private Dictionary<GameObject, float> enemyLastHitTimes = new Dictionary<GameObject, float>();

    [Header("Damage Settings")]
    [SerializeField] private float amplitudeReductionPerHit = 0.25f; // How much amplitude is reduced per hit
    private int hitCount = 0;

    [Header("Damage Popup")]
    [SerializeField] private GameObject damagePopupPrefab;
    [SerializeField] private Vector3 popupOffset = new Vector3(0f, 0.5f, 0f); // Offset from hit position

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        wave = GetComponentInParent<Wave>();
    }

    void Update()
    {
        // Check for enemies in the collider area
        Vector2 boxCenter = transform.position;
        Vector2 boxSize = new Vector2(0.25f, wave.GetAmplitude() * 2f);
        float angle = transform.rotation.eulerAngles.z;

        // Check what can be damaged based on wave type
        WaveType waveType = wave.GetComponent<Wave>().GetWaveType();

        if (waveType == WaveType.Constructive)
        {
            // Con waves damage enemies only
            Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, angle, LayerMask.GetMask("Enemy"));

            foreach (Collider2D hit in hits)
            {
                if (CanHitEnemy(hit.gameObject))
                {
                    Debug.Log("WaveAttack hit enemy: " + hit.gameObject.name);
                    DealDamage(hit.gameObject);
                    Slash(hit.transform.position);
                }
            }
        }
        else if (waveType == WaveType.Destructive)
        {
            // De waves damage player only
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Collider2D playerCollider = player.GetComponent<Collider2D>();
                if (playerCollider != null)
                {
                    Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, angle);

                    foreach (Collider2D hit in hits)
                    {
                        if (hit.gameObject == player && CanHitEnemy(hit.gameObject))
                        {
                            Debug.Log("WaveAttack hit player: " + hit.gameObject.name);
                            DealDamage(hit.gameObject);
                            Slash(hit.transform.position);
                        }
                    }
                }
            }
        }
    }

    private bool CanHitEnemy(GameObject enemy)
    {
        // Clean up destroyed enemies from the dictionary
        enemyLastHitTimes = enemyLastHitTimes
            .Where(kvp => kvp.Key != null)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        // Check if this specific enemy was hit recently
        if (enemyLastHitTimes.TryGetValue(enemy, out float lastHitTime))
        {
            if (Time.time - lastHitTime < hitCooldown)
                return false;
        }

        // Record this hit
        enemyLastHitTimes[enemy] = Time.time;
        return true;
    }

    private void DealDamage(GameObject target)
    {
        // Calculate damage based on wave amplitude (stage)
        float currentAmplitude = wave.GetAmplitude();
        float damage = CalculateDamageFromAmplitude(currentAmplitude);

        // Deal damage to the target
        Enemy enemy = target.GetComponent<Enemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            // Spawn damage popup
            if (damagePopupPrefab != null && !enemy.IsDead())
            {
                // Try to find a Canvas child on the target
                Canvas targetCanvas = target.GetComponentInChildren<Canvas>();
                // Spawn on the enemy's canvas (local position for UI)
                DamagePopup.Create(damagePopupPrefab, targetCanvas.transform, popupOffset, damage);
            }
        }
        else
        {
            // If it's the player, handle player damage
            PlayerHealth playerHealth = target.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damage);
            }
            else
            {
                Debug.Log($"Player would take {damage} damage (PlayerHealth component not found)");
            }
        }

        // Reduce wave amplitude (penetration feature)
        hitCount++;
        float newAmplitude = currentAmplitude - amplitudeReductionPerHit;

        if (newAmplitude <= 0f)
        {
            // Wave is depleted, destroy it
            Debug.Log("Wave depleted after hitting targets");
            Destroy(wave.gameObject);
        }
        else
        {
            // Update wave amplitude
            wave.SetAmplitude(newAmplitude);
        }
    }

    private float CalculateDamageFromAmplitude(float amplitude)
    {
        // Get the stage from the wave's amplitude stages
        int stage = wave.GetStageFromAmplitude(amplitude);

        // Get damage values from wave
        float[] damagePerStage = wave.GetDamagePerStage();

        Debug.Log($"[WaveAttack] Amplitude: {amplitude:F2}, Stage: {stage}, Damage: {damagePerStage[stage]}");
        Debug.Log($"[WaveAttack] Amplitude Stages: [{string.Join(", ", wave.GetAmplitudeStages())}]");
        Debug.Log($"[WaveAttack] Damage Per Stage: [{string.Join(", ", damagePerStage)}]");

        // Return damage for this stage
        if (stage < damagePerStage.Length)
            return damagePerStage[stage];

        return damagePerStage[damagePerStage.Length - 1];
    }

    private void Slash(Vector3 position)
    {
        var slash = Instantiate(slashFX, position, transform.rotation);
        slash.transform.Rotate(0f, 0f, 180f);
        var animator = slash.GetComponent<Animator>();
        if (animator != null) animator.SetTrigger("Hit");
        Destroy(slash, 1f);
    }
}
