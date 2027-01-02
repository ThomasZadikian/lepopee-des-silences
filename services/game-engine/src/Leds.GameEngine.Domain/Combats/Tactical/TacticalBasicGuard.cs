namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>A free self-defence action, independent of any learned technique.</summary>
public static class TacticalBasicGuard
{
    public const string Key = "action.basic.guard";
    public const string LegacyKey = "skill.basic.guard";
    public const string Name = "Garde";
    public const int DefaultPower = 5;

    private static readonly CombatantSkill Standard = Create(DefaultPower);

    public static bool Is(CombatantSkill skill) => skill.Key == Key;

    public static CombatantSkill For(Combatant actor,bool campaignBalance=false)
    {
        // Keep authored training setups and existing starter guard values; the
        // old loadout item no longer controls availability or costs.
        if(campaignBalance)return Create(CampaignCombatBalance.BasicGuard);
        var existing = actor.PermanentSkills.FirstOrDefault(skill =>
            string.Equals(skill.Key, LegacyKey, StringComparison.OrdinalIgnoreCase));
        return existing is { BasePower: > 0 } && existing.BasePower != DefaultPower
            ? Create(existing.BasePower)
            : Standard;
    }

    private static CombatantSkill Create(int power) => CombatantSkill.Create(
        Key, Name, "Guard", "Self", "Guard", manaCost: 0, chargeCost: 0, basePower: power,
        tags: ["visual:guard"], emotionalRegister: "Neutral");
}
