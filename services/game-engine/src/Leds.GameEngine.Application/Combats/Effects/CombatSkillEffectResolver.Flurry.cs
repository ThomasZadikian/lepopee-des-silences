using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private CombatSkillEffectResolution ResolvePorteurFlurry(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target)
    {
        var fighters = combat.Allies.Concat(combat.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: combat);
        var payment = ConsumeResources(combat, actor, skill);
        if (payment.IsLethal)
            skill = skill.WithPowerMultiplier(1.5);

        var log = new List<CombatLogEntryDto>();
        var events = new List<TacticalCombatEventDto>(TacticalCombat.FlurryHitCount);
        for (var hit = 1; hit <= TacticalCombat.FlurryHitCount && !target.IsDefeated && !actor.IsDefeated; hit++)
        {
            var hitLog = new List<CombatLogEntryDto>();
            var beforeTarget = target.CurrentVitality + target.Guard;
            ResolveDamage(combat, actor, skill, [target], hitLog, [], allowCounterGuard: false, out _,
                damageMultiplier: TacticalCombat.FlurryDamageFraction, strikeIndex: hit,
                heroicFlurryFinisher: hit == TacticalCombat.FlurryHitCount
                    && combat.HasHeroicBranchMastery(actor, CounterGuardTalents.Flurry));

            var finalHit = hit == TacticalCombat.FlurryHitCount || target.IsDefeated || actor.IsDefeated;
            if (finalHit && payment.IsLethal && !actor.IsDefeated)
            {
                actor.ApplyVitalityDamage(actor.CurrentVitality);
                hitLog.Add(CreateLog("LethalManaSacrifice",
                    $"{actor.DisplayName} sacrifices all remaining Vitality to complete {skill.DisplayName}.",
                    actor, skill, [actor]));
            }
            if (!actor.IsDefeated && target.CurrentVitality + target.Guard < beforeTarget)
            {
                combat.ApplyFlurryMomentum(actor);
                hitLog.Add(CreateLog("StatusApplied", $"{actor.DisplayName} devient Déchaîné.", actor, skill, [actor]));
            }

            var impacts = TacticalImpactRecorder.Diff(before, fighters, hitLog, combat);
            events.Add(TacticalCombatEventDto.Skill(actor.Id.Value, actor.DisplayName, skill.Key, skill.DisplayName,
                target.Id.Value, impacts, visual: TacticalActionVisual.ForSkill(skill)) with
                {
                    HeroicCues = TacticalImpactRecorder.HeroicCues(hitLog, "HeroicFlurry"),
                    HallSconcesExtinguishedBy = HallSconcesExtinguishedBy(hitLog),
                });
            log.AddRange(hitLog);
            if (!finalHit)
                before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: combat);
        }

        return new(log, PrimaryEvents: events);
    }

    private static TacticalTargetPreviewDto PreviewPorteurFlurry(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target)
    {
        var attackType = ResolveSkillAttackType(PreviewTypeProfile, combat, actor, skill);
        var defender = PreviewTypeProfile.Resolve(target, combat.EmotionalAffinityMatrix);
        var power = ResolveDamagePower(combat, actor, target, skill);
        var outcome = DamageCalculator.Calculate(power, attackType, defender, critChance: 0, critRoll: 1, minimumDamage: 0);
        outcome = ApplyEquipmentDamageReduction(outcome, target, attackType);
        var health = target.CurrentVitality;
        var guard = target.Guard;
        var couldReflect = CanReflectFirstMeleeHit(combat, actor, target)
            && !combat.HasConsumedEquipmentTrigger(target.Id.Value, FirstMeleeReflectionTrigger);
        var multiplier = TacticalCombat.FlurryDamageFraction * combat.CounterGuardDamageMultiplier(target)
            * LeapingStrikeDamageMultiplier(combat, actor, skill, target, allowLeapingStrike: false)
            * FrenzyOutgoingDamageMultiplier(combat, actor);
        var stacks = actor.StatusEffects.FirstOrDefault(effect => effect.Key == TacticalCombat.FlurryEffectKey)?.Stacks ?? 0;
        var elan = combat.CounterGuardResolveMultiplier(actor);
        bool hasBlessing=target.HasPriestessBlessing;
        for (var hit = 0; hit < TacticalCombat.FlurryHitCount && health > 0; hit++)
        {
            var situational = ApplyLowVitalityAmplification(combat, target, outcome, predictedVitality: health);
            var hitMultiplier = multiplier * (1m + stacks * TacticalCombat.FlurryStackPercent / 100m);
            var amount = ScaleDamage(situational.FinalAmount, hitMultiplier);
            if (amount > 0 && couldReflect)
            {
                couldReflect = false;
                continue;
            }

            if (amount > 0 && outcome.Effectiveness != DamageEffectiveness.Immune)
            {
                amount = ScaleDamage(situational.FinalAmount, hitMultiplier * elan);
                elan = 1m;
                stacks = Math.Min(5, stacks + 1);
            }
            if(hasBlessing&&amount>0){amount=amount/2+amount%2;hasBlessing=false;}
            var absorbed = Math.Min(guard, amount);
            guard -= absorbed;
            if (hit == TacticalCombat.FlurryHitCount - 1 && amount > 0
                && outcome.Effectiveness != DamageEffectiveness.Immune
                && combat.HasHeroicBranchMastery(actor, CounterGuardTalents.Flurry))
                guard = Math.Max(0, guard - 5);
            health = Math.Max(0, health - (amount - absorbed));
        }

        return new(target.Id.Value, "Damage", target.CurrentVitality - health,
            outcome.Effectiveness == DamageEffectiveness.Neutral ? null : outcome.Effectiveness.ToString(),
            target.Guard - guard);
    }
}
