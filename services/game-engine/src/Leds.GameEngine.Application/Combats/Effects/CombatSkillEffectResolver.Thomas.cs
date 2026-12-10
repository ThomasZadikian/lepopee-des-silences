using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    internal const string ThomasScanLog = "ThomasEnemyAnalyzed";

    private void ResolveThomasTechnique(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects)
    {
        if (!ThomasTalents.IsThomas(actor)) return;
        var first = targets.First();
        if (skill.Key == ThomasTalents.Analyst && first.Side == actor.Side)
        {
            if (first == actor || !ThomasTalents.Has(actor, 2, 1)) return;
            ManeTalents.ApplyStatus(battle, first, actor, skill, ThomasTalents.AllyProtection, "Analyse alliée",
                StatusEffectKind.StatModifier, 15, ThomasTalents.AnalysisProtectionTurns);
            return;
        }

        if (skill.Key == ThomasTalents.Link)
        {
            ThomasTalents.Bind(battle, actor, first, skill);
            return;
        }
        if (skill.Key == ThomasTalents.Alteration)
        {
            ThomasTalents.ApplyAlteration(battle, actor, first, skill);
            return;
        }

        if (skill.Key == ThomasTalents.Analyst)
            ResolveDamage(battle, actor, ThomasTalents.AnalystDamage(skill), targets, log, redirects,
                allowCounterGuard: false, out _);
        // Scanning is independent of the light damage: it reveals even if the damage is resisted,
        // missed, absorbed, or lethal. It is the selected specimen, not an intercepting shield.
        foreach (var target in targets.Where(target => target.Side != actor.Side))
        {
            ThomasTalents.MarkAnalyzed(battle, actor, target, skill);
            log.Add(CreateLog(ThomasScanLog, $"{actor.DisplayName} analyse {target.DisplayName}.", actor, skill, [target]));
        }
    }
}
