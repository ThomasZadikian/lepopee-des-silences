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

    private static CombatantSkill MagicDescriptor { get; } = CombatantSkill.Create(
        Key, Name, "Damage", "SingleEnemy", "Damage", manaCost: 0, chargeCost: 0, basePower: 0,
        tags: ["visual:magic"], category: "Magic", emotionalRegister: "Neutral");

    public static bool UsesMagic(Combatant actor) => actor.Side == CombatantSide.Player
        && (string.Equals(actor.SourceDefinitionKey, "character.mina", StringComparison.OrdinalIgnoreCase)
            || string.Equals(actor.SourceDefinitionKey, "character.mane", StringComparison.OrdinalIgnoreCase));

    public static CombatantSkill For(Combatant actor) => UsesMagic(actor) ? MagicDescriptor : Descriptor;

    public static int Power(Combatant actor) =>
        UsesMagic(actor) ? actor.EffectiveMagicAttack : actor.EffectiveAttackPower;

    // A free attack is deliberately not a talent: defense always mitigates it,
    // even against a weaker defender. The 20-point stability avoids a hard
    // subtraction that would make low-level encounters immune to basic attacks.
    public static int DamageAgainst(Combatant actor,Combatant target)
    {
        int power=Power(actor);
        if(power<=0)return 0;
        int defense=UsesMagic(actor)?target.EffectiveMagicDefense:target.EffectiveDefense;
        return Math.Max(1,(int)Math.Round(power*20m/(20m+Math.Max(0,defense)),MidpointRounding.AwayFromZero));
    }

    public static bool Is(CombatantSkill skill) => skill.Key == Key;

    /// <summary>Old persisted/loadout keys still satisfy basic-attack-only rules.</summary>
    public static bool IsAnyBasicKey(string key) =>
        key == Key || string.Equals(key, LegacyKey, StringComparison.OrdinalIgnoreCase);
}
