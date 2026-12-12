using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string LastBastionSkillKey = "skill.porteur.dernier-rempart";
    public const string LastBastionName = "Dernier rempart";

    public static CombatantSkill CreateLastBastionSkill() =>
        CombatantSkill.Create(LastBastionSkillKey, LastBastionName, "Buff", "Self", "LastBastion",
            manaCost: 0, chargeCost: 0, basePower: 0, tags: ["visual:guard"], emotionalRegister: "Neutral");

    public void ApplyLastBastion(Combatant actor)
    {
        if (actor != CounterGuardPorteur || actor.IsDefeated || Status != CombatStatus.Active
            || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.LastBastion))
            throw new DomainException("Seul le Porteur doté du talent Dernier rempart peut l’utiliser.");

        if (!actor.HasLastBastion)
            _usedOnceSkillKeys.Remove(EquipmentTriggerKey(actor.Id.Value, HeroicBastionAnchorUse));
        actor.ApplyLastBastionStatus(CombatStatusEffect.Create(
            Combatant.LastBastionStatusKey, LastBastionName, StatusEffectKind.StatModifier,
            StatusClockFor(actor.Id.Value), 5 * CombatTime.TicksPerTurn + 1,
            magnitude: Combatant.LastBastionDamageReductionPercent, stat: CombatStat.IncomingDamageReductionPercent,
            sourceCombatantId: actor.Id.Value, sourceActionName: LastBastionName, sourceCasterName: actor.DisplayName));
    }

    private void ExpireLastBastion(Combatant actor)
    {
        var clock = StatusClockFor(actor.Id.Value);
        var effect = actor.StatusEffects.FirstOrDefault(e => e.Key == Combatant.LastBastionStatusKey);
        if (effect is null || clock < effect.ExpiresAtTick - 1)
            return;

        var statusesBefore = NonVitalityStatusSnapshot.Capture(actor, clock);
        var maxBefore = actor.MaxVitality;
        var hpBefore = actor.CurrentVitality;
        actor.RemoveStatusEffect(Combatant.LastBastionStatusKey);
        _activationStatusTicks.Add(new ActivationTicks(actor.Id.Value, actor.DisplayName, [],
            NonVitalityEffectsAfter: NonVitalityStatusSnapshot.Capture(actor, clock),
            NonVitalityEffectsBefore: statusesBefore,
            MaxVitalityBefore: maxBefore, MaxVitalityAfter: actor.MaxVitality,
            VitalityCapacityDelta: hpBefore - actor.CurrentVitality));
    }
}
