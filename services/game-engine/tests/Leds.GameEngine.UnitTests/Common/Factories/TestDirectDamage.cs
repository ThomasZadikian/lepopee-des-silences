using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.UnitTests.Common.Factories;

/// <summary>Expected neutral, unmodified direct hit at the fixture's deterministic variation.</summary>
internal static class TestDirectDamage
{
    internal static int Neutral(TacticalCombat battle, Combatant actor, Combatant defender, CombatantSkill skill)
    {
        var magic = skill.Category == "Magic";
        return Neutral(battle, actor, defender, skill.Key, skill.BasePower, magic);
    }

    internal static int Neutral(TacticalCombat battle, Combatant actor, Combatant defender, string skillKey, int power, bool magic = false)
    {
        var seed = $"variation|{battle.Id.Value:N}|{battle.TurnNumber}|{actor.Id.Value:N}|{defender.Id.Value:N}|{skillKey}";
        var roll = DeterministicCombatRoll.UnitInterval(seed);
        return TacticalDamageFormula.CalculateBaseDamage(power,
            magic ? actor.EffectiveMagicAttack : actor.EffectiveAttackPower,
            magic ? defender.EffectiveMagicDefense : defender.EffectiveDefense, roll);
    }

    internal static int Scale(int raw, double multiplier)
        => (int)Math.Round(raw * multiplier, MidpointRounding.AwayFromZero);
}
