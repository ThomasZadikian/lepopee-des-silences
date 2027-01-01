using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.PalaceLaws;

/// <summary>The mirror reproduces the offensive action, not the class or its progression.</summary>
public static class PalaceMirrorRules
{
    public static CombatantSkill? OffensiveCopy(
        CombatantSkill skill, Combatant actor, IReadOnlyCollection<Combatant> targets)
    {
        if (TacticalBasicAttack.Is(skill) || TacticalBasicGuard.Is(skill))
            return null;

        var hasHostileTarget = targets.Any(target => target.Side != actor.Side);
        var template = skill.Key switch
        {
            ThomasTalents.Analyst when hasHostileTarget => ThomasTalents.AnalystDamage(skill),
            ManeTalents.Compassion or HizumiLightTalents.Prayer when hasHostileTarget => ManeTalents.DamageForm(skill),
            ManeTalents.Pity or ManeTalents.Judgement => ManeTalents.DamageForm(skill),
            // These have their own rules beyond one direct damaging action.
            TacticalCombat.FlurrySkillKey or TacticalCombat.RankWideLeapSkillKey => null,
            _ when hasHostileTarget && skill.EffectType == "Damage" => skill,
            _ => null,
        };
        return template?.WithoutResourceCosts();
    }
}
