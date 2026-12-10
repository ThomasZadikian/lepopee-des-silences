using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.Common.Factories;

/// <summary>Expected neutral, unmodified direct hit before criticals and other situational effects.</summary>
internal static class TestDirectDamage
{
    internal static int Neutral(TacticalCombat battle, Combatant actor, Combatant defender, CombatantSkill skill)
    {
        var magic = skill.Category == "Magic";
        return Neutral(battle, actor, defender, skill.Key, skill.BasePower, magic);
    }

    internal static int Neutral(TacticalCombat _, Combatant actor, Combatant defender, string __, int power, bool magic = false)
    {
        return TacticalDamageFormula.CalculateBaseDamage(power,
            magic ? actor.EffectiveMagicAttack : actor.EffectiveAttackPower,
            magic ? defender.EffectiveMagicDefense : defender.EffectiveDefense);
    }

    internal static int Scale(int raw, double multiplier)
        => (int)Math.Round(raw * multiplier, MidpointRounding.AwayFromZero);
}
