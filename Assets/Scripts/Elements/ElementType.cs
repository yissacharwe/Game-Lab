public enum ElementType
{
    Air,
    Earth,
    Electric,
    Fire,
    Life,
    Water,
}

/// <summary>Special behaviour an element's projectile has on hit.</summary>
public enum ElementEffect
{
    None,
    Burn,   // damage over time
    Slow,   // slows the enemy
    Pierce, // flies through enemies
    Chain,  // jumps to nearby enemies
    Heal,   // heals the player on hit
}
