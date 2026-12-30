using System;
using UnityEngine;

/// <summary>
/// Stats and sprites for every element. One asset lives at Assets/Resources/ElementLibrary
/// and is created and filled with the sprites from elements.aseprite automatically
/// (Tools → Orpheus → Refill Element Sprites re-does the sprites).
/// </summary>
[CreateAssetMenu(menuName = "Orpheus/Element Library", fileName = "ElementLibrary")]
public class ElementLibrary : ScriptableObject
{
    [Serializable]
    public class Element
    {
        public ElementType type;
        [Tooltip("Name of the tag for this element in elements.aseprite.")]
        public string aseTag;
        [Tooltip("Animation frames (filled automatically from elements.aseprite).")]
        public Sprite[] frames;
        public float frameRate = 10f;
        [Tooltip("Colour used for effects like the electric chain, and for the fallback sprite.")]
        public Color tint = Color.white;
        [Tooltip("Where the note sits on the circular staff, in pixels above (+) or below (-) the middle line.")]
        public int staffPitch;

        [Header("Projectile")]
        public int damage = 1;
        public float speed = 7f;
        public float range = 4f;
        public float knockback = 3f;
        [Tooltip("Hitbox radius in world units.")]
        public float radius = 0.1f;

        [Header("Effect on hit")]
        public ElementEffect effect;
        [Tooltip("Burn: damage per tick · Chain: number of extra targets · Heal: health restored.")]
        public int effectAmount = 1;
        [Tooltip("Burn: total burn time · Slow: slow time (seconds).")]
        public float effectDuration = 2f;
        [Tooltip("Slow: speed multiplier (0.5 = half speed) · Chain: jump range in world units · Burn: seconds between ticks.")]
        public float effectStrength = 0.5f;
    }

    public Element[] elements = CreateDefaults();

    [Tooltip("Balance numbers for combos and element reactions.")]
    public AttackSettings attacks = new AttackSettings();

    public Element Get(ElementType type)
    {
        if (elements != null)
            foreach (var e in elements)
                if (e != null && e.type == type) return e;
        return null;
    }

    public static Element[] CreateDefaults() => new[]
    {
        new Element { type = ElementType.Fire, aseTag = "fire", tint = new Color(1f, 0.45f, 0.1f), staffPitch = 3,
            damage = 2, speed = 7f, range = 4f, knockback = 2f, radius = 0.1f,
            effect = ElementEffect.Burn, effectAmount = 1, effectDuration = 2f, effectStrength = 0.6f },
        new Element { type = ElementType.Water, aseTag = "water", tint = new Color(0.35f, 0.6f, 1f), staffPitch = 0,
            damage = 1, speed = 6f, range = 4f, knockback = 7f, radius = 0.1f,
            effect = ElementEffect.Slow, effectAmount = 0, effectDuration = 2f, effectStrength = 0.5f },
        new Element { type = ElementType.Earth, aseTag = "earth", tint = new Color(0.5f, 0.3f, 0.15f), staffPitch = -6,
            damage = 3, speed = 4.5f, range = 3f, knockback = 5f, radius = 0.15f,
            effect = ElementEffect.None },
        new Element { type = ElementType.Air, aseTag = "air", tint = new Color(0.9f, 0.95f, 1f), staffPitch = 6,
            damage = 1, speed = 11f, range = 6f, knockback = 2f, radius = 0.08f,
            effect = ElementEffect.Pierce },
        new Element { type = ElementType.Electric, aseTag = "elec", tint = new Color(0.6f, 0.2f, 1f), staffPitch = 4,
            damage = 1, speed = 9f, range = 5f, knockback = 1f, radius = 0.08f,
            effect = ElementEffect.Chain, effectAmount = 2, effectStrength = 1.8f },
        new Element { type = ElementType.Life, aseTag = "life", tint = new Color(0.45f, 0.85f, 0.3f), staffPitch = -3,
            damage = 1, speed = 6f, range = 4f, knockback = 2f, radius = 0.12f,
            effect = ElementEffect.Heal, effectAmount = 1 },
    };

    /// <summary>Runtime fallback if no library asset exists (no sprites: a coloured note is drawn instead).</summary>
    public static ElementLibrary CreateRuntimeDefault()
    {
        var lib = CreateInstance<ElementLibrary>();
        lib.elements = CreateDefaults();
        return lib;
    }

    private static Sprite[] fallbackCache = new Sprite[6];
    /// <summary>First frame to show for an element (or a generated coloured note if it has no sprites).</summary>
    public static Sprite[] FramesOrFallback(Element e)
    {
        if (e.frames != null && e.frames.Length > 0) return e.frames;
        int i = (int)e.type;
        if (fallbackCache[i] == null)
        {
            string[] note =
            {
                "....XX..", "....XXX.", "....X.XX", "....X..X", "....X...", "....X...",
                "....X...", ".XXXX...", "XXXXX...", "XXXXX...", ".XXX....",
            };
            fallbackCache[i] = PixelArt.FromRows(note, e.tint, new Color(0.1f, 0.08f, 0.05f), true, 100, new Vector2(0.5f, 0.5f));
        }
        return new[] { fallbackCache[i] };
    }
}
