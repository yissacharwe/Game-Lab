using System.Collections.Generic;

public enum AttackKind
{
    Element, // a plain element note (possibly stronger, weaker or electrified)
    Fireball,
    MeteorShower,
    Tornado,
    LightningTornado,
    FireTornado,
    Steam,
    Thundersteam,
    DustCloud,
    ChargedDust,
    PollenCloud,
    LightningCloud,
    Mud,
    ClayTrap,
    Tumbleweed,
    Tsunami,
    Heal,
    StaticCharge, // bad mix: Orpheus gets shocked while enemies are close
    SelfShock,    // bad mix: Orpheus gets shocked
    Harmony,
}

/// <summary>One attack that will fire when the wheel is released.</summary>
public class PlannedAttack
{
    public AttackKind kind;
    public ElementType element;
    /// <summary>1 very weak, 2 weak, 3 basic, 4 medium, 5 strong.</summary>
    public int level = WheelResolver.Basic;
    /// <summary>Fire that also chains lightning.</summary>
    public bool electrified;
    /// <summary>Health restored (Heal only).</summary>
    public int amount;
    /// <summary>Positions on the wheel of the notes this attack is made of.</summary>
    public List<int> notes = new List<int>();

    public bool HurtsPlayer => kind == AttackKind.StaticCharge || kind == AttackKind.SelfShock;
}

/// <summary>What the notes on the wheel will do when fired.</summary>
public class WheelPlan
{
    public List<PlannedAttack> attacks = new List<PlannedAttack>();
    /// <summary>For each note: index into attacks, or -1 if it fizzles.</summary>
    public int[] attackOfNote;
    /// <summary>For each note: true if a bad reaction used it up (drawn greyed out).</summary>
    public bool[] spent;
}

/// <summary>
/// Turns the notes on the wheel into attacks. No Unity code in here, only the rules:
///  1. Read from the first note and take the longest combo that starts there (TryCombo).
///  2. Carry on after it, so a second combo on the wheel fires as well.
///  3. Leftover notes next to each other react using the element table (React).
///  4. Leftovers never react with a combo, or across one.
/// Test cases: Tools > Orpheus > Check Combo Rules.
/// </summary>
public static class WheelResolver
{
    public const int VeryWeak = 1, Weak = 2, Basic = 3, Medium = 4, Strong = 5;
    public const int MaxFireballFire = 3;

    private const ElementType Air = ElementType.Air, Earth = ElementType.Earth, Electric = ElementType.Electric,
        Fire = ElementType.Fire, Life = ElementType.Life, Water = ElementType.Water;

    private class Recipe
    {
        public AttackKind kind;
        public ElementType[] notes;
        public Recipe(AttackKind kind, params ElementType[] notes) { this.kind = kind; this.notes = notes; }
    }

    // Fixed-order combos. Add a line here for a new one, then give it an effect in AttackCaster.
    private static readonly Recipe[] recipes =
    {
        new Recipe(AttackKind.MeteorShower, Earth, Fire, Air, Air),
        new Recipe(AttackKind.FireTornado, Air, Water, Fire),
        new Recipe(AttackKind.Thundersteam, Fire, Water, Electric),
        new Recipe(AttackKind.ClayTrap, Earth, Water, Fire),
        new Recipe(AttackKind.ChargedDust, Earth, Air, Electric),
    };

    public static WheelPlan Resolve(IReadOnlyList<ElementType> wheel)
    {
        var plan = new WheelPlan();
        int count = wheel.Count;
        plan.attackOfNote = new int[count];
        plan.spent = new bool[count];

        var leftovers = new List<int>();
        int i = 0;
        while (i < count)
        {
            // Earth loaded right after loose fire is used up smothering it, so it can't start a fireball.
            bool earthIsSpent = wheel[i] == Earth && leftovers.Count > 0 && wheel[i - 1] == Fire;
            int length;
            PlannedAttack combo = TryCombo(wheel, i, earthIsSpent, out length);
            if (combo == null)
            {
                leftovers.Add(i);
                i++;
                continue;
            }
            React(wheel, leftovers, plan);
            leftovers.Clear();
            for (int k = 0; k < length; k++) combo.notes.Add(i + k);
            plan.attacks.Add(combo);
            i += length;
        }
        React(wheel, leftovers, plan);

        for (int n = 0; n < count; n++) plan.attackOfNote[n] = -1;
        for (int a = 0; a < plan.attacks.Count; a++)
            foreach (int n in plan.attacks[a].notes) plan.attackOfNote[n] = a;
        return plan;
    }

    // ---------- combos ----------

