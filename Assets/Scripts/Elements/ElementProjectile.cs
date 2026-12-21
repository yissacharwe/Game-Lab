using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An element note fired by ElementCaster. Uses the element's animated sprite,
/// flies straight, fades out at the end of its range, and applies the element's effect on hit.
/// </summary>
public class ElementProjectile : MonoBehaviour
{
    private ElementLibrary.Element data;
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
    private static readonly Collider2D[] chainBuffer = new Collider2D[16];

    public static ElementProjectile Spawn(ElementLibrary.Element data, Vector2 position, Vector2 direction,
        LayerMask hitLayers, Transform owner, int sortingOrder)
    {
        var go = new GameObject($"{data.type}Note");
        go.transform.position = position;
        go.layer = owner != null ? owner.gameObject.layer : 0;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = data.radius;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        var sr = visual.gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;
        if (PixelArt.UnlitMaterial != null) sr.sharedMaterial = PixelArt.UnlitMaterial;

        var p = go.AddComponent<ElementProjectile>();
        p.data = data;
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
        if (travelled >= data.range - 0.0001f) Finish();
    }

    private void Update()
    {
        int f = frames.Length > 1 ? (int)((Time.time + phase) * data.frameRate) % frames.Length : 0;
        sr.sprite = frames[f];

        float t = Time.time * 16f + phase;
        visual.localPosition = centerOffset + new Vector3(0f, Mathf.Sin(t) * 0.02f, 0f);

        float k = Mathf.InverseLerp(FadeStart, 1f, travelled / data.range);
        var c = sr.color; c.a = 1f - k; sr.color = c;
        visual.localScale = Vector3.one * (1f + 0.3f * k);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (finished || other.isTrigger) return;
        if (owner != null && other.transform.IsChildOf(owner)) return;
        if ((hitLayers.value & (1 << other.gameObject.layer)) == 0) return;

        var health = other.GetComponentInParent<Health>();
        if (health == null || health.IsDead || alreadyHit.Contains(health)) return;
        alreadyHit.Add(health);

        Hit(health);
        if (data.effect != ElementEffect.Pierce) Finish();
    }

    private void Hit(Health target)
    {
        bool applied = target.TakeDamage(data.damage, direction * data.knockback);

        switch (data.effect)
        {
            case ElementEffect.Burn:
                StatusEffects.For(target.gameObject).ApplyBurn(data.effectAmount, data.effectDuration, data.effectStrength);
                break;
            case ElementEffect.Slow:
                StatusEffects.For(target.gameObject).ApplySlow(data.effectStrength, data.effectDuration);
                break;
            case ElementEffect.Chain:
                Chain(target);
                break;
            case ElementEffect.Heal:
                if (applied && ownerHealth != null) ownerHealth.Heal(data.effectAmount);
                break;
        }
    }

    private void Chain(Health first)
    {
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = hitLayers, useTriggers = false };
        Vector2 from = first.transform.position;
        int count = Physics2D.OverlapCircle(from, data.effectStrength, filter, chainBuffer);

        var targets = new List<Health>();
        for (int i = 0; i < count; i++)
        {
            var h = chainBuffer[i].GetComponentInParent<Health>();
            if (h != null && h != first && !h.IsDead && !targets.Contains(h)) targets.Add(h);
        }
        targets.Sort((a, b) =>
            ((Vector2)a.transform.position - from).sqrMagnitude.CompareTo(((Vector2)b.transform.position - from).sqrMagnitude));

        for (int i = 0; i < targets.Count && i < data.effectAmount; i++)
        {
            Vector2 to = targets[i].transform.position;
            targets[i].TakeDamage(data.damage, (to - from).normalized * data.knockback);
            Bolt(from, to, data.tint);
            from = to;
        }
    }

    private static Material lineMaterial;
    private static void Bolt(Vector2 a, Vector2 b, Color color)
    {
        var go = new GameObject("ChainBolt");
        var lr = go.AddComponent<LineRenderer>();
        if (lineMaterial == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) lineMaterial = new Material(shader);
        }
        lr.sharedMaterial = lineMaterial;
        lr.startWidth = lr.endWidth = 0.03f;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = 450;
        // jagged line
        const int segments = 6;
        lr.positionCount = segments + 1;
        Vector2 perp = Vector2.Perpendicular(b - a).normalized;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float jitter = (i == 0 || i == segments) ? 0f : Random.Range(-0.06f, 0.06f);
            lr.SetPosition(i, Vector2.Lerp(a, b, t) + perp * jitter);
        }
        Destroy(go, 0.12f);
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        Destroy(gameObject);
    }
}
