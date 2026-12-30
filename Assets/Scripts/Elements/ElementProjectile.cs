using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An element note fired by ElementCaster. Uses the element's animated sprite,
/// flies straight, fades out at the end of its range, and applies the element's effect on hit.
/// Fireballs are the same thing with an explosion at the end.
/// </summary>
public class ElementProjectile : MonoBehaviour
{
    private ElementLibrary library;
    private AttackSettings settings;
    private ElementLibrary.Element data;
    private int level;
    private bool electrified, isFireball;
    private float baseScale;
    private Sprite[] frames;
    private Vector2 direction;
    private float travelled;
    private LayerMask hitLayers;
    private Transform owner;
    private Health ownerHealth;
    private bool finished;
    private readonly HashSet<Health> alreadyHit = new();

    private Rigidbody2D rb;
    private Transform visual;
    private SpriteRenderer sr;
    private Vector3 centerOffset;
    private float phase;

    private const float FadeStart = 0.75f;

    /// <summary>Fireball: bigger, flies straight and explodes on the first enemy or at the end of its range.</summary>
    public static ElementProjectile SpawnFireball(ElementLibrary library, ElementLibrary.Element fire, Vector2 position,
        Vector2 direction, LayerMask hitLayers, Transform owner, int sortingOrder, int level)
    {
        var p = Spawn(library, fire, position, direction, hitLayers, owner, sortingOrder, level, false);
        p.isFireball = true;
        p.baseScale *= 1.6f;
        var core = AttackVisuals.MakePuff(p.transform, new Color(1f, 0.35f, 0.05f, 0.75f), sortingOrder - 1);
        core.transform.localScale = Vector3.one * p.baseScale * 0.55f;
        return p;
    }

    public static ElementProjectile Spawn(ElementLibrary library, ElementLibrary.Element data, Vector2 position, Vector2 direction,
        LayerMask hitLayers, Transform owner, int sortingOrder, int level = WheelResolver.Basic, bool electrified = false)
    {
        float size = library.attacks.Size(level);
        var go = new GameObject($"{data.type}Note");
        go.transform.position = position;
        go.layer = owner != null ? owner.gameObject.layer : 0;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = data.radius * size;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        var sr = visual.gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;
        if (PixelArt.UnlitMaterial != null) sr.sharedMaterial = PixelArt.UnlitMaterial;

        var p = go.AddComponent<ElementProjectile>();
        p.library = library;
        p.settings = library.attacks;
        p.data = data;
        p.level = level;
        p.electrified = electrified;
        p.baseScale = size;
        p.frames = ElementLibrary.FramesOrFallback(data);
        sr.sprite = p.frames[0];
        p.centerOffset = -p.frames[0].bounds.center; // these sprites' pivots sit below the art; centre them
        p.rb = rb; p.visual = visual; p.sr = sr;
        p.direction = direction.normalized;
        p.hitLayers = hitLayers;
        p.owner = owner;
        p.ownerHealth = owner != null ? owner.GetComponentInChildren<Health>() : null;
        p.phase = Random.value * 10f;
        return p;
    }

    private void FixedUpdate()
    {
        if (finished) return;
        float step = data.speed * Time.fixedDeltaTime;
        if (travelled + step >= data.range) step = data.range - travelled;
        rb.MovePosition(rb.position + direction * step);
        travelled += step;

        // clouds change when the right note flies through them
        AttackZone.Touch(rb.position, data.type);
        if (electrified) AttackZone.Touch(rb.position, ElementType.Electric);

        if (travelled >= data.range - 0.0001f) Finish();
    }

    private void Update()
    {
        int f = frames.Length > 1 ? (int)((Time.time + phase) * data.frameRate) % frames.Length : 0;
        sr.sprite = frames[f];

        float t = Time.time * 16f + phase;
        visual.localPosition = centerOffset * baseScale + new Vector3(0f, Mathf.Sin(t) * 0.02f, 0f);

        float k = Mathf.InverseLerp(FadeStart, 1f, travelled / data.range);
        Color c = Color.white;
        if (electrified && (int)(Time.time * 12f) % 2 == 0) c = new Color(0.75f, 0.6f, 1f);
        c.a = 1f - k;
        sr.color = c;
        visual.localScale = Vector3.one * baseScale * (1f + 0.3f * k);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (finished || other.isTrigger) return;
        if (owner != null && other.transform.IsChildOf(owner)) return;
        if ((hitLayers.value & (1 << other.gameObject.layer)) == 0) return;

        var health = other.GetComponentInParent<Health>();
        if (health == null || health.IsDead || alreadyHit.Contains(health)) return;
        alreadyHit.Add(health);
        if (isFireball) { Finish(); return; } // the explosion does the damage

        Hit(health);
        if (data.effect != ElementEffect.Pierce) Finish();
    }

    private void Hit(Health target)
    {
        int damage = settings.Damage(data.damage, level);
        bool applied = ElementDamage.Deal(target, data.type, damage, direction * data.knockback, settings, out bool dried);

        switch (data.effect)
        {
            case ElementEffect.Burn:
                if (!dried) StatusEffects.For(target.gameObject).ApplyBurn(data.effectAmount, data.effectDuration, data.effectStrength);
                break;
            case ElementEffect.Slow:
                StatusEffects.For(target.gameObject).ApplySlow(data.effectStrength, data.effectDuration);
                break;
            case ElementEffect.Chain:
                Chain(target, data);
                break;
            case ElementEffect.Heal:
                if (applied && ownerHealth != null) ownerHealth.Heal(settings.Damage(data.effectAmount, level));
                break;
        }

        if (electrified)
        {
            var electric = library.Get(ElementType.Electric);
            if (electric != null) Chain(target, electric);
        }
    }

    private void Chain(Health first, ElementLibrary.Element electric)
    {
        Vector2 from = first.transform.position;
        var targets = ElementDamage.FindTargets(from, electric.effectStrength, hitLayers, owner);
        targets.Remove(first);

        for (int i = 0; i < targets.Count && i < electric.effectAmount; i++)
        {
            Vector2 to = targets[i].transform.position;
            ElementDamage.Deal(targets[i], ElementType.Electric, settings.Damage(electric.damage, level),
                (to - from).normalized * electric.knockback, settings);
            AttackVisuals.Bolt(from, to, electric.tint);
            from = to;
        }
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        if (isFireball)
            ElementDamage.Explode(transform.position, settings.fireballSplash * settings.Size(level),
                settings.Damage(settings.fireballDamage, level), library, hitLayers, owner);
        Destroy(gameObject);
    }
}
