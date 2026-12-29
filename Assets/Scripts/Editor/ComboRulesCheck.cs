using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Checks WheelResolver against the design. Menu: Tools > Orpheus > Check Combo Rules.
/// A = air, E = earth, Z = electric, F = fire, L = life (plants), W = water.
/// </summary>
public static class ComboRulesCheck
{
    private static readonly string[,] cases =
    {
        // several combos on one wheel
        { "EFEFEF", "Fireball, Fireball, Fireball" },
        { "EFFEFF", "Fireball (medium), Fireball (medium)" },
        { "EFFF", "Fireball (strong)" },
        { "EFFFF", "Fireball (strong), Fire" },
        { "AWFEWF", "Fire Tornado, Clay Trap" },
        { "EFWLAA", "Fireball, Heal +1, Air (medium)" },
        { "EFFZFL", "Fireball (medium), Electric (medium), Life (weak)" },
        // combos
        { "AZW", "Lightning Tornado" }, { "ZAW", "Lightning Tornado" }, { "ZAZAZW", "Lightning Tornado (strong)" },
        { "ZA", "Lightning Cloud" }, { "ZZA", "Lightning Cloud (medium)" },
        { "WL", "Heal +1" }, { "WLL", "Heal +3" }, { "WWLLL", "Heal +4" }, { "WWLLLL", "Heal +6" },
        { "FWZ", "Thundersteam" }, { "EAZ", "Charged Dust" }, { "EFAA", "Meteor Shower" },
        { "WWAA", "Tsunami" }, { "FAWZLE", "Harmony" },
        // table: on the wheel, then loaded
        { "FF", "Fire (medium)" }, { "FA", "Fire (medium)" }, { "FW", "Steam" }, { "FZ", "Electrified Fire" }, { "FL", "Fire" }, { "FE", "Fire (weak)" },
        { "AF", "Fire (medium)" }, { "AAF", "Air (medium)" }, { "AA", "Air (medium)" }, { "AW", "Tornado" }, { "AZ", "Static (hurts you!)" }, { "AL", "Tumbleweed" }, { "AE", "Dust Cloud" },
        { "WF", "Steam" }, { "WA", "Water (medium)" }, { "WW", "Water (medium)" }, { "WZ", "Shock (hurts you!)" }, { "WE", "Mud" },
        { "ZF", "Electric (medium)" }, { "ZW", "Shock (hurts you!)" }, { "ZZ", "Electric (medium)" }, { "ZL", "Electric, Life (weak)" }, { "ZE", "Earth" },
        { "LF", "Fire" }, { "LA", "Pollen Cloud" }, { "LW", "Life (medium)" }, { "LZ", "Life (weak), Electric" }, { "LL", "Life (medium)" }, { "LE", "Earth" },
        { "EF", "Fireball" }, { "EA", "Dust Cloud" }, { "EW", "Mud" }, { "EZ", "Earth" }, { "EL", "Life (medium)" }, { "EE", "Earth (medium)" },
        // earth is used up by loose fire
        { "FEF", "Fire" }, { "FEEF", "Fire (weak), Fireball" }, { "FEEE", "" },
    };

    [MenuItem("Tools/Orpheus/Check Combo Rules")]
    private static void Run()
    {
        int failed = 0;
        for (int i = 0; i < cases.GetLength(0); i++)
        {
            var wheel = new List<ElementType>();
            foreach (char c in cases[i, 0]) wheel.Add(Parse(c));
            string got = string.Join(", ", WheelResolver.Resolve(wheel).attacks.Select(WheelResolver.Describe));
            if (got == cases[i, 1]) continue;
            failed++;
            Debug.LogError($"Combo rules: {cases[i, 0]} gave '{got}', expected '{cases[i, 1]}'");
        }
        if (failed == 0) Debug.Log($"Combo rules: all {cases.GetLength(0)} cases pass.");
    }

    private static ElementType Parse(char c)
    {
        switch (c)
        {
            case 'A': return ElementType.Air;
            case 'E': return ElementType.Earth;
            case 'Z': return ElementType.Electric;
            case 'F': return ElementType.Fire;
            case 'L': return ElementType.Life;
            default: return ElementType.Water;
        }
    }
}
