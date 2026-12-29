using System.Collections;
using UnityEngine;

/// <summary>
/// Burn, slow, wet, blind, weaken and clay effects on an enemy. Added automatically when an element hits;
/// you don't need to add it yourself.
/// </summary>
public class StatusEffects : MonoBehaviour
{
    private float slowUntil;
    private float slowMultiplier = 1f;
    private Coroutine burnRoutine;
    private float burnUntil, wetUntil, blindUntil, weakUntil, clayUntil, displacedUntil;

    /// <summary>Multiply movement speed by this (1 = normal).</summary>
    public float SpeedMultiplier => IsStuck ? 0f : Time.time < slowUntil ? slowMultiplier : 1f;
    /// <summary>Takes more electric damage; other elements react to it (see ElementDamage).</summary>
    public bool IsWet => Time.time < wetUntil;
    /// <summary>Can't see the player, so it shouldn't chase.</summary>
    public bool IsBlind => Time.time < blindUntil;
    /// <summary>Attacks less strongly.</summary>
    public bool IsWeakened => Time.time < weakUntil;
    /// <summary>Stuck in hardened clay. Earth shatters it for bonus damage.</summary>
    public bool IsInClay => Time.time < clayUntil;
    public bool IsStuck => IsInClay;
    /// <summary>Being moved by a tornado, tumbleweed or wave, so it shouldn't move itself.</summary>
    public bool IsDisplaced => Time.time < displacedUntil;
    public bool IsBurning => burnRoutine != null;

    public static StatusEffects For(GameObject go)
    {
        if (!go.TryGetComponent(out StatusEffects s)) s = go.AddComponent<StatusEffects>();
        return s;
    }

    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = Time.time < slowUntil ? Mathf.Min(slowMultiplier, multiplier) : multiplier;
        slowUntil = Mathf.Max(slowUntil, Time.time + duration);
    }

    public void ApplyWet(float duration) => wetUntil = Mathf.Max(wetUntil, Time.time + duration);
    public void ClearWet() => wetUntil = 0f;
    public void ApplyBlind(float duration) => blindUntil = Mathf.Max(blindUntil, Time.time + duration);
    public void ApplyWeaken(float duration) => weakUntil = Mathf.Max(weakUntil, Time.time + duration);
    public void ApplyClay(float duration) => clayUntil = Mathf.Max(clayUntil, Time.time + duration);
    public void ClearClay() => clayUntil = 0f;
    public void Displace(float duration) => displacedUntil = Time.time + duration;

    public void ApplyBurn(int damagePerTick, float duration, float interval)
    {
        burnUntil = Mathf.Max(burnUntil, Time.time + duration);
        if (burnRoutine != null) StopCoroutine(burnRoutine); // refresh
        burnRoutine = StartCoroutine(Burn(damagePerTick, Mathf.Max(0.25f, interval)));
    }

    public void ExtendBurn(float seconds)
    {
        if (IsBurning) burnUntil += seconds;
    }

    public void ClearBurn()
    {
        burnUntil = 0f;
        if (burnRoutine != null) StopCoroutine(burnRoutine);
        burnRoutine = null;
    }

    private IEnumerator Burn(int dmg, float interval)
    {
        var health = GetComponent<Health>();
        while (Time.time < burnUntil && health != null && !health.IsDead)
        {
            yield return new WaitForSeconds(interval);
            if (health != null && !health.IsDead) health.TakeDamage(dmg);
        }
        burnRoutine = null;
    }

    // ---------- coloured dots above the enemy, one per active effect ----------

    private Transform dots;
    private readonly SpriteRenderer[] dotRenderers = new SpriteRenderer[5];
    private static readonly Color[] dotColors =
    {
        new Color(0.3f, 0.6f, 1f),    // wet
        new Color(1f, 0.5f, 0.1f),    // burning
        new Color(0.6f, 0.45f, 0.3f), // blind
        new Color(0.85f, 0.85f, 0.3f), // weakened
        new Color(0.8f, 0.4f, 0.25f), // clay
    };

    private void LateUpdate()
    {
        if (dots == null)
        {
            dots = new GameObject("StatusDots").transform;
            for (int i = 0; i < dotRenderers.Length; i++)
            {
                dotRenderers[i] = AttackVisuals.MakePuff(dots, dotColors[i], 445);
                dotRenderers[i].transform.localScale = Vector3.one * 0.2f;
            }
        }

        dots.position = transform.position + new Vector3(0f, 0.36f, 0f);
        float x = 0f;
        for (int i = 0; i < dotRenderers.Length; i++)
        {
            bool on = i == 0 ? IsWet : i == 1 ? IsBurning : i == 2 ? IsBlind : i == 3 ? IsWeakened : IsInClay;
            dotRenderers[i].enabled = on;
            if (!on) continue;
            dotRenderers[i].transform.localPosition = new Vector3(x, 0f, 0f);
            x += 0.08f;
        }
        dots.position -= new Vector3(Mathf.Max(0f, x - 0.08f) * 0.5f, 0f, 0f); // centre the row
    }

    private void OnDestroy()
    {
        if (dots != null) Destroy(dots.gameObject);
    }
}
