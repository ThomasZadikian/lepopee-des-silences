namespace Leds.GameEngine.Domain.Combats.Typing;

/// <summary>
/// Stable persisted type values. Values 1–7 are historical archive registers.
/// New campaign combat uses Neutral and the eight elemental types at values 8–15;
/// the old values must never be reassigned to preserve serialized snapshots.
/// </summary>
public enum EmotionalType
{
    Neutral = 0,

    /// <summary>Effroi — terror, dread.</summary>
    Effroi = 1,

    /// <summary>Déni — refusal, avoidance.</summary>
    Deni = 2,

    /// <summary>Mélancolie — sorrow, withdrawal.</summary>
    Melancolie = 3,

    /// <summary>Rupture — breaking, violence.</summary>
    Rupture = 4,

    /// <summary>Mémoire — the past, remembrance.</summary>
    Memoire = 5,

    /// <summary>Silence — the void, absence.</summary>
    Silence = 6,

    /// <summary>Folie — madness, loss of self.</summary>
    Folie = 7,

    // New types use fresh wire values; archived enum ordinals are never reassigned.
    Fire = 8, Water = 9, Ice = 10, Lightning = 11, Earth = 12, Wind = 13, Light = 14, Darkness = 15
}