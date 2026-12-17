using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Tactical;

public sealed partial class TacticalEnemyTurnDriver
{
    private static EnemySkillPlan? ChoosePlateauAction(TacticalCombat combat, Combatant actor, Combatant prey,
        out IReadOnlyList<string> options)
    {
        var mobility = TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauMobilityBranch, 1);
        var breaker = TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauBreakerBranch, 1);
        var delay = TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauDelayBranch, 1);
        var living = combat.Allies.Where(unit => !unit.IsDefeated).ToArray();
        var ranked = living
            .OrderByDescending(unit => mobility && combat.RankOf(unit) != SideBattleRank.Front)
            .ThenByDescending(unit => breaker && unit.Guard > 0)
            .ThenByDescending(unit => breaker && TacticalCombat.IsPlateauExposed(unit))
            .ThenByDescending(unit => delay && unit.Skills.Any(skill => skill.EffectType is "Heal" or "RestoreVitality"))
            .ThenByDescending(unit => delay ? unit.EffectiveSpeed : 0)
            .ThenByDescending(unit => unit.Id == prey.Id)
            .ThenBy(unit => unit.CurrentVitality)
            .ThenBy(unit => combat.PositionOf(unit.Id.Value).Slot)
            .ThenBy(unit => unit.Id.Value)
            .ToArray();

        var skills = actor.Skills.Where(skill => actor.Mana >= skill.ManaCost && CanUseSkillUnderLaws(combat, actor, skill)
            && !string.Equals(skill.Key, combat.ForgottenSkillKey, StringComparison.OrdinalIgnoreCase)).ToArray();
        EnemySkillPlan? Plan(string key, IEnumerable<Combatant> targets)
        {
            var skill = skills.FirstOrDefault(skill => skill.Key == key);
            return skill is null ? null : targets.Select(target => BuildPlan(combat, actor, skill, target))
                .FirstOrDefault(candidate => candidate is not null);
        }

        var crowd = ranked.OrderByDescending(unit => living.Count(other => combat.RankOf(other) == combat.RankOf(unit)));
        var adjacent = ranked.OrderByDescending(unit => living.Any(other => other.Id != unit.Id
            && Math.Abs((int)combat.RankOf(other) - (int)combat.RankOf(unit)) == 1));
        var retreat = combat.RankOf(actor) == SideBattleRank.Front && !actor.IsImmobilized && actor.CurrentVitality * 5 <= actor.MaxVitality * 2
            ? Plan(TacticalCombat.PlateauStep, [actor]) : null;
        var revers = Plan(TacticalCombat.PlateauRevers, ranked.Where(unit => unit.Guard > 0));
        var renverse = Plan(TacticalCombat.PlateauRenverse, crowd);
        var grand = Plan(TacticalCombat.PlateauGrandService, adjacent);
        var service = Plan(TacticalCombat.PlateauService, ranked);
        var plans = new[]
        {
            retreat, revers, renverse is { Targets.Count: > 1 } ? renverse : null,
            grand, service, renverse is { Targets.Count: 1 } ? renverse : null
        }.OfType<EnemySkillPlan>().ToArray();
        if (plans.Length == 0)
        {
            var strike = TacticalBasicAttack.Descriptor;
            var fallback = CanUseSkillUnderLaws(combat, actor, strike)
                ? ranked.Select(unit => BuildPlan(combat, actor, strike, unit)).FirstOrDefault(plan => plan is not null)
                : null;
            options = fallback is null ? [] : [strike.DisplayName];
            return fallback;
        }

        options = plans.Select(plan => plan.Skill.DisplayName).Distinct(StringComparer.Ordinal).ToArray();
        return plans[0];
    }
}
