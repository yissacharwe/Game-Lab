using System.Collections;
using UnityEngine;

/// <summary>Carries out a PlannedAttack: spawns the projectile, cloud, tornado and so on. Used by ElementCaster.</summary>
public class AttackCaster
{
    private readonly MonoBehaviour host;
    private readonly ElementLibrary library;
    private readonly PlayerController controller;
    private readonly Transform owner;
    private readonly Health ownerHealth;
    private readonly int sortingOrder;

    private AttackSettings S => library.attacks;
    private Vector2 Body => (Vector2)host.transform.position + new Vector2(0f, 0.25f);

    public AttackCaster(MonoBehaviour host, ElementLibrary library, PlayerController controller, int sortingOrder)
    {
        this.host = host;
        this.library = library;
        this.controller = controller;
        this.sortingOrder = sortingOrder;
        owner = host.transform.root;
        ownerHealth = host.GetComponentInParent<Health>();
    }

    public void Cast(PlannedAttack attack, Vector2 origin, LayerMask layers)
    {
        Vector2 aim = controller.MouseWorldPosition - origin;
        if (aim.sqrMagnitude < 0.01f) aim = controller.AimDirection;
        Vector2 dir = aim.normalized;
        Vector2 mousePoint = Body + Vector2.ClampMagnitude(controller.MouseWorldPosition - Body, S.castRange);

        switch (attack.kind)
        {
            case AttackKind.Element:
                var data = library.Get(attack.element);
                if (data != null)
                    ElementProjectile.Spawn(library, data, origin, dir, layers, owner, sortingOrder, attack.level, attack.electrified);
                break;

            case AttackKind.Fireball:
                var fire = library.Get(ElementType.Fire);
                if (fire != null)
                    ElementProjectile.SpawnFireball(library, fire, origin, dir, layers, owner, sortingOrder, attack.level);
                break;

            case AttackKind.MeteorShower:
                host.StartCoroutine(MeteorShower(mousePoint, layers));
                break;

            case AttackKind.Heal:
                if (ownerHealth != null) ownerHealth.Heal(attack.amount);
                AttackVisuals.Burst(Body, 0.6f, new Color(0.45f, 0.9f, 0.35f, 0.7f));
                break;

            case AttackKind.SelfShock:
                ShockPlayer(Body + Random.insideUnitCircle.normalized * 0.5f, S.selfShockDamage);
                break;

            case AttackKind.StaticCharge:
                host.StartCoroutine(StaticCharge(layers));
                break;

            case AttackKind.Harmony:
                Harmony(layers);
                break;

            case AttackKind.Steam:
            case AttackKind.Thundersteam:
                AttackZone.Spawn(attack.kind, attack.level, Body, dir, 0f, library, layers, owner, ownerHealth);
                break;

            case AttackKind.Mud:
            case AttackKind.ClayTrap:
                AttackZone.Spawn(attack.kind, attack.level, mousePoint, dir, 0f, library, layers, owner, ownerHealth);
                break;

            default: // clouds, tornadoes, tumbleweed, tsunami: start just in front of Orpheus
                Vector2 bodyDir = controller.MouseWorldPosition - Body;
                float aimDistance = bodyDir.magnitude - 0.5f;
                bodyDir = bodyDir.sqrMagnitude < 0.01f ? controller.AimDirection : bodyDir.normalized;
                AttackZone.Spawn(attack.kind, attack.level, Body + bodyDir * 0.5f, bodyDir, aimDistance, library, layers, owner, ownerHealth);
                break;
        }
    }

    private void ShockPlayer(Vector2 from, int damage)
    {
        var electric = library.Get(ElementType.Electric);
        AttackVisuals.Bolt(from, Body, electric != null ? electric.tint : Color.white);
        if (ownerHealth != null) ownerHealth.TakeDamage(damage);
    }

    private IEnumerator StaticCharge(LayerMask layers)
    {
        float end = Time.time + S.staticDuration;
        while (Time.time < end)
        {
            var near = ElementDamage.FindTargets(Body, S.staticRange, layers, owner);
            if (near.Count > 0)
            {
                ShockPlayer(near[0].transform.position, S.selfShockDamage);
                yield return new WaitForSeconds(S.staticInterval);
            }
            else yield return new WaitForSeconds(0.1f);
        }
    }

    private IEnumerator MeteorShower(Vector2 center, LayerMask layers)
    {
        for (int i = 0; i < S.meteorCount; i++)
        {
            // two out of three meteors go for an enemy near the aim point, the rest land at random
            Vector2 target = center + Random.insideUnitCircle * S.meteorSpread;
            var near = ElementDamage.FindTargets(center, S.meteorSpread * 1.5f, layers, owner);
            if (near.Count > 0 && i % 3 != 2)
                target = (Vector2)near[Random.Range(0, near.Count)].transform.position + Random.insideUnitCircle * 0.15f;
            host.StartCoroutine(Meteor(target, layers));
            yield return new WaitForSeconds(0.15f);
        }
    }

    private IEnumerator Meteor(Vector2 target, LayerMask layers)
    {
        const float fallTime = 0.45f;
        var sr = AttackVisuals.MakePuff(null, new Color(1f, 0.45f, 0.1f), 430);
        Vector2 start = target + new Vector2(0.7f, 2f);
        for (float t = 0f; t < fallTime; t += Time.deltaTime)
        {
            float k = t / fallTime;
            sr.transform.position = Vector2.Lerp(start, target, k * k);
            sr.transform.localScale = Vector3.one * 0.7f;
            yield return null;
        }
        Object.Destroy(sr.gameObject);
        ElementDamage.Explode(target, S.meteorSplash, S.meteorDamage, library, layers, owner);
        AttackZone.Touch(target, ElementType.Fire);
    }

    /// <summary>One of every element: hits every enemy on screen.</summary>
    private void Harmony(LayerMask layers)
    {
        var cam = Camera.main;
        if (cam == null) return;
        float reach = cam.orthographicSize * Mathf.Sqrt(1f + cam.aspect * cam.aspect);
        foreach (var h in ElementDamage.FindTargets(cam.transform.position, reach, layers, owner))
        {
            Vector3 view = cam.WorldToViewportPoint(h.transform.position);
            if (view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) continue;
            Vector2 away = (Vector2)h.transform.position - Body;
            h.TakeDamage(S.harmonyDamage, away.normalized * 4f);
        }
        AttackVisuals.Burst(Body, reach, new Color(1f, 0.85f, 0.3f, 0.6f));
        // TODO: lower Doubt here once the Doubt meter exists.
    }
}
