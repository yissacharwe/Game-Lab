using UnityEngine;

/// <summary>
/// Lyre attack: while the attack button is held, fires a golden music note toward the
/// mouse once per attackInterval. Notes fly up to `range` and fade out there.
/// Put this on the Player (same object as PlayerController).
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [Tooltip("Seconds between shots while the attack button is held.")]
    [SerializeField] private float attackInterval = 0.4f;
    [SerializeField] private float knockbackForce = 3f;
    [Tooltip("Layers the notes can damage. Set this to your Enemy layer.")]
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Projectile")]
    [Tooltip("How far a note flies before it fades out.")]
    [SerializeField] private float range = 4f;
    [SerializeField] private float projectileSpeed = 7f;
    [Tooltip("Size of the note's hitbox (world units).")]
    [SerializeField] private float projectileRadius = 0.08f;
    [Tooltip("Layers that stop notes without damage (e.g. walls). Nothing = fly through.")]
    [SerializeField] private LayerMask blockingLayers = 0;
    [SerializeField] private Color noteColor = new Color(1f, 0.81f, 0f, 1f);

    [Header("Where notes come from")]
    [Tooltip("Centre of Orpheus's body relative to the Player's pivot (his feet).")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.25f);
    [Tooltip("How far from the body the note appears (roughly the lyre).")]
    [SerializeField] private float muzzleDistance = 0.2f;
    [SerializeField] private int pixelsPerUnit = 100;
    [SerializeField] private int sortingOrder = 400;

    /// <summary>How far notes travel.</summary>
    public float Range => range;
    /// <summary>Layers notes can damage (element attacks use the same setting).</summary>
    public LayerMask HitLayers => hitLayers;
    /// <summary>Fired every time a note is shot.</summary>
    public event System.Action OnAttack;

    private PlayerController controller;
    private ElementCaster caster;
    private float nextAttackTime;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        caster = GetComponent<ElementCaster>();
    }

    private void Update()
    {
        if (caster != null && caster.BlocksBasicAttack) return; // left click is releasing charged elements
        if (!controller.IsAttacking || Time.time < nextAttackTime) return;
        nextAttackTime = Time.time + attackInterval;
        Shoot();
    }

    private void Shoot()
    {
        Vector2 origin = (Vector2)transform.position + muzzleOffset;
        Vector2 dir = controller.MouseWorldPosition - origin;
        if (dir.sqrMagnitude < 0.01f) dir = controller.AimDirection;
        dir.Normalize();

        LyreProjectile.Spawn(origin + dir * muzzleDistance, dir, projectileSpeed, range, damage,
            knockbackForce, hitLayers, blockingLayers, transform.root,
            noteColor, pixelsPerUnit, sortingOrder, projectileRadius);

        OnAttack?.Invoke();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        var pc = GetComponent<PlayerController>();
        Vector2 aim = pc != null && Application.isPlaying ? pc.AimDirection : Vector2.right;
        Vector2 origin = (Vector2)transform.position + muzzleOffset + aim * muzzleDistance;
        Gizmos.color = new Color(1f, 0.8f, 0f, 0.8f);
        Gizmos.DrawLine(origin, origin + aim * range);
        Gizmos.DrawWireSphere(origin + aim * range, 0.1f);
    }
#endif
}
