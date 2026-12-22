using System.Collections;
using UnityEngine;

/// <summary>
/// Burn and slow effects on an enemy. Added automatically when an element hits;
/// you don't need to add it yourself.
/// </summary>
public class StatusEffects : MonoBehaviour
{
    private float slowUntil;
    private float slowMultiplier = 1f;
    private Coroutine burnRoutine;

    /// <summary>Multiply movement speed by this (1 = normal).</summary>
    public float SpeedMultiplier => Time.time < slowUntil ? slowMultiplier : 1f;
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

    public void ApplyBurn(int damagePerTick, float duration, float interval)
    {
        if (burnRoutine != null) StopCoroutine(burnRoutine); // refresh
        burnRoutine = StartCoroutine(Burn(damagePerTick, duration, Mathf.Max(0.25f, interval)));
    }

    private IEnumerator Burn(int dmg, float duration, float interval)
    {
        var health = GetComponent<Health>();
        float end = Time.time + duration;
        while (Time.time < end && health != null && !health.IsDead)
        {
            yield return new WaitForSeconds(interval);
            if (health != null && !health.IsDead) health.TakeDamage(dmg);
        }
        burnRoutine = null;
    }
}
