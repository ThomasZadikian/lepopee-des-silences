using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string CollectiveRearProtectionKey = "talent.porteur.garde-collective";
    public const string CollectiveRearProtectionName = "Protection arrière";
    public const string SteadfastGuardKey = "talent.porteur.garde-solidaire";
    public const string SteadfastGuardName = "Garde solidaire";

    public IReadOnlyList<Combatant> GrantGroupGuardAfterInterception(Combatant porteur)
    {
        if (!CounterGuardUpgrades.HasFlag(CounterGuardTalents.CollectiveRearProtection))
            return [];
        var recipients = _allies.Where(ally => ally != porteur && !ally.IsDefeated).ToArray();
        foreach (var member in recipients) member.GainGuard(3);
        return recipients;
    }

    public bool IsEligibleForSteadfastGuard(Combatant defender) =>
        Status == CombatStatus.Active && defender == CounterGuardPorteur && !defender.IsDefeated
        && CounterGuardUpgrades.HasFlag(CounterGuardTalents.SteadfastGuard)
        && _allies.Where(ally => ally != defender && IsBehindPorteur(ally)).Take(2).Count() >= 2;

    /// <summary>Apply after the triggering damage event. Renew duration without stacking.</summary>
    public void ApplySteadfastGuard(Combatant porteur)
    {
        if (porteur != CounterGuardPorteur || porteur.IsDefeated || Status != CombatStatus.Active
            || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.SteadfastGuard))
            return;
        ApplyFourthRowProtection(porteur, SteadfastGuardKey, SteadfastGuardName, 25, SteadfastGuardName, porteur);
    }

    private void ApplyFourthRowProtection(Combatant target, string key, string name, int percent,
        string sourceName, Combatant porteur) =>
        target.ReplaceStatusEffect(CombatStatusEffect.Create(key, name, StatusEffectKind.StatModifier,
            StatusClockFor(target.Id.Value), 2 * CombatTime.TicksPerTurn + 1,
            magnitude: percent, stat: CombatStat.IncomingDamageReductionPercent,
            sourceCombatantId: porteur.Id.Value, sourceActionName: sourceName, sourceCasterName: porteur.DisplayName));

    private void ExpirePorteurTurnEffects(Combatant member)
    {
        var clock = StatusClockFor(member.Id.Value);
        var expired = member.StatusEffects.Where(effect => clock >= effect.ExpiresAtTick - 1
            && (effect.Key is CollectiveRearProtectionKey or SteadfastGuardKey or FlurryEffectKey or FrenzyKey
                || ManeTalents.ExpiresAtOwnerTurnEnd(effect.Key)
                || effect.Key is ThomasTalents.AllyProtection or ThomasTalents.LinkEffect or ThomasTalents.Altered or ThomasTalents.AlteredNeutral
                    or ThomasTalents.AlertDebuff or ThomasTalents.Tempo)).ToArray();
        if (expired.Length == 0) return;

        var before = NonVitalityStatusSnapshot.Capture(member, clock);
        foreach (var status in expired)
            member.RemoveStatusEffect(status.Key);
        // Replay these expirations at the end of the actor's activation, before
        // the next enemy acts, even when the expiring owner took no damage.
        _activationStatusTicks.Add(new ActivationTicks(member.Id.Value, member.DisplayName, [],
            NonVitalityEffectsAfter: NonVitalityStatusSnapshot.Capture(member, clock), NonVitalityEffectsBefore: before));
    }
}
