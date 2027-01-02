using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static DamageOutcome BasicAttackOutcome(Combatant actor,Combatant target,double critChance,double critRoll,bool campaignBalance)
    {
        var damage=TacticalBasicAttack.DamageAgainst(actor,target,campaignBalance);
        bool critical=damage>0&&critChance>0&&critRoll<critChance;
        return new(critical?CriticalHitCalibration.TacticalAmount(damage):damage,
            damage,DamageEffectiveness.Neutral,1,critical);
    }

    private static decimal BasicIncomingProtection(TacticalCombat battle, Combatant target)
    {
        var mitigation = battle.IsRearProtected(target) ? .90m : 1m;
        if (target.HasLastBastion)
            mitigation *= 1m - Combatant.LastBastionDamageReductionPercent / 100m;
        if (target == battle.CounterGuardPorteur)
        {
            if (target.StatusEffects.Any(effect => effect.Key == TacticalCombat.CounterGuardElanEffectKey))
                mitigation *= .95m;
            if (target.StatusEffects.FirstOrDefault(effect => effect.Key == TacticalCombat.SteadfastGuardKey) is { } shield)
                mitigation *= 1m - shield.Magnitude / 100m;
        }
        return mitigation * (1m - (TacticalCombat.WatcherStatus(target, TacticalCombat.WatcherGrace)?.Magnitude ?? 0) / 100m);
    }

    private static decimal BasicAttackProtectionMultiplier(TacticalCombat battle, Combatant actor, Combatant target,
        CombatantSkill skill, bool focused, bool sharing, bool bossRedirect)
        => (focused ? .95m : 1m)
            * (sharing ? 1m : BasicIncomingProtection(battle, target))
            * (SideBattleTargeting.IsLeapingStrike(battle, actor, skill, target) ? .75m : 1m)
            * (bossRedirect ? 1.5m : 1m)
            * TacticalCombat.SentinelDamageMultiplier(actor, target, skill);

    private static TacticalTargetPreviewDto PreviewBasicAttack(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target)
    {
        var sharing = combat.SharedProtectionFor(actor, target, skill) is not null;
        var amount = ScaleDamage(TacticalBasicAttack.DamageAgainst(actor,target,combat.UsesCampaignBalance),
            BasicAttackProtectionMultiplier(combat, actor, target, skill, focused: false, sharing, bossRedirect: false)
            * combat.ButlerDamageMultiplier(actor, target)
            * ThomasTalents.DirectMultiplier(actor, target, DamageEffectiveness.Neutral)
            * ThomasTalents.OutgoingMultiplier(combat, actor, target, skill) * SatyrTalents.OutgoingMultiplier(actor,target)
            * ManeTalents.DirectDamageMultiplier(actor, target) * MinaCombatKit.IncomingDamageMultiplier(target)
            * MinaCombatKit.OutgoingDamageMultiplier(actor,skill)*MinaWindTalents.DeepWounds(actor,target) * combat.CounterGuardResolveMultiplier(actor));
        if (MinaCombatKit.Find(target, MinaCombatKit.GoldGuard) is not null)
            amount = 0;
        if (sharing)
            amount = ScaleDamage(amount, .75m);
        if (amount > 0 && CanReflectFirstMeleeHit(combat, actor, target)
            && !combat.HasConsumedEquipmentTrigger(target.Id.Value, FirstMeleeReflectionTrigger))
            amount = 0;
        if (combat.WatcherProtector(target) is { } watcher)
            amount -= combat.WatcherSharedAmount(watcher, Math.Min(target.CurrentVitality, Math.Max(0, amount - target.Guard)));
        amount=target.PreviewIncomingProtectionDamage(amount);
        var absorbed = Math.Min(target.Guard, amount);
        return new(target.Id.Value, "Damage", Math.Min(target.CurrentVitality, amount - absorbed),
            GuardAbsorbed: absorbed, IsLeapingStrike: SideBattleTargeting.IsLeapingStrike(combat, actor, skill, target));
    }
}
