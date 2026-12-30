using System.Collections.Generic;
using UnityEngine;

/// <summary>Finding targets and dealing elemental damage, including the wet / burning / clay rules.</summary>
public static class ElementDamage
{
    private static readonly List<Collider2D> hits = new();

    /// <summary>Living things in a circle, nearest first. Never includes the owner.</summary>
    public static List<Health> FindTargets(Vector2 center, float radius, LayerMask layers, Transform owner)
    {
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = layers, useTriggers = false };
        var found = new List<Health>();
        int count = Physics2D.OverlapCircle(center, radius, filter, hits);
        for (int i = 0; i < count; i++)
        {
            if (owner != null && hits[i].transform.IsChildOf(owner)) continue;
            var h = hits[i].GetComponentInParent<Health>();
            if (h != null && !h.IsDead && !found.Contains(h)) found.Add(h);
        }
        found.Sort((a, b) =>
            ((Vector2)a.transform.position - center).sqrMagnitude.CompareTo(((Vector2)b.transform.position - center).sqrMagnitude));
        return found;
    }

    /// <summary>
    /// Damages a target with an element and applies what that element does to wet, burning or clay-covered enemies.
    /// Returns true if the damage was applied. dried = fire was spent drying a wet enemy, so don't set it alight.
    /// </summary>
    public static bool Deal(Health target, ElementType element, int damage, Vector2 knockback, AttackSettings s, out bool dried)
    {
        dried = false;
        if (target == null || target.IsDead) return false;
        var status = StatusEffects.For(target.gameObject);

        if (element == ElementType.Electric && (status.IsWet || status.IsBurning))
            damage = Mathf.CeilToInt(damage * s.electricBonus);
        else if (element == ElementType.Life && status.IsBurning)
            damage = Mathf.FloorToInt(damage * s.plantOnBurning);
        else if (element == ElementType.Earth && status.IsInClay)
        {
            damage += s.clayShatterDamage;
            status.ClearClay();
        }

        bool applied = damage > 0 && target.TakeDamage(damage, knockback);
        if (target.IsDead) return applied;

        switch (element)
        {
            case ElementType.Fire:
                dried = status.IsWet;
                status.ClearWet();
                break;
            case ElementType.Water:
                status.ClearBurn();
                status.ApplyWet(s.wetTime);
                break;
            case ElementType.Earth:
                if (status.IsWet) status.ApplySlow(0.6f, s.wetEarthSlowTime);
                break;
            case ElementType.Air:
                if (status.IsWet) status.ApplyWeaken(s.wetAirWeakenTime);
                status.ExtendBurn(s.airBurnExtension);
                break;
        }
        return applied;
    }

    public static bool Deal(Health target, ElementType element, int damage, Vector2 knockback, AttackSettings s) =>
        Deal(target, element, damage, knockback, s, out _);

    /// <summary>Fire damage that also sets the target alight (unless it was wet).</summary>
    public static void DealFire(Health target, int damage, Vector2 knockback, ElementLibrary library)
    {
        Deal(target, ElementType.Fire, damage, knockback, library.attacks, out bool dried);
        var fire = library.Get(ElementType.Fire);
        if (!dried && fire != null && !target.IsDead)
            StatusEffects.For(target.gameObject).ApplyBurn(fire.effectAmount, fire.effectDuration, fire.effectStrength);
    }

    /// <summary>Fire explosion (fireballs and meteors).</summary>
    public static void Explode(Vector2 center, float radius, int damage, ElementLibrary library, LayerMask layers, Transform owner)
    {
        foreach (var h in FindTargets(center, radius, layers, owner))
        {
            Vector2 away = (Vector2)h.transform.position - center;
            DealFire(h, damage, away.normalized * 3f, library);
        }
        AttackVisuals.Burst(center, radius, new Color(1f, 0.5f, 0.1f, 0.8f));
    }
}
