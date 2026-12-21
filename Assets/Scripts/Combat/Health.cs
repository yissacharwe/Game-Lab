using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hit points for anything that can be damaged (player or enemy).
/// Flashes the sprite when hit and fires OnDeath when health reaches 0.
/// </summary>
public class Health : MonoBehaviour
{
    [SerializeField] private int maxHealth = 3;
    [Tooltip("Seconds after a hit during which further hits are ignored.")]
    [SerializeField] private float invulnerableTime = 0.2f;
    [Tooltip("Destroy this GameObject when it dies (good for enemies, not for the player).")]
    [SerializeField] private bool destroyOnDeath = true;
    [SerializeField] private Color hitFlashColor = Color.red;

    public int MaxHealth => maxHealth;
    public int CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    public event Action<int, int> OnHealthChanged; // (current, max)
    public event Action OnDeath;

    private float invulnerableUntil;
    private SpriteRenderer spriteRenderer;
    private Color originalColor;

    private void Awake()
    {
        CurrentHealth = maxHealth;
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;
    }

    /// <summary>Returns true if the damage was applied.</summary>
    public bool TakeDamage(int amount, Vector2 knockback = default)
    {
        if (IsDead || Time.time < invulnerableUntil) return false;

        invulnerableUntil = Time.time + invulnerableTime;
        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (knockback != Vector2.zero && TryGetComponent(out Rigidbody2D rb))
            rb.AddForce(knockback, ForceMode2D.Impulse);

        if (spriteRenderer != null) StartCoroutine(Flash());

        if (CurrentHealth == 0) Die();
        return true;
    }

    public void Heal(int amount)
    {
        if (IsDead) return;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    private void Die()
    {
        IsDead = true;
        OnDeath?.Invoke();
        if (destroyOnDeath) Destroy(gameObject);
    }

    private IEnumerator Flash()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(0.1f);
        if (spriteRenderer != null) spriteRenderer.color = originalColor;
    }
}
