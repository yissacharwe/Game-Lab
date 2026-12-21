using UnityEngine;

/// <summary>
/// Reacts to the player's Health: when it hits 0, stops movement and attacks.
/// Put on Orpheus together with Health (untick Destroy On Death on that Health).
/// </summary>
[RequireComponent(typeof(Health))]
public class PlayerHealth : MonoBehaviour
{
    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
        health.OnHealthChanged += (cur, max) => Debug.Log($"Orpheus HP: {cur}/{max}");
        health.OnDeath += HandleDeath;
    }

    private void HandleDeath()
    {
        Debug.Log("Orpheus died");
        if (TryGetComponent(out PlayerController pc)) pc.enabled = false;
        if (TryGetComponent(out PlayerAttack pa)) pa.enabled = false;
        if (TryGetComponent(out Rigidbody2D rb)) rb.linearVelocity = Vector2.zero;
        // TODO: game-over screen / restart
    }
}
