using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An area attack: clouds, steam, tornadoes, mud, tumbleweed and tsunami.
/// Steam stays where it was cast and hurts Orpheus if he lingers; everything else moves toward the aim.
/// Notes that fly into a zone can change it (see Touch): electric + steam, fire + pollen and so on.
/// </summary>
public class AttackZone : MonoBehaviour
{
    private static readonly List<AttackZone> active = new();

    private AttackKind kind;
    private int level;
    private ElementLibrary library;
    private AttackSettings s;
    private LayerMask layers;
    private Transform owner;
    private Health ownerHealth;

    private Vector2 velocity;
    private float travelLeft, radius, duration, age, nextTick;
    private bool endsAfterTravel, burning;
    private float exposure, nextPlayerHit;
    private readonly HashSet<Health> hitOnce = new();

    private class Puff { public SpriteRenderer sr; public Vector2 offset; public float phase, size; }
    private readonly List<Puff> puffs = new();
    private Color color;
    private bool funnel;

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    /// <summary>aimDistance: how far away the mouse is. Clouds stop there instead of drifting past the enemies.</summary>
    public static void Spawn(AttackKind kind, int level, Vector2 position, Vector2 direction, float aimDistance,
        ElementLibrary library, LayerMask layers, Transform owner, Health ownerHealth)
    {
        var go = new GameObject(kind.ToString());
        go.transform.position = position;
        var z = go.AddComponent<AttackZone>();
        z.kind = kind;
        z.level = level;
        z.library = library;
        z.s = library.attacks;
        z.layers = layers;
        z.owner = owner;
        z.ownerHealth = ownerHealth;
        z.Setup(direction.normalized, aimDistance);
        z.BuildVisuals();
    }

    private void Setup(Vector2 dir, float aimDistance)
    {
        float cloudTravel = Mathf.Clamp(aimDistance, 0.3f, s.cloudTravel);
        float size = s.Size(level);
        switch (kind)
        {
            case AttackKind.Steam:
            case AttackKind.Thundersteam:
                radius = s.steamRadius * size;
                duration = s.steamDuration;
                break;
            case AttackKind.Tornado:
            case AttackKind.FireTornado:
            case AttackKind.LightningTornado:
                radius = s.tornadoRadius * size;
                Travel(dir, s.tornadoSpeed, s.tornadoTravel, true);
                break;
            case AttackKind.Tumbleweed:
                radius = s.tumbleweedRadius * size;
                Travel(dir, s.tumbleweedSpeed, s.tumbleweedTravel, true);
                break;
            case AttackKind.Tsunami:
                radius = s.tsunamiRadius * size;
                Travel(dir, s.tsunamiSpeed, s.tsunamiTravel, true);
                break;
            case AttackKind.Mud:
            case AttackKind.ClayTrap:
                radius = s.mudRadius * size;
                duration = kind == AttackKind.ClayTrap ? s.clayTime : s.mudDuration;
                break;
            case AttackKind.LightningCloud:
                radius = s.cloudRadius * size;
                Travel(dir, s.cloudSpeed, cloudTravel, false);
                duration = s.lightningCloudDuration;
                nextTick = 0.5f;
                break;
            default: // dust, charged dust, pollen
                radius = s.cloudRadius * size;
                Travel(dir, s.cloudSpeed, cloudTravel, false);
                duration = s.cloudDuration;
                break;
        }
    }

    private void Travel(Vector2 dir, float speed, float distance, bool endAfter)
    {
        velocity = dir * speed;
        travelLeft = distance;
        endsAfterTravel = endAfter;
        duration = distance / Mathf.Max(0.1f, speed);
    }

    private Vector2 Center => transform.position;

    // ---------- behaviour ----------

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        age += dt;
        if (age >= duration) { Destroy(gameObject); return; }

