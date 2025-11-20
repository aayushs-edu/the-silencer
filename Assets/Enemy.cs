using UnityEngine;

public class Enemy : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] protected float maxHealth = 100f;
    protected float currentHealth;

    [Header("Animation")]
    [SerializeField] protected Animator animator;
    [SerializeField] protected SpriteRenderer spriteRenderer;

    protected bool isDead = false;

    protected virtual void Start()
    {
        currentHealth = maxHealth;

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
    }

    protected virtual void Update()
    {
        if (isDead) return;

        UpdateAnimator();
    }

    public virtual void TakeDamage(float damage)
    {
        if (isDead) return;

        currentHealth -= damage;

        // Play hit animation
        if (animator != null)
        {
            animator.SetTrigger("Hit");
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public virtual void Die()
    {
        if (isDead) return;

        isDead = true;

        // Play death animation
        if (animator != null)
        {
            animator.SetTrigger("Death");
        }

        // Destroy after death animation completes (adjust timing as needed)
        Destroy(gameObject, 2f);
    }

    protected virtual void UpdateAnimator()
    {
        // Override in derived classes to update animator parameters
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
}
