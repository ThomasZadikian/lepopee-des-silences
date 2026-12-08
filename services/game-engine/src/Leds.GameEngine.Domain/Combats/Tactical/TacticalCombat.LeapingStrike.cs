using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string LeapingStrikeExposureKey = "talent.porteur.bond.expose";
    public const string LeapingStrikeExposureName = "Exposé";
    public const string LeapingStrikeVigilanceKey = "talent.porteur.bond.hyper-attentif";
    public const string LeapingStrikeVigilanceName = "Hyper attentif";

    /// <summary>The commitment exposes the Porteur even when the attack misses.</summary>
    public void ApplyLeapingStrikeExposure(Combatant actor)
    {
        if (actor != CounterGuardPorteur || actor.IsDefeated
            || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.LeapingStrike))
            return;

        var clock = StatusClockFor(actor.Id.Value);
        const int duration = CombatTime.TicksPerTurn + 1;
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            LeapingStrikeExposureKey, LeapingStrikeExposureName, StatusEffectKind.StatModifier,
            clock, duration,
            magnitude: 10, stat: CombatStat.PhysicalDamageTakenPercent,
            sourceCombatantId: actor.Id.Value, sourceActionName: "Bond", sourceCasterName: actor.DisplayName));

        if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.VigilantLeap))
            actor.ReplaceStatusEffect(CombatStatusEffect.Create(
                LeapingStrikeVigilanceKey, LeapingStrikeVigilanceName, StatusEffectKind.StatModifier,
                clock, duration, magnitude: 10, stat: CombatStat.Evasion,
                sourceCombatantId: actor.Id.Value, sourceActionName: "Bond", sourceCasterName: actor.DisplayName));
    }

    private void ExpireLeapingStrikeExposure(Combatant actor)
    {
        var exposure = actor.StatusEffects.FirstOrDefault(effect => effect.Key == LeapingStrikeExposureKey);
        if (exposure is null || StatusClockFor(actor.Id.Value) >= exposure.ExpiresAtTick - 1)
            ClearLeapingStrikeExposure(actor);
    }

    private static void ClearLeapingStrikeExposure(Combatant actor)
    {
        actor.RemoveStatusEffect(LeapingStrikeExposureKey);
        actor.RemoveStatusEffect(LeapingStrikeVigilanceKey);
    }
}
