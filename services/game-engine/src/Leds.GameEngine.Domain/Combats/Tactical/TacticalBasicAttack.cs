namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>A built-in tactical action; this descriptor is never learned, equipped or persisted as a spell.</summary>
public static class TacticalBasicAttack
{
    public const string Key = "action.basic.attack";
    public const string LegacyKey = "skill.basic.strike";
    public const string Name = "Attaque";

    public static CombatantSkill Descriptor { get; } = CombatantSkill.Create(
        Key, Name, "Damage", "SingleEnemy", "Damage", manaCost: 0, chargeCost: 0, basePower: 0,
        tags: ["melee", "visual:fist"], emotionalRegister: "Neutral");

    public static bool Is(CombatantSkill skill) => skill.Key == Key;

    /// <summary>Old persisted/loadout keys still satisfy basic-attack-only rules.</summary>
    public static bool IsAnyBasicKey(string key) =>
        key == Key || string.Equals(key, LegacyKey, StringComparison.OrdinalIgnoreCase);
}