    /// <summary>Longest combo starting at this note, or null.</summary>
    private static PlannedAttack TryCombo(IReadOnlyList<ElementType> wheel, int start, bool earthIsSpent, out int length)
    {
        length = 0;
        PlannedAttack best = null;

        // Harmony: one of each element, any order
        if (wheel.Count - start >= 6)
        {
            int seen = 0;
            for (int k = 0; k < 6; k++) seen |= 1 << (int)wheel[start + k];
            if (seen == 63)
            {
                length = 6;
                return new PlannedAttack { kind = AttackKind.Harmony };
            }
        }

        foreach (var recipe in recipes)
        {
            if (recipe.notes.Length <= length || start + recipe.notes.Length > wheel.Count) continue;
            if (earthIsSpent && recipe.kind == AttackKind.MeteorShower) continue;
            bool matches = true;
            for (int k = 0; k < recipe.notes.Length; k++)
                if (wheel[start + k] != recipe.notes[k]) matches = false;
            if (!matches) continue;
            length = recipe.notes.Length;
            best = new PlannedAttack { kind = recipe.kind };
        }

        // Lightning tornado: any mix of air and electric, then 1 water
        int air = 0, electric = 0;
        int at = start;
        while (at < wheel.Count && (wheel[at] == Air || wheel[at] == Electric))
        {
            if (wheel[at] == Air) air++; else electric++;
            at++;
        }
        if (air > 0 && electric > 0 && at < wheel.Count && wheel[at] == Water && air + electric + 1 > length)
        {
            length = air + electric + 1;
            best = new PlannedAttack { kind = AttackKind.LightningTornado, level = Clamp(Basic + air + electric - 2) };
        }

        // Fireball: 1 earth, then 1 to 3 fire
        if (wheel[start] == Earth && !earthIsSpent)
        {
            int fire = CountRun(wheel, start + 1, Fire);
            if (fire > MaxFireballFire) fire = MaxFireballFire;
            if (fire > 0 && fire + 1 > length)
            {
                length = fire + 1;
                best = new PlannedAttack { kind = AttackKind.Fireball, level = Basic + fire - 1 };
            }
        }

        // Lightning cloud: any number of electric, then 1 air
        electric = CountRun(wheel, start, Electric);
        if (electric > 0 && CountRun(wheel, start + electric, Air) > 0 && electric + 1 > length)
        {
            length = electric + 1;
            best = new PlannedAttack { kind = AttackKind.LightningCloud, level = Clamp(Basic + electric - 1) };
        }

        int water = CountRun(wheel, start, Water);
        if (water > 0)
        {
            // Heal: every water feeds up to 2 plants. A full pair heals 3, a single plant 1.
            int plants = CountRun(wheel, start + water, Life);
            if (plants > water * 2) plants = water * 2;
            if (plants > (water - 1) * 2 && water + plants > length)
            {
                length = water + plants;
                best = new PlannedAttack { kind = AttackKind.Heal, amount = plants / 2 * 3 + plants % 2 };
            }
            // Tsunami: 2+ water, then 2+ air
            air = CountRun(wheel, start + water, Air);
            if (water >= 2 && air >= 2 && water + air > length)
            {
                length = water + air;
                best = new PlannedAttack { kind = AttackKind.Tsunami, level = Clamp(Basic + water + air - 4) };
            }
        }
        return best;
    }

    private static int CountRun(IReadOnlyList<ElementType> wheel, int start, ElementType type)
    {
        int run = 0;
        while (start + run < wheel.Count && wheel[start + run] == type) run++;
        return run;
    }

    // ---------- element table ----------

    /// <summary>
    /// Leftover notes side by side: each new note reacts with what came before it.
    /// Outer case = already on the wheel, inner case = the note being loaded.
    /// </summary>
    private static void React(IReadOnlyList<ElementType> wheel, List<int> run, WheelPlan plan)
    {
        PlannedAttack current = null;
        foreach (int note in run)
        {
            ElementType added = wheel[note];

            // Nothing to react with: start fresh. (Clouds, tornadoes and so on are finished once made.)
            if (current == null || current.kind != AttackKind.Element)
            {
                current = Start(plan, added, note);
                continue;
            }
            if (added == current.element)
            {
                current.level = Clamp(current.level + 1);
                current.notes.Add(note);
                continue;
            }

            switch (current.element)
            {
                case Fire:
                    switch (added)
                    {
                        case Air: Join(current, note, AttackKind.Element, 1); break;
                        case Water: Join(current, note, current.electrified ? AttackKind.Thundersteam : AttackKind.Steam, 0); break;
                        case Electric: Join(current, note, AttackKind.Element, 0); current.electrified = true; break;
                        case Life: Join(current, note, AttackKind.Element, 0); plan.spent[note] = true; break;
                        case Earth:
                            Join(current, note, AttackKind.Element, 0);
                            plan.spent[note] = true;
                            current.level--;
                            if (current.level < VeryWeak) // too much earth puts the fire out
                            {
                                foreach (int n in current.notes) plan.spent[n] = true;
                                plan.attacks.Remove(current);
                                current = null;
                            }
                            break;
                    }
                    break;

                case Air:
                    switch (added)
                    {
                        case Fire:
                            if (current.level > Basic) // 2+ air: too windy to light
                            {
                                Join(current, note, AttackKind.Element, 0);
                                plan.spent[note] = true;
                            }
                            else
                            {
                                Join(current, note, AttackKind.Element, 1);
                                current.element = Fire;
                            }
                            break;
                        case Water: Join(current, note, AttackKind.Tornado, 0); break;
                        case Electric: Join(current, note, AttackKind.StaticCharge, 0); break;
                        case Life: Join(current, note, AttackKind.Tumbleweed, 0); break;
                        case Earth: Join(current, note, AttackKind.DustCloud, 0); break;
                    }
                    break;

                case Water:
                    switch (added)
                    {
                        case Fire: Join(current, note, AttackKind.Steam, 0); break;
                        case Air: Join(current, note, AttackKind.Element, 1); break; // 2+ of each is a tsunami
                        case Electric: Join(current, note, AttackKind.SelfShock, 0); break;
                        case Life: Replace(current, note, Life, Medium); break; // normally a Heal combo
                        case Earth: Join(current, note, AttackKind.Mud, 0); break;
                    }
                    break;

                case Electric:
                    switch (added)
                    {
                        case Fire: Join(current, note, AttackKind.Element, 1); break;
                        case Air: Join(current, note, AttackKind.LightningCloud, 0); break; // normally a combo
                        case Water: Join(current, note, AttackKind.SelfShock, 0); break;
                        case Life: // lightning still fires, and the plants come out weak
                            current = Start(plan, Life, note);
                            current.level = Weak;
                            break;
                        case Earth: Cancel(current, note, Earth, plan); break;
                    }
                    break;

                case Life:
                    switch (added)
                    {
                        case Fire: Cancel(current, note, Fire, plan); break; // plants burn, fire stays
                        case Air: Join(current, note, AttackKind.PollenCloud, 0); break;
                        case Water: Join(current, note, AttackKind.Element, 1); break;
                        case Electric:
                            current.level = Clamp(current.level - 1);
                            current = Start(plan, Electric, note);
                            break;
                        case Earth: Cancel(current, note, Earth, plan); break; // crushed
                    }
                    break;

                case Earth:
                    switch (added)
                    {
                        case Fire: Join(current, note, AttackKind.Fireball, 0); break; // normally a combo
                        case Air: Join(current, note, AttackKind.DustCloud, 0); break;
                        case Water: Join(current, note, AttackKind.Mud, 0); break;
                        case Electric: Join(current, note, AttackKind.Element, 0); plan.spent[note] = true; break;
                        case Life: Replace(current, note, Life, Medium); break;
                    }
                    break;
            }
        }
    }

    private static PlannedAttack Start(WheelPlan plan, ElementType element, int note)
    {
        var attack = new PlannedAttack { kind = AttackKind.Element, element = element };
        attack.notes.Add(note);
        plan.attacks.Add(attack);
        return attack;
    }

    /// <summary>The new note becomes part of the attack.</summary>
    private static void Join(PlannedAttack current, int note, AttackKind kind, int levelChange)
    {
        current.kind = kind;
        current.level = Clamp(current.level + levelChange);
        current.notes.Add(note);
    }

    /// <summary>The attack turns into another element.</summary>
    private static void Replace(PlannedAttack current, int note, ElementType element, int level)
    {
        current.element = element;
        current.level = level;
        current.electrified = false;
        current.notes.Add(note);
    }

    /// <summary>What was on the wheel is destroyed and the new note takes over.</summary>
    private static void Cancel(PlannedAttack current, int note, ElementType element, WheelPlan plan)
    {
        foreach (int n in current.notes) plan.spent[n] = true;
        Replace(current, note, element, Basic);
    }

    private static int Clamp(int level)
    {
        if (level < VeryWeak) return VeryWeak;
        return level > Strong ? Strong : level;
    }

    // ---------- names ----------

    public static string Describe(PlannedAttack attack)
    {
        string name;
        switch (attack.kind)
        {
            case AttackKind.Element: name = (attack.electrified ? "Electrified " : "") + attack.element; break;
            case AttackKind.Heal: return "Heal +" + attack.amount;
            case AttackKind.MeteorShower: return "Meteor Shower";
            case AttackKind.LightningTornado: name = "Lightning Tornado"; break;
            case AttackKind.FireTornado: return "Fire Tornado";
            case AttackKind.DustCloud: name = "Dust Cloud"; break;
            case AttackKind.ChargedDust: return "Charged Dust";
            case AttackKind.PollenCloud: name = "Pollen Cloud"; break;
            case AttackKind.LightningCloud: name = "Lightning Cloud"; break;
            case AttackKind.ClayTrap: return "Clay Trap";
            case AttackKind.StaticCharge: return "Static (hurts you!)";
            case AttackKind.SelfShock: return "Shock (hurts you!)";
            default: name = attack.kind.ToString(); break;
        }
        switch (attack.level)
        {
            case VeryWeak: return name + " (very weak)";
            case Weak: return name + " (weak)";
            case Medium: return name + " (medium)";
            case Strong: return name + " (strong)";
            default: return name;
        }
    }
}
