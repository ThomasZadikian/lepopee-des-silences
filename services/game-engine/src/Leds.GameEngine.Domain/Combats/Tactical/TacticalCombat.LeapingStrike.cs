using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string LeapingStrikeExposureKey = "talent.porteur.bond.expose";
    public const string LeapingStrikeExposureName = "Exposé";

    /// <summary>The commitment exposes the Porteur even when the attack misses.</summary>
    public void ApplyLeapingStrikeExposure(Combatant actor)
    {
        if (actor != CounterGuardPorteur || actor.IsDefeated
            || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.LeapingStrike))
            return;

        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            LeapingStrikeExposureKey, LeapingStrikeExposureName, StatusEffectKind.StatModifier,
            StatusClockFor(actor.Id.Value), CombatTime.TicksPerTurn + 1,
            magnitude: 10, stat: CombatStat.PhysicalDamageTakenPercent,
            sourceCombatantId: actor.Id.Value, sourceActionName: "Bond", sourceCasterName: actor.DisplayName));
    }

    private void ExpireLeapingStrikeExposure(Combatant actor)
    {
        var exposure = actor.StatusEffects.FirstOrDefault(effect => effect.Key == LeapingStrikeExposureKey);
        if (exposure is not null && StatusClockFor(actor.Id.Value) >= exposure.ExpiresAtTick - 1)
            actor.RemoveStatusEffect(LeapingStrikeExposureKey);
    }
}
