using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EnemyTurns.Ai;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Application.Runs.TacticalCombat;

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
            case HizumiLightTalents.Prayer:
            case ManeTalents.Compassion:
                var center = targets.First();
                if (center.Side == actor.Side)
                    ResolveManeHealingCompassion(battle, actor, skill, center,
                        ManeTalents.ExpandTargets(battle, actor, skill, center) ?? targets, log);
                else if(skill.Key==HizumiLightTalents.Prayer&&CombatBlindness.Consume(actor))
                    log.Add(CreateLog("AttackMissed",$"{actor.DisplayName} rate Prière contre {center.DisplayName} (Aveuglement).",actor,skill,[center]));
                else
                    ResolveManeOffensiveCompassion(battle, actor, skill, center, log, redirects, events);
                break;
            case HizumiWaterTalents.Shield:
                GrantHizumiGuard(battle,actor,skill,targets,log);
                break;
            case HizumiWaterTalents.Serenity:
                HizumiWaterTalents.Concentrate(battle,actor,skill);
                log.Add(CreateLog("StatusApplied","Hizumi bénéficie de Concentré.",actor,skill,[actor]));
                break;
            case HizumiWaterTalents.Wave:
                GrantHizumiGuard(battle,actor,skill,battle.Allies,log);
                if(!CombatBlindness.Consume(actor))
                    ResolveDamage(battle,actor,HizumiWaterTalents.WaveDamage(skill),targets,log,redirects,false,out _,talentEvents:events);
                else foreach(var foe in targets)
                    log.Add(CreateLog("AttackMissed",$"{actor.DisplayName} rate Vague contre {foe.DisplayName}.",actor,skill,[foe]));
                break;
            case HizumiLightTalents.Halo:
                if(!battle.HealingBlocked)ResolveHeal(battle,actor,HizumiLightTalents.HealForm(skill),targets,log);
                if(HizumiLightTalents.Has(skill,5))
                {
                    var enemies=battle.Enemies.Where(t=>!t.IsDefeated).ToArray();
                    if(enemies.Length>0&&!CombatBlindness.Consume(actor))
                        ResolveDamage(battle,actor,HizumiLightTalents.DawnForm(skill),enemies,log,redirects,false,out _,talentEvents:events);
                    else foreach(var foe in enemies)
                        log.Add(CreateLog("AttackMissed",$"{actor.DisplayName} rate Lumière de l’aube contre {foe.DisplayName}.",actor,skill,[foe]));
                }
                break;
            case ManeTalents.Vengeance:
                ManeTalents.ApplyStatus(battle, actor, actor, skill, ManeTalents.VengeanceArmed, "Vengeance",
                    StatusEffectKind.StatModifier, 1, ManeTalents.VengeanceTurns);
                log.Add(CreateLog("StatusApplied", "Vengeance réagit au premier coup direct qui retire des PV à un allié.",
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

    private static void GrantHizumiGuard(TacticalCombat battle,Combatant actor,CombatantSkill skill,
        IEnumerable<Combatant> recipients,List<CombatLogEntryDto> log)
    {
        foreach(var target in recipients.Where(t=>t.Side==actor.Side&&!t.IsDefeated))
        {
            int amount=CombatHealingMath.ForSkill(actor,HizumiWaterTalents.GuardForm(skill),target,battle.UsesCampaignBalance);
            if(amount<=0)continue;
            HizumiWaterTalents.GrantWard(target,actor,amount,skill.DisplayName);
            actor.AccrueThreat(amount*ThreatTuning.ThreatPerGuardGranted);
            log.Add(CreateLog("GuardGranted",$"{target.DisplayName} gagne {amount} garde.",actor,skill,[target]));
        }
    }

    // Consume on the real damage boundary, then return after all recipients have
    // been resolved. Reflected damage deliberately does not invoke this helper again.
    internal static void ResolveHizumiReflection(TacticalCombat battle,Combatant attacker,Combatant holder,int consumed,
        List<CombatLogEntryDto> log)
    {
        if(consumed<=0||attacker.Side==holder.Side||attacker.IsDefeated)return;
        var caster=battle.Allies.FirstOrDefault(a=>HizumiWaterTalents.Has(a,2));
        if(caster is null||holder.Side!=caster.Side)return;
        int amount=HizumiWaterTalents.ReflectedDamage(consumed);
        if(amount<=0)return;
        int before=attacker.CurrentVitality+attacker.Guard;
        attacker.ApplyDamage(amount,physical:false);
        int actual=before-attacker.CurrentVitality-attacker.Guard;
        if(actual<=0)return;
        attacker.RecordLastAttacker(caster.Id.Value);
        attacker.RecordDamageTaken(actual);
        if(attacker.IsDefeated){battle.RegisterCombatantDefeated();battle.OnCombatantDefeated(attacker.Id.Value);}
        log.Add(new CombatLogEntryDto(DateTime.UtcNow,"HizumiGuardReflection",$"Reflet : {attacker.DisplayName} subit {actual} dégâts.",
            caster.Id.Value,"reaction.hizumi.water-reflect",[holder.Id.Value,attacker.Id.Value])
            with {Reflection=new("water",holder.Id.Value,attacker.Id.Value,Returned:true)});
    }

    private static void ResolveManeHealingCompassion(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant center, IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log)
    {
        if(skill.Key==HizumiLightTalents.Prayer&&HizumiLightTalents.Has(skill,1))
        {
            // Same polarity and exclusions as Apaisement, but remove exactly one charge.
            var negative=CombatArts.NegativeStatus(center,e=>e.Kind is StatusEffectKind.Stun or StatusEffectKind.Silence or StatusEffectKind.Blind)
                ??CombatArts.NegativeStatus(center,e=>e.Kind==StatusEffectKind.DamageOverTime)
                ??CombatArts.NegativeStatus(center,e=>CombatArtActions.IsNegative(center,battle,e));
            if(negative!=null&&center.DispelOneStatusStack(e=>e.Key==negative.Key))
                log.Add(CreateLog("StatusDispelled",$"{center.DisplayName} perd une charge de {negative.DisplayName}.",actor,skill,[center]));
        }
        if (battle.HealingBlocked) return;
        var healSkill = skill.Key==HizumiLightTalents.Prayer&&!ManeTalents.Has(skill,3,1)
            ? HizumiLightTalents.HealForm(skill):ManeTalents.HealForm(skill, ManeTalents.CompassionHealingPercent(skill));
        if(skill.Key==HizumiLightTalents.Prayer&&HizumiLightTalents.Has(skill,4)&&!center.IsDefeated)
        {
            ApplyStatusEffectSpec(battle,skill,CampaignStatusCatalog.Recovery,center,actor);
            log.Add(CreateLog("StatusApplied",$"{center.DisplayName} bénéficie de Récupération.",actor,skill,[center]));
        }
        foreach (var target in targets.Where(target => !target.IsDefeated))
        {
            var lowVitality = (long)target.CurrentVitality * 100 < (long)target.MaxVitality * 35;
            var before = target.CurrentVitality;
            ResolveHeal(battle, actor, healSkill, [target], log);
            var primary = target == center;
            if (primary && ManeTalents.Has(skill, 1, 2))
                ApplyManeRegeneration(battle, actor, skill, target,
                    ManeTalents.Percent(CombatHealingMath.ForSkill(actor, healSkill, target,battle.UsesCampaignBalance), 50), log);
            if (target.CurrentVitality <= before) continue;

            if (ManeTalents.Has(skill, 3, 2))
                ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.CompassionGuard, "Protection de Compassion",
                    StatusEffectKind.StatModifier, 5, 2, stat: CombatStat.IncomingDamageReductionPercent);

            if (!primary) continue;
            if (ManeTalents.Has(skill, 1, 3) && target != actor && (long)target.Mana * 2 < target.MaxMana)
                RestoreManeMana(actor, skill, target, ManeTalents.Percent(target.MaxMana, 10), log);
            if (ManeTalents.Has(skill, 3, 3) && lowVitality)
            {
                if(HizumiWaterTalents.Has(actor,2))HizumiWaterTalents.GrantWard(target,actor,5,skill.DisplayName);
                else target.GainGuard(5);
                log.Add(CreateLog("GuardGranted", $"Sursis : {target.DisplayName} gagne 5 garde.", actor, skill, [target]));
            }
            if (ManeTalents.Has(skill, 1, 5))
                ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.Soothing, "Apaisement",
                    StatusEffectKind.StatModifier, 25, 2);
            if (ManeTalents.Has(skill, 3, 5))
                ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.JoinedFocus, "Confiance",
                    StatusEffectKind.StatModifier, 25, 2, stat: CombatStat.Focus, baseStatPercent: true);
        }
    }

    private static void ApplyManeRegeneration(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant target, int total, List<CombatLogEntryDto> log)
    {
        const int turns = 5;
        if (total <= 0) return;

        // One status with an exact integer distribution per application, sharing
        // the first cast's expiry. The remainder is +1 on its first few ticks,
        // never a second independently refreshed status.
        ManeTalents.ApplyStatus(battle, target, actor, skill, ManeTalents.CompassionRegeneration, "Compassion",
            StatusEffectKind.HealOverTime, total / turns, turns, extraFlatHealingTicks: total % turns);
        var active = ManeTalents.Effect(target, ManeTalents.CompassionRegeneration)!;
        var remaining = (active.ExpiresAtTick - battle.StatusClockFor(target.Id.Value)) / CombatTime.TicksPerTurn;
        log.Add(CreateLog("StatusApplied", $"Compassion : {active.Stacks} application(s), prochain soin {active.PeekPerTickAmount(target.MaxVitality)} PV, {remaining} tour(s).",
            actor, skill, [target]));
    }

    private void ResolveManeOffensiveCompassion(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant center, List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects,
        List<TacticalCombatEventDto> events)
    {
        var candidates = ManeTalents.ExpandTargets(battle, actor, skill, center) ?? [center];
        var prior = battle.Enemies.ToDictionary(enemy => enemy.Id.Value, enemy => (enemy.CurrentVitality, enemy.Guard));
        var hits = ResolveDamage(battle, actor, ManeTalents.DamageForm(skill), [center], log, redirects, true, out _,
            damageMultiplier: IntrinsicSkillDamageMultiplier(battle, actor, skill), talentEvents: events);
        var struck = battle.Enemies.FirstOrDefault(enemy => hits.Contains(enemy.Id.Value));
        if (struck is null) return;

        var before = prior[struck.Id.Value];
        var directVitality = before.CurrentVitality - struck.CurrentVitality;
        var directGuard = before.Guard - struck.Guard;
        TryApplyCompassionBurn(battle, actor, skill, struck, directVitality, log);
        if(!struck.IsDefeated&&HizumiLightTalents.Burns(skill,DeterministicCombatRoll.UnitInterval("hizumi-burn|"+BuildHitSeed(battle,actor,struck,skill))))
        {
            ApplyStatusEffectSpec(battle,skill,CampaignStatusCatalog.Burning,struck,actor);
            log.Add(CreateLog("StatusApplied",$"{struck.DisplayName} subit Embrasement.",actor,skill,[struck]));
        }
        var defeated = directVitality > 0 && struck.IsDefeated;
        var splash = ManeTalents.Percent(directVitality + directGuard, 25);
        if (splash > 0 && ManeTalents.Has(skill, 2, 1))
        {
            foreach (var secondary in candidates.Where(candidate => candidate != center && candidate != struck && !candidate.IsDefeated))
            {
                var inflicted = ApplyManeFixedDamage(battle, actor, secondary, skill, splash, log);
                TryApplyCompassionBurn(battle, actor, skill, secondary, inflicted, log);
                defeated |= inflicted > 0 && secondary.IsDefeated;
            }
        }

        if (defeated && !actor.IsDefeated && !battle.HealingBlocked && ManeTalents.Has(skill, 2, 5))
        {
            var weakest = battle.Allies.Where(ally => !ally.IsDefeated)
                .OrderBy(ally => (decimal)ally.CurrentVitality / ally.MaxVitality)
                .ThenBy(ally => battle.PositionOf(ally.Id.Value).Slot).FirstOrDefault();
            if (weakest is not null)
                ResolveHeal(battle, actor, ManeTalents.HealForm(skill, 5), [weakest], log);
        }
    }

    private static void TryApplyCompassionBurn(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        Combatant target, int directVitality, List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || directVitality <= 0 || !ManeTalents.Has(skill, 2, 2)) return;
        var perTurn = ManeTalents.Percent(directVitality, 10);
        if (perTurn == 0) return;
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
        if (!target.IsDefeated || actor.IsDefeated || !hits.Contains(target.Id.Value)) return;
        RestoreManeMana(actor, skill, actor, 10, log);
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
    }

    private void ResolveManeJudgement(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects, List<TacticalCombatEventDto> events)
    {
        var allies = battle.Allies.Where(unit => !unit.IsDefeated).ToArray();
        if (!battle.HealingBlocked)
            ResolveHeal(battle, actor, ManeTalents.HealForm(skill, 25), allies, log);
        foreach (var ally in allies)
            RestoreManeMana(actor, skill, ally, ManeTalents.Percent(ally.MaxMana, 25), log);
        var enemies = battle.Enemies.Where(enemy => !enemy.IsDefeated).ToArray();
        if (enemies.Length > 0)
            ResolveDamage(battle, actor, ManeTalents.DamageForm(skill), enemies, log, redirects,
                allowCounterGuard: true, out _, talentEvents: events);
    }

    private static void ManeReactWithVengeance(TacticalCombat battle, Combatant attacker, Combatant ally,
        List<CombatLogEntryDto> log)
    {
        if (attacker.Side != CombatantSide.Enemy || ally.Side != CombatantSide.Player || attacker.IsDefeated)
            return;
        var caster = battle.Allies.FirstOrDefault(unit => !unit.IsDefeated
            && ManeTalents.Effect(unit, ManeTalents.VengeanceArmed) is not null
            && ManeTalents.Effect(unit, ManeTalents.VengeanceSpent) is null);
        var vengeance = caster?.Skills.FirstOrDefault(known => known.Key == ManeTalents.Vengeance);
        if (caster is null || vengeance is null) return;

        var clock = battle.StatusClockFor(ally.Id.Value);
        var nextActivation = clock + CombatTime.TicksPerTurn;
        var nextHealing = battle.HealingBlocked ? 0 : ally.StatusEffects.Where(effect => effect.Kind == StatusEffectKind.HealOverTime
                && effect.IsPeriodic && effect.NextTickAtTick <= nextActivation
                && effect.NextTickAtTick <= effect.ExpiresAtTick && !effect.IsExpired(clock))
            .Sum(effect => effect.PeekPerTickAmount(ally.MaxVitality));
        var amount = Math.Max(ManeTalents.Percent(ally.MaxVitality, 3), nextHealing);
        caster.ApplyStatusEffect(CombatStatusEffect.Create(ManeTalents.VengeanceSpent, "Vengeance utilisée",
            StatusEffectKind.StatModifier, battle.StatusClockFor(caster.Id.Value), CombatTime.TicksPerTurn));
        if (amount <= 0) return;
        log.Add(CreateLog("ManeVengeanceReaction", $"Vengeance riposte contre {attacker.DisplayName}.",
            caster, vengeance, [attacker]));
        ApplyManeFixedDamage(battle, caster, attacker, vengeance, amount, log);
    }

    private static int ApplyManeFixedDamage(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill,
        int amount, List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || amount <= 0) return 0;
        var before = target.CurrentVitality;
        var guardBefore = target.Guard;
        target.ApplyDamage(amount,physical:skill.Category=="Physical");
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

    private static void RestoreManeMana(Combatant caster, CombatantSkill skill, Combatant target, int mana,
        List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || target.MaxMana == int.MaxValue) return;
        var amount = Math.Min(target.MaxMana - target.Mana, mana);
        if (amount <= 0) return;
        target.GainMana(amount);
        log.Add(CreateLog("ManaRestored", $"{target.DisplayName} récupère {amount} mana.", caster, skill, [target]));
    }
}
