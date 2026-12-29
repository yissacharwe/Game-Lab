using System;
using UnityEngine;

/// <summary>
/// Balance numbers for combos and element reactions.
/// Edit them on Assets/Resources/ElementLibrary, under "Attacks".
/// </summary>
[Serializable]
public class AttackSettings
{
    [Header("Power levels: very weak, weak, basic, medium, strong")]
    public float[] damageByLevel = { 0.4f, 0.7f, 1f, 1.5f, 2f };
    public float[] sizeByLevel = { 0.7f, 0.85f, 1f, 1.25f, 1.5f };
    [Tooltip("How far from Orpheus things aimed at the mouse can land.")]
    public float castRange = 3f;

    [Header("Fireball / meteors")]
    public int fireballDamage = 3;
    public float fireballSplash = 0.45f;
    public int meteorCount = 6;
    public int meteorDamage = 2;
    public float meteorSpread = 0.9f;
    public float meteorSplash = 0.4f;

    [Header("Steam (stays where it was cast)")]
    public float steamRadius = 0.9f;
    public float steamDuration = 5f;
    public int steamDamage = 1;
    public float steamTick = 0.8f;
    [Tooltip("Seconds Orpheus can stand in steam before it starts hurting him.")]
    public float steamGrace = 1.5f;
    public float thundersteamGrace = 0.75f;
    [Tooltip("Seconds between hits on Orpheus after the grace time.")]
    public float steamPlayerTick = 1f;

    [Header("Clouds (blow toward the mouse)")]
    public float cloudRadius = 0.7f;
    public float cloudSpeed = 2.5f;
    public float cloudTravel = 2.5f;
    public float cloudDuration = 4f;
    public float blindTime = 2f;
    public float pollenWeakenTime = 4f;
    public int chargedDustDamage = 1;
    public int burningPollenDamage = 1;

    [Header("Lightning cloud")]
    public float lightningCloudDuration = 10f;
    public float lightningStrikeInterval = 2f;
    public float lightningStrikeRange = 2f;
    public int lightningStrikeDamage = 2;

    [Header("Tornadoes")]
    public float tornadoRadius = 0.8f;
    public float tornadoSpeed = 1.8f;
    public float tornadoTravel = 5f;
    public float tornadoPull = 2f;
    public int tornadoDamage = 1;
    public float tornadoTick = 0.5f;

    [Header("Mud / clay")]
    public float mudRadius = 0.8f;
    public float mudDuration = 5f;
    [Range(0f, 1f)] public float mudSpeedMultiplier = 0.4f;
    public float clayTime = 3f;
    [Tooltip("Extra damage when earth hits an enemy stuck in clay.")]
    public int clayShatterDamage = 3;

    [Header("Tumbleweed / tsunami")]
    public float tumbleweedRadius = 0.35f;
    public float tumbleweedSpeed = 3f;
    public float tumbleweedTravel = 4f;
    public int tumbleweedDamage = 1;
    public float tsunamiRadius = 1.1f;
    public float tsunamiSpeed = 4f;
    public float tsunamiTravel = 4.5f;
    public int tsunamiDamage = 2;

    [Header("Bad mixes")]
    public int selfShockDamage = 1;
    public float staticDuration = 3f;
    public float staticRange = 1f;
    public float staticInterval = 1f;

    [Header("Harmony")]
    public int harmonyDamage = 5;

    [Header("Wet and burning enemies")]
    public float wetTime = 4f;
    [Tooltip("Electric damage multiplier on wet or burning enemies.")]
    public float electricBonus = 1.5f;
    [Tooltip("Plant damage multiplier on burning enemies.")]
    public float plantOnBurning = 0.5f;
    [Tooltip("Earth on a wet enemy slows it for this long (keep shorter than mud).")]
    public float wetEarthSlowTime = 1f;
    [Tooltip("Air on a wet enemy chills it: weaker attacks for this long.")]
    public float wetAirWeakenTime = 2f;
    [Tooltip("Seconds of burning added by each air hit.")]
    public float airBurnExtension = 1.5f;

    public int Damage(int baseDamage, int level) =>
        baseDamage <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(baseDamage * ByLevel(damageByLevel, level)));

    public float Size(int level) => ByLevel(sizeByLevel, level);

    private static float ByLevel(float[] values, int level) =>
        values == null || values.Length == 0 ? 1f : values[Mathf.Clamp(level - 1, 0, values.Length - 1)];
}
