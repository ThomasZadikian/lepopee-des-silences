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

        var enemies = targets.Where(target => target.Side != actor.Side).ToArray();
        if (skill.Key == ThomasTalents.Alert)
        {
            var allies = battle.Allies.Where(unit => !unit.IsDefeated).ToArray();
            foreach (var ally in allies) ally.GainGuard(6);
            log.Add(CreateLog("GuardGranted", "Alerte tactique donne 6 points de garde aux alliés.", actor, skill, allies));
            foreach (var target in battle.Enemies.Where(enemy => !enemy.IsDefeated && ThomasTalents.Effect(enemy, ThomasTalents.Analyzed) is not null))
                ManeTalents.ApplyStatus(battle, target, actor, skill, ThomasTalents.AlertDebuff, "Alerte tactique",
                    StatusEffectKind.StatModifier, 10, 1);
            return;
        }

        if (skill.Key == ThomasTalents.Analyst)
        {
            var marked = ThomasTalents.Effect(first, ThomasTalents.Analyzed) is not null;
            var before = first.CurrentVitality + first.Guard;
            ResolveDamage(battle, actor, ThomasTalents.AnalystDamage(skill), targets, log, redirects,
                allowCounterGuard: false, out _);
            if (!actor.IsDefeated)
            {
                if (!marked && ThomasTalents.Has(actor, 3, 1) && actor.Mana < actor.MaxMana)
                {
                    var restored = Math.Min(actor.MaxMana - actor.Mana, 2);
                    actor.GainMana(restored);
                    log.Add(CreateLog("ManaRestored", $"Notes de terrain : {actor.DisplayName} récupère {restored} mana.", actor, skill, [actor]));
                }
                if (!marked && ThomasTalents.Has(actor, 3, 2))
                {
                    actor.GainGuard(4);
                    log.Add(CreateLog("GuardGranted", "Premier constat : Thomas gagne 4 garde.", actor, skill, [actor]));
                }
                if (!marked && ThomasTalents.Has(actor, 2, 5))
                {
                    var protectedAlly = battle.Allies.Where(unit => unit != actor && !unit.IsDefeated)
                        .OrderBy(unit => unit.Guard).ThenBy(unit => battle.PositionOf(unit.Id.Value).Slot).FirstOrDefault();
                    if (protectedAlly is not null)
                    {
                        protectedAlly.GainGuard(3);
                        log.Add(CreateLog("GuardGranted", $"Appui d’analyse : {protectedAlly.DisplayName} gagne 3 garde.",
                            actor, skill, [protectedAlly]));
                    }
                }
                if (marked && first.CurrentVitality + first.Guard < before && ThomasTalents.Has(actor, 3, 4))
                    ManeTalents.ApplyStatus(battle, actor, actor, skill, ThomasTalents.Tempo, "Temps d’avance",
                        StatusEffectKind.StatModifier, 15, 1, stat: CombatStat.Speed, baseStatPercent: true);
            }
        }
        else if (skill.Key == ThomasTalents.Synthesis)
        {
            var prepared = enemies.Where(target => ThomasTalents.Effect(target, ThomasTalents.Analyzed) is not null).ToArray();
            if (prepared.Length > 0)
                ResolveDamage(battle, actor, ThomasTalents.SynthesisDamage(skill), prepared, log, redirects,
                    allowCounterGuard: false, out _);
        }

        // Scanning is independent of the light damage: it reveals even if the damage is resisted,
        // missed, absorbed, or lethal. It is the selected specimen, not an intercepting shield.
        foreach (var target in enemies)
        {
            ThomasTalents.MarkAnalyzed(battle, actor, target, skill);
            log.Add(CreateLog(ThomasScanLog, $"{actor.DisplayName} analyse {target.DisplayName}.", actor, skill, [target]));
        }
    }
}