        MoveCaughtEnemies();
        if (age >= nextTick) Tick();
        if (kind == AttackKind.Steam || kind == AttackKind.Thundersteam) HurtLingeringPlayer(dt);
    }

    private void MoveCaughtEnemies()
    {
        bool pulls = kind == AttackKind.Tornado || kind == AttackKind.FireTornado || kind == AttackKind.LightningTornado;
        bool carries = kind == AttackKind.Tumbleweed || kind == AttackKind.Tsunami;
        if (!pulls && !carries) return;

        foreach (var h in Targets())
        {
            var status = StatusEffects.For(h.gameObject);
            if (status.IsStuck || !h.TryGetComponent(out Rigidbody2D rb)) continue;
            status.Displace(0.1f);
            Vector2 toCenter = Center - rb.position;
            rb.linearVelocity = pulls
                ? velocity + Vector2.ClampMagnitude(toCenter * 4f, 1f) * s.tornadoPull
                : velocity;
        }
    }

    private void Tick()
    {
        var electric = library.Get(ElementType.Electric);
        Color boltColor = electric != null ? electric.tint : Color.white;

        switch (kind)
        {
            case AttackKind.Steam:
            case AttackKind.Thundersteam:
                nextTick = age + s.steamTick;
                foreach (var h in Targets())
                {
                    StatusEffects.For(h.gameObject).ApplyWet(s.wetTime);
                    if (kind == AttackKind.Steam) h.TakeDamage(s.Damage(s.steamDamage, level));
                    else Shock(h, s.steamDamage, Center, boltColor);
                }
                if (kind == AttackKind.Thundersteam) Crackle(boltColor);
                break;

            case AttackKind.Tornado:
            case AttackKind.FireTornado:
            case AttackKind.LightningTornado:
                nextTick = age + s.tornadoTick;
                int damage = s.Damage(s.tornadoDamage, level);
                foreach (var h in Targets())
                {
                    if (kind == AttackKind.FireTornado) ElementDamage.DealFire(h, damage, Vector2.zero, library);
                    else if (kind == AttackKind.Tornado) ElementDamage.Deal(h, ElementType.Water, damage, Vector2.zero, s);
                    else Shock(h, s.tornadoDamage, Center + Vector2.up * radius, boltColor);
                }
                if (kind == AttackKind.LightningTornado) Crackle(boltColor);
                break;

            case AttackKind.DustCloud:
            case AttackKind.ChargedDust:
                nextTick = age + 0.5f;
                Vector2 from = Center;
                foreach (var h in Targets())
                {
                    StatusEffects.For(h.gameObject).ApplyBlind(s.blindTime);
                    if (kind != AttackKind.ChargedDust) continue;
                    Vector2 at = h.transform.position;
                    Shock(h, s.chargedDustDamage, from, boltColor); // jumps from enemy to enemy
                    from = at;
                }
                if (kind == AttackKind.ChargedDust) Crackle(boltColor);
                break;

            case AttackKind.PollenCloud:
                nextTick = age + 0.5f;
                foreach (var h in Targets())
                {
                    if (burning) ElementDamage.DealFire(h, s.Damage(s.burningPollenDamage, level), Vector2.zero, library);
                    else StatusEffects.For(h.gameObject).ApplyWeaken(s.pollenWeakenTime);
                }
                break;

            case AttackKind.LightningCloud:
                nextTick = age + s.lightningStrikeInterval;
                var near = ElementDamage.FindTargets(Center, s.lightningStrikeRange * s.Size(level), layers, owner);
                if (near.Count > 0) Shock(near[0], s.lightningStrikeDamage, Center, boltColor);
                break;

            case AttackKind.Mud:
                nextTick = age + 0.2f;
                foreach (var h in Targets()) StatusEffects.For(h.gameObject).ApplySlow(s.mudSpeedMultiplier, 0.4f);
                break;

            case AttackKind.ClayTrap:
                nextTick = float.MaxValue; // hardens once, on whoever is standing in it
                foreach (var h in Targets()) StatusEffects.For(h.gameObject).ApplyClay(s.clayTime);
                break;

            case AttackKind.Tumbleweed:
            case AttackKind.Tsunami:
                nextTick = age + 0.05f;
                bool wave = kind == AttackKind.Tsunami;
                foreach (var h in Targets())
                    if (hitOnce.Add(h))
                        ElementDamage.Deal(h, wave ? ElementType.Water : ElementType.Life,
                            s.Damage(wave ? s.tsunamiDamage : s.tumbleweedDamage, level), Vector2.zero, s);
                break;
        }
    }

    private List<Health> Targets() => ElementDamage.FindTargets(Center, radius, layers, owner);

    private void Shock(Health target, int baseDamage, Vector2 from, Color boltColor)
    {
        AttackVisuals.Bolt(from, target.transform.position, boltColor);
        ElementDamage.Deal(target, ElementType.Electric, s.Damage(baseDamage, level), Vector2.zero, s);
    }

    private void Crackle(Color boltColor) =>
        AttackVisuals.Bolt(Center + Random.insideUnitCircle * radius, Center + Random.insideUnitCircle * radius, boltColor);

    private void HurtLingeringPlayer(float dt)
    {
        if (ownerHealth == null || ownerHealth.IsDead) return;
        Vector2 body = (Vector2)ownerHealth.transform.position + new Vector2(0f, 0.25f);
        if ((body - Center).sqrMagnitude > radius * radius)
        {
            exposure = Mathf.Max(0f, exposure - dt);
            return;
        }
        exposure += dt;
        if (exposure < Grace || Time.time < nextPlayerHit) return;
        nextPlayerHit = Time.time + s.steamPlayerTick;
        ownerHealth.TakeDamage(1);
    }

    private float Grace => kind == AttackKind.Thundersteam ? s.thundersteamGrace : s.steamGrace;

    // ---------- reacting to notes flying through ----------

    /// <summary>Tell every zone at this position that an element note passed through it.</summary>
    public static void Touch(Vector2 position, ElementType element)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var z = active[i];
            if ((position - z.Center).sqrMagnitude <= z.radius * z.radius) z.React(element);
        }
    }

    private void React(ElementType element)
    {
        if (element == ElementType.Electric)
        {
            if (kind == AttackKind.Steam) Become(AttackKind.Thundersteam);
            else if (kind == AttackKind.DustCloud) Become(AttackKind.ChargedDust);
        }
        else if (element == ElementType.Fire)
        {
            if (kind == AttackKind.Mud)
            {
                Become(AttackKind.ClayTrap);
                duration = age + s.clayTime;
            }
            else if (kind == AttackKind.PollenCloud && !burning)
            {
                burning = true;
                nextTick = age;
                color = new Color(1f, 0.5f, 0.15f, 0.55f);
                AttackVisuals.Burst(Center, radius, color);
            }
        }
    }

    private void Become(AttackKind newKind)
    {
        kind = newKind;
        nextTick = age;
        color = ColorOf(kind);
        AttackVisuals.Burst(Center, radius, color);
    }

    // ---------- visuals ----------

    private static Color ColorOf(AttackKind kind)
    {
        switch (kind)
        {
            case AttackKind.Steam: return new Color(0.9f, 0.95f, 1f, 0.4f);
            case AttackKind.Thundersteam: return new Color(0.75f, 0.65f, 1f, 0.45f);
            case AttackKind.DustCloud: return new Color(0.65f, 0.5f, 0.32f, 0.5f);
            case AttackKind.ChargedDust: return new Color(0.6f, 0.42f, 0.55f, 0.55f);
            case AttackKind.PollenCloud: return new Color(0.85f, 0.85f, 0.3f, 0.45f);
            case AttackKind.LightningCloud: return new Color(0.3f, 0.27f, 0.42f, 0.7f);
            case AttackKind.Tornado: return new Color(0.55f, 0.75f, 0.95f, 0.5f);
            case AttackKind.FireTornado: return new Color(1f, 0.45f, 0.1f, 0.55f);
            case AttackKind.LightningTornado: return new Color(0.55f, 0.4f, 0.9f, 0.55f);
            case AttackKind.Mud: return new Color(0.35f, 0.22f, 0.12f, 0.6f);
            case AttackKind.ClayTrap: return new Color(0.75f, 0.42f, 0.25f, 0.8f);
            case AttackKind.Tumbleweed: return new Color(0.6f, 0.5f, 0.2f, 0.9f);
            default: return new Color(0.25f, 0.5f, 1f, 0.55f); // tsunami
        }
    }

    private void BuildVisuals()
    {
        color = ColorOf(kind);
        funnel = kind == AttackKind.Tornado || kind == AttackKind.FireTornado || kind == AttackKind.LightningTornado;
        bool ground = kind == AttackKind.Mud || kind == AttackKind.ClayTrap;
        int count = kind == AttackKind.Tumbleweed ? 4 : 12;
        for (int i = 0; i < count; i++)
        {
            var p = new Puff { phase = Random.value * 10f };
            if (funnel) // stacked rings, wider toward the top
            {
                float k = i / (count - 1f);
                p.offset = new Vector2(0f, Mathf.Lerp(-0.2f, radius * 1.3f, k));
                p.size = Mathf.Lerp(0.25f, 1f, k) * radius / 0.16f;
            }
            else
            {
                p.offset = Random.insideUnitCircle * radius * 0.65f;
                p.size = Random.Range(0.35f, 0.55f) * radius / 0.16f;
            }
            p.sr = AttackVisuals.MakePuff(transform, color, ground ? 1 : 380);
            puffs.Add(p);
        }
        Animate();
    }

    private void Update()
    {
        if (travelLeft > 0f)
        {
            Vector2 step = Vector2.ClampMagnitude(velocity * Time.deltaTime, travelLeft);
            travelLeft -= step.magnitude;
            transform.position += (Vector3)step;
        }
        else if (endsAfterTravel) { Destroy(gameObject); return; }
        Animate();
    }

    private void Animate()
    {
        float fade = Mathf.Clamp01(Mathf.Min((age + 0.05f) / 0.2f, (duration - age) / 0.4f));
        Color c = color;
        // steam turns red as it gets close to hurting Orpheus
        if (exposure > 0f) c = Color.Lerp(c, new Color(1f, 0.25f, 0.2f, 0.6f), exposure / Mathf.Max(0.01f, Grace));
        c.a *= fade;
        if (!funnel && kind != AttackKind.Tumbleweed) c.a *= 0.55f; // many puffs overlap; keep characters visible

        float t = Time.time;
        foreach (var p in puffs)
        {
            Vector2 wobble = funnel
                ? new Vector2(Mathf.Sin(t * 9f + p.offset.y * 6f) * 0.1f, 0f)
                : kind == AttackKind.Mud || kind == AttackKind.ClayTrap
                    ? Vector2.zero
                    : new Vector2(Mathf.Sin(t * 1.7f + p.phase), Mathf.Cos(t * 1.3f + p.phase)) * 0.06f;
            p.sr.transform.localPosition = p.offset + wobble;
            p.sr.transform.localScale = new Vector3(p.size, funnel ? p.size * 0.35f : p.size, 1f);
            p.sr.color = c;
        }
        if (kind == AttackKind.Tumbleweed) transform.Rotate(0f, 0f, (velocity.x >= 0f ? -400f : 400f) * Time.deltaTime);
    }
}
