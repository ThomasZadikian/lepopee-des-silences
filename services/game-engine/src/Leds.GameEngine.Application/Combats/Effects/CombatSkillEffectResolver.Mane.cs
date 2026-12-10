using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EnemyTurns.Ai;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private void ResolveManeSkill(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log,
        List<AllyRedirectDto> redirects, List<TacticalCombatEventDto> events)
    {
        if (actor.Side != CombatantSide.Player)
            throw new DomainException("Cette technique est réservée à Mané.");
        switch (skill.Key)
        {
            case ManeTalents.Compassion:
                var center = targets.First();
                if (center.Side == actor.Side)
                    ResolveManeHealingCompassion(battle, actor, skill,
                        ManeTalents.ExpandTargets(battle, actor, skill, center) ?? targets, log);
                else
                    ResolveManeOffensiveCompassion(battle, actor, skill, center, log, redirects, events);
                break;
            case ManeTalents.Vengeance:
                ManeTalents.ApplyStatus(battle, actor, actor, skill, ManeTalents.VengeanceArmed, "Vengeance",
                    StatusEffectKind.StatModifier, ManeTalents.Has(skill, 1, 5) ? 2 : 1, ManeTalents.VengeanceTurns);
                log.Add(CreateLog("StatusApplied", "Vengeance réagit aux coups contre les alliés sous soin sur la durée.",
                    actor, skill, [actor]));
                break;
            case ManeTalents.Pity:
                ResolveManePity(battle, actor, skill, targets.Single(), log, redirects, events);
                break;
            case ManeTalents.BrotherlyLove:
                ResolveManeBrotherlyLove(battle, actor, skill, targets.Single(), log);
                break;
            case ManeTalents.Judgement:
                ResolveManeJudgement(battle, actor, skill, log, redirects, events);
                break;
        }
    }

    private static void ResolveManeHealingCompassion(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log)
    {
        var healSkill = ManeTalents.HealForm(skill, ManeTalents.CompassionHealingPercent(skill));
        foreach (var target in targets.Where(target => !target.IsDefeated))
        {
            var clock = battle.StatusClockFor(target.Id.Value);
            var alreadyRegenerating = target.StatusEffects.Any(effect =>
                effect is { Kind: StatusEffectKind.HealOverTime, IsPeriodic: true } && !effect.IsExpired(clock));
            if (!battle.HealingBlocked)
            {
                ResolveHeal(battle, actor, healSkill, [target], log);
                if (ManeTalents.Has(skill, 1, 2))
                    ApplyManeRegeneration(battle, actor, skill, target,
                        ManeTalents.Percent(CombatHealingMath.ForSkill(actor, healSkill, target), 50), log);
                if (ManeTalents.Has(skill, 1, 3) && alreadyRegenerating)
                    RestoreManeMana(actor, skill, target, 10, log);
            }

            if (ManeTalents.Has(skill, 3, 2))
            {
                ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.CompassionGuard, "Protection de Compassion",
                    StatusEffectKind.StatModifier, 5, 2, stat: CombatStat.IncomingDamageReductionPercent);
                TryGrantManeFocus(battle, target, actor, skill, log);
            }
            if (ManeTalents.Has(skill, 3, 3))
                RestoreManeMana(actor, skill, target, 2, log);
        }
    }

    private static void ApplyManeRegeneration(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant target, int total, List<CombatLogEntryDto> log)
    {
        const int turns = 5;
        const string remainderKey = ManeTalents.CompassionRegeneration + ".remainder";
        ManeTalents.RemoveRegeneration(target);
        if (total <= 0) return;

        if (total / turns > 0)
            ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.CompassionRegeneration, "Compassion",
                StatusEffectKind.HealOverTime, total / turns, turns);
        if (total % turns > 0)
            ManeTalents.ApplyStatus(battle, target, actor, skill, remainderKey, "Compassion",
                StatusEffectKind.HealOverTime, 1, total % turns);
        log.Add(CreateLog("StatusApplied", $"{target.DisplayName} récupère {total} PV sur les 5 prochains tours.",
            actor, skill, [target]));
    }

    private void ResolveManeOffensiveCompassion(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant center, List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects,
        List<TacticalCombatEventDto> events)
    {
        var candidates = ManeTalents.ExpandTargets(battle, actor, skill, center) ?? [center];
        var prior = battle.Enemies.ToDictionary(enemy => enemy.Id.Value, enemy => (enemy.CurrentVitality, enemy.Guard));
        var hits = ResolveDamage(battle, actor, ManeTalents.DamageForm(skill), [center], log, redirects, true, out _,
            damageMultiplier: ManeTalents.CompassionAttackMultiplier(skill), talentEvents: events);
        var struck = battle.Enemies.FirstOrDefault(enemy => hits.Contains(enemy.Id.Value));
        if (struck is null) return;

        var before = prior[struck.Id.Value];
        var directVitality = before.CurrentVitality - struck.CurrentVitality;
        var directGuard = before.Guard - struck.Guard;
        TryApplyCompassionBurn(battle, actor, skill, struck, directVitality, log);
        var splash = ManeTalents.Percent(directVitality + directGuard, 25);
        if (splash <= 0 || !ManeTalents.Has(skill, 2, 1)) return;
        foreach (var secondary in candidates.Where(candidate => candidate != center && candidate != struck && !candidate.IsDefeated))
        {
            var inflicted = ApplyManeFixedDamage(battle, actor, secondary, skill, splash, log);
            TryApplyCompassionBurn(battle, actor, skill, secondary, inflicted, log);
        }
    }

    private static void TryApplyCompassionBurn(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant target, int directVitality, List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || directVitality <= 0 || !ManeTalents.Has(skill, 2, 2)) return;
        var perTurn = Math.Max(1, ManeTalents.Percent(directVitality, 10));
        ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.CompassionBurn, "Compassion",
            StatusEffectKind.DamageOverTime, perTurn, ManeTalents.CompassionBurnTurns);
        log.Add(CreateLog("StatusApplied", $"{target.DisplayName} subit {perTurn} dégâts par tour pendant 3 tours.",
            actor, skill, [target]));
    }

    private void ResolveManePity(TacticalCombat battle, Combatant actor, CombatantSkill skill, Combatant target,
        List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects, List<TacticalCombatEventDto> events)
    {
        var hits = ResolveDamage(battle, actor, ManeTalents.DamageForm(skill), [target], log, redirects,
            allowCounterGuard: true, out _, talentEvents: events);
        if (!target.IsDefeated || actor.IsDefeated || !hits.Contains(target.Id.Value) || !ManeTalents.Has(skill, 2, 5)) return;
        RestoreManeMana(actor, skill, actor, 25, log);
        if (!battle.HealingBlocked)
            ResolveHeal(battle, actor, ManeTalents.HealForm(skill, 5), battle.Allies, log);
    }

    private static void ResolveManeBrotherlyLove(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant target, List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || target.Side != actor.Side) return;
        if (!battle.HealingBlocked)
            ResolveHeal(battle, actor, ManeTalents.HealForm(skill, 25), [target], log);
        ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.LoveGuard, "Amour fraternel",
            StatusEffectKind.StatModifier, 10, 2, stat: CombatStat.IncomingDamageReductionPercent);
        TryGrantManeFocus(battle, target, actor, skill, log);
    }

    private void ResolveManeJudgement(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects, List<TacticalCombatEventDto> events)
    {
        var allies = battle.Allies.Where(unit => !unit.IsDefeated).ToArray();
        if (!battle.HealingBlocked)
            ResolveHeal(battle, actor, ManeTalents.HealForm(skill, 25), allies, log);
        foreach (var ally in allies)
            RestoreManeMana(actor, skill, ally, 25, log);
        var enemies = battle.Enemies.Where(enemy => !enemy.IsDefeated).ToArray();
        if (enemies.Length > 0)
            ResolveDamage(battle, actor, ManeTalents.DamageForm(skill), enemies, log, redirects,
                allowCounterGuard: true, out _, talentEvents: events);
    }

    private static void TryGrantManeFocus(TacticalCombat battle, Combatant target, Combatant actor,
        CombatantSkill skill, List<CombatLogEntryDto> log)
    {
        if (!ManeTalents.Has(skill, 3, 5)
            || ManeTalents.Effect(target, ManeTalents.CompassionGuard) is null
            || ManeTalents.Effect(target, ManeTalents.LoveGuard) is null) return;
        ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.JoinedFocus, "Compassion et Amour fraternel",
            StatusEffectKind.StatModifier, 25, 3, stat: CombatStat.Focus, baseStatPercent: true);
        log.Add(CreateLog("StatusApplied", $"{target.DisplayName} gagne 25 % de focus pendant 3 tours.",
            actor, skill, [target]));
    }

    private static void ManeReactWithVengeance(TacticalCombat battle, Combatant attacker, Combatant ally,
        CombatantSkill triggeringSkill, int vitalityDamage, int guard, List<CombatLogEntryDto> log,
        List<TacticalCombatEventDto>? events)
    {
        if (attacker.Side != CombatantSide.Enemy || ally.Side != CombatantSide.Player || attacker.IsDefeated
            || vitalityDamage + guard <= 0 || battle.HealingBlocked) return;
        var caster = battle.Allies.FirstOrDefault(unit => !unit.IsDefeated
            && ManeTalents.Effect(unit, ManeTalents.VengeanceArmed) is not null);
        if (caster is null) return;
        var clock = battle.StatusClockFor(ally.Id.Value);
        var amount = ally.StatusEffects.Where(effect => effect.Kind == StatusEffectKind.HealOverTime
                && effect.IsPeriodic && effect.NextTickAtTick <= effect.ExpiresAtTick && !effect.IsExpired(clock))
            .Sum(effect => effect.PeekPerTickAmount(ally.MaxVitality));
        if (amount <= 0) return;

        var vengeance = caster.Skills.FirstOrDefault(known => known.Key == ManeTalents.Vengeance);
        if (vengeance is null) return;
        ApplyManeFixedDamage(battle, caster, attacker, vengeance, amount, log);
        if (!attacker.IsDefeated && ManeTalents.Effect(caster, ManeTalents.VengeanceArmed)?.Magnitude == 2)
            ManeTalents.ApplyStatus(battle, attacker, caster, vengeance, ManeTalents.VengeanceWound, "Blessure de Vengeance",
                StatusEffectKind.DamageOverTime, 1, 5, percentOfMax: true);
    }

    private static int ApplyManeFixedDamage(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill,
        int amount, List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || amount <= 0) return 0;
        var before = target.CurrentVitality;
        var guardBefore = target.Guard;
        target.ApplyDamage(amount);
        target.RecordLastAttacker(actor.Id.Value);
        target.RecordDamageTaken(amount);
        var hp = before - target.CurrentVitality;
        if (actor.Side == CombatantSide.Player)
            actor.AccrueThreat(hp * ThreatTuning.ThreatPerVitalityDamage
                + (guardBefore - target.Guard) * ThreatTuning.ThreatPerGuardAbsorbed);
        log.Add(CreateLog("DamageApplied", $"{skill.DisplayName} inflige {amount} dégâts à {target.DisplayName}.",
            actor, skill, [target]));
        if (target.IsDefeated)
        {
            battle.RegisterCombatantDefeated();
            battle.OnCombatantDefeated(target.Id.Value);
            log.Add(CreateLog("TargetDefeated", $"{target.DisplayName} est K.-O.", actor, skill, [target]));
        }
        return hp;
    }

    private static void RestoreManeMana(Combatant caster, CombatantSkill skill, Combatant target, int percent,
        List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || target.MaxMana == int.MaxValue) return;
        var amount = Math.Min(target.MaxMana - target.Mana, ManeTalents.Percent(target.MaxMana, percent));
        if (amount <= 0) return;
        target.GainMana(amount);
        log.Add(CreateLog("ManaRestored", $"{target.DisplayName} récupère {amount} mana.", caster, skill, [target]));
    }
}
