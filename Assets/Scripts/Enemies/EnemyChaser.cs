using UnityEngine;

/// <summary>
/// Basic enemy: wanders toward the player once they're within detectRange,
/// and damages the player on contact.
/// Needs a Rigidbody2D (Gravity Scale 0, Freeze Rotation Z), a Collider2D and a Health.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public class EnemyChaser : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 0.9f;
    [SerializeField] private float detectRange = 6f;
    [Tooltip("Stop pushing once this close (so it doesn't shove the player around).")]
    [SerializeField] private float stopDistance = 0.3f;

    [Header("Contact damage")]
    [SerializeField] private int contactDamage = 1;
    [SerializeField] private float contactKnockback = 4f;

    [Tooltip("Weakened enemies (pollen, chill) deal half damage and wait this long between hits.")]
    [SerializeField] private float weakenedAttackDelay = 1.5f;

    [Header("After being hit")]
    [Tooltip("Seconds the enemy stops chasing after taking a hit, so knockback is visible.")]
    [SerializeField] private float stunTime = 0.25f;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Transform target;
    private float stunnedUntil;
    private float nextContactTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        GetComponent<Health>().OnHealthChanged += (_, _) => stunnedUntil = Time.time + stunTime;
    }

    private void Start()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) target = player.transform;
    }

    private void FixedUpdate()
    {
        if (target == null) return;
        bool hasStatus = TryGetComponent(out StatusEffects status);
        if (hasStatus && status.IsStuck) { rb.linearVelocity = Vector2.zero; return; }
        if (hasStatus && status.IsDisplaced) return; // a tornado, tumbleweed or wave is moving it
        if (Time.time < stunnedUntil) return;

        Vector2 toPlayer = (Vector2)target.position - rb.position;
        float dist = toPlayer.magnitude;

        if (dist > detectRange || dist < stopDistance || (hasStatus && status.IsBlind))
        {
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, 20f * Time.fixedDeltaTime);
            return;
        }

        float speedMultiplier = hasStatus ? status.SpeedMultiplier : 1f;
        rb.linearVelocity = toPlayer / dist * moveSpeed * speedMultiplier;
        if (spriteRenderer != null) spriteRenderer.flipX = toPlayer.x < 0f;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (target == null || !collision.transform.IsChildOf(target.root)) return;
        var playerHealth = collision.collider.GetComponentInParent<Health>();
        if (playerHealth == null || Time.time < nextContactTime) return;

        int damage = contactDamage;
        if (TryGetComponent(out StatusEffects status) && status.IsWeakened)
        {
            damage = Mathf.Max(1, contactDamage / 2);
            nextContactTime = Time.time + weakenedAttackDelay;
        }

        Vector2 dir = ((Vector2)target.position - rb.position).normalized;
        playerHealth.TakeDamage(damage, dir * contactKnockback);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, detectRange);
    }
#endif
}
