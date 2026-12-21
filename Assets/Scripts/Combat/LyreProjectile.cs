using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A golden music note fired by the lyre. Flies straight, damages the first enemy it touches,
/// and fades out as it reaches its maximum range — so the player can see how far the lyre reaches.
/// Created by PlayerAttack; you don't need to place this in the scene.
/// </summary>
public class LyreProjectile : MonoBehaviour
{
    private Vector2 direction;
    private float speed, range, travelled, knockback;
    private int damage;
    private LayerMask hitLayers, blockingLayers;
    private Transform owner;
    private bool finished;

    private Rigidbody2D rb;
    private Transform visual;
    private SpriteRenderer sr;
    private float wobblePhase;

    private const float FadeStart = 0.75f; // start fading at 75% of the range

    private static readonly Dictionary<Color, Sprite> noteSprites = new();

    public static LyreProjectile Spawn(Vector2 position, Vector2 direction, float speed, float range, int damage,
        float knockback, LayerMask hitLayers, LayerMask blockingLayers, Transform owner,
        Color color, int pixelsPerUnit, int sortingOrder, float colliderRadius)
    {
        var go = new GameObject("LyreNote");
        go.transform.position = position;
        go.layer = owner != null ? owner.gameObject.layer : 0;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = colliderRadius;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        var sr = visual.gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = GetNoteSprite(color, pixelsPerUnit);
        sr.sortingOrder = sortingOrder;
        if (PixelArt.UnlitMaterial != null) sr.sharedMaterial = PixelArt.UnlitMaterial;

        var p = go.AddComponent<LyreProjectile>();
        p.rb = rb; p.visual = visual; p.sr = sr;
        p.direction = direction.normalized;
        p.speed = speed; p.range = range; p.damage = damage; p.knockback = knockback;
        p.hitLayers = hitLayers; p.blockingLayers = blockingLayers; p.owner = owner;
        p.wobblePhase = Random.value * 10f;
        return p;
    }

    private void FixedUpdate()
    {
        if (finished) return;
        float step = speed * Time.fixedDeltaTime;
        if (travelled + step >= range) step = range - travelled;
        rb.MovePosition(rb.position + direction * step);
        travelled += step;
        if (travelled >= range - 0.0001f) Finish();
    }

    private void Update()
    {
        // Little bob and sway so it reads as a floating music note
        float t = Time.time * 18f + wobblePhase;
        visual.localPosition = new Vector3(0f, Mathf.Sin(t) * 0.025f, 0f);
        visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.5f) * 12f);

        // Fade out over the last part of the range: the point where it vanishes is the lyre's reach
        float k = Mathf.InverseLerp(FadeStart, 1f, travelled / range);
        var c = sr.color; c.a = 1f - k; sr.color = c;
        visual.localScale = Vector3.one * (1f + 0.3f * k);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (finished || other.isTrigger) return;
        if (owner != null && other.transform.IsChildOf(owner)) return;

        int bit = 1 << other.gameObject.layer;
        if ((hitLayers.value & bit) != 0)
        {
            var health = other.GetComponentInParent<Health>();
            if (health != null && !health.IsDead)
            {
                health.TakeDamage(damage, direction * knockback);
                Finish();
                return;
            }
        }
        if ((blockingLayers.value & bit) != 0) Finish();
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        Destroy(gameObject);
    }

    private static Sprite GetNoteSprite(Color color, int ppu)
    {
        if (noteSprites.TryGetValue(color, out var s) && s != null) return s;
        string[] eighthNote =
        {
            "....XX..",
            "....XXX.",
            "....X.XX",
            "....X..X",
            "....X...",
            "....X...",
            "....X...",
            ".XXXX...",
            "XXXXX...",
            "XXXXX...",
            ".XXX....",
        };
        Color outline = new Color(0.25f, 0.15f, 0f, 1f);
        s = PixelArt.FromRows(eighthNote, color, outline, true, ppu, new Vector2(0.5f, 0.35f));
        noteSprites[color] = s;
        return s;
    }
}
