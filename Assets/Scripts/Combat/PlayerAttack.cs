using UnityEngine;

/// <summary>
/// Lyre attack: while the attack button is held, hits every enemy in a circle
/// in front of Orpheus (toward the mouse) once per attackInterval.
/// Put this on the same object as PlayerController (Orpheus).
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [Tooltip("Seconds between hits while the attack button is held.")]
    [SerializeField] private float attackInterval = 0.4f;
    [Tooltip("How far in front of Orpheus the hit circle is centred.")]
    [SerializeField] private float attackRange = 0.6f;
    [SerializeField] private float attackRadius = 0.5f;
    [SerializeField] private float knockbackForce = 3f;
    [Tooltip("Layers that can be hit. Set this to your Enemy layer.")]
    [SerializeField] private LayerMask hitLayers = ~0;

    private PlayerController controller;
    private float nextAttackTime;
    private readonly Collider2D[] hits = new Collider2D[16];

    private void Awake() => controller = GetComponent<PlayerController>();

    private void Update()
    {
        if (!controller.IsAttacking || Time.time < nextAttackTime) return;
        nextAttackTime = Time.time + attackInterval;
        DoAttack();
    }

    private void DoAttack()
    {
        Vector2 center = (Vector2)transform.position + controller.AimDirection * attackRange;
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = hitLayers, useTriggers = true };
        int count = Physics2D.OverlapCircle(center, attackRadius, filter, hits);

        for (int i = 0; i < count; i++)
        {
            var col = hits[i];
            if (col.transform.IsChildOf(transform.root)) continue; // don't hit ourselves
            var health = col.GetComponentInParent<Health>();
            if (health == null) continue;
            Vector2 dir = ((Vector2)col.transform.position - (Vector2)transform.position).normalized;
            health.TakeDamage(damage, dir * knockbackForce);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        var pc = GetComponent<PlayerController>();
        Vector2 aim = pc != null && Application.isPlaying ? pc.AimDirection : Vector2.right;
        Gizmos.color = new Color(1f, 0.8f, 0f, 0.6f);
        Gizmos.DrawWireSphere((Vector2)transform.position + aim * attackRange, attackRadius);
    }
#endif
}
