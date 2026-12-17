using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public CounterGuardRankChange? PullMinaRestorationTarget(Combatant unit) =>
        unit.IsDefeated ? null : ChangeFormationRank(unit, SideBattleRank.Front);

    public void StackMinaPrimaryBomb(Combatant target, CombatStatusEffect old, Combatant actor) =>
        target.ReplaceStatusEffect(CombatStatusEffect.Rehydrate(
            old.Key, old.DisplayName, old.Kind, old.EmotionalType, old.Stat, old.Magnitude, old.Stacks + 1,
            old.TickInterval, old.NextTickAtTick, old.ExpiresAtTick,
            stackOrigins: [.. old.StackOrigins, new CombatStatusOrigin(actor.Id.Value, MinaCombatKit.EchoName, actor.DisplayName)]));

    public void StackMinaSlow(Combatant target, CombatStatusEffect old, Combatant mina) =>
        target.ReplaceStatusEffect(CombatStatusEffect.Rehydrate(
            old.Key, old.DisplayName, old.Kind, old.EmotionalType, old.Stat, old.Magnitude - 10, 1,
            old.TickInterval, old.NextTickAtTick, old.ExpiresAtTick, isMagnitudePercentOfBaseStat: true,
            stackOrigins: [new CombatStatusOrigin(mina.Id.Value, MinaCombatKit.EchoName, mina.DisplayName)]));

    public void TryApplyMinaWorldExposure(Combatant target)
    {
        if (MinaCombatKit.Find(target, MinaCombatKit.WorldStop) is not
                { Kind: StatusEffectKind.Stun, FirstStackSourceId: { } worldOwner }
            || Allies.FirstOrDefault(unit => unit.Id.Value == worldOwner) is not { } mina
            || !MinaCombatKit.Talent(mina, "the-world", 5))
            return;

        MinaCombatKit.ApplyStatus(this, target, mina, MinaCombatKit.WorldExposure, "Temps dérobé : vulnérabilité",
            5, 2, addMagnitude: true, action: MinaCombatKit.LostBeatName);
    }

    private void EndMinaActivation(Combatant unit)
    {
        if (MinaCombatKit.Find(unit, MinaCombatKit.WorldStop) is { } stop
            && StatusClockFor(unit.Id.Value) >= stop.ExpiresAtTick - 1)
            MinaCombatKit.Consume(unit, MinaCombatKit.WorldStop);
    }

    private CounterGuardRankChange? ResolveMinaForcedRankMove(Combatant unit)
    {
        if (unit.IsDefeated || MinaCombatKit.Consume(unit, MinaCombatKit.DiamondDrift) is not { } movement)
            return null;

        var row = RankOf(unit);
        var delta = row == SideBattleRank.Front ? 1 : row == SideBattleRank.Back ? -1 : movement.Magnitude;
        return ChangeFormationRank(unit, row + delta);
    }

    private IReadOnlyList<ActivationTicks> SpreadMinaBomb(
        Combatant primary, IReadOnlyCollection<StatusTickEvent> ticks)
    {
        List<ActivationTicks> explosions = [];
        foreach (var hit in ticks.Where(tick => tick.EffectKey == MinaCombatKit.PrimaryBomb && !tick.Expired))
        {
            var casterId = hit.StackSourceIds.OfType<Guid>().FirstOrDefault();
            if (AllCombatants.FirstOrDefault(unit => unit.Id.Value == casterId) is not { } mina
                || !MinaCombatKit.Talent(mina, "killer-queen", 2))
                continue;

            var amount = MinaCombatKit.Percent((hit.AppliedAmount ?? 0) + hit.GuardAbsorbed, 25);
            if (amount <= 0) continue;
            var bombKey = $"{MinaCombatKit.SpreadBombPrefix}{primary.Id.Value:N}.{CurrentTick}";
            foreach (var adjacent in AllCombatants.Where(unit => unit != primary && unit.Side == primary.Side
                         && !unit.IsDefeated && Math.Abs((int)RankOf(primary) - (int)RankOf(unit)) <= 1))
            {
                var clock = StatusClockFor(adjacent.Id.Value);
                var before = PeriodicStatusSnapshot.Capture(adjacent, clock);
                MinaCombatKit.ApplyStatus(this, adjacent, mina, bombKey, "Bombe propagée", amount, 2,
                    StatusEffectKind.DamageOverTime, tickEveryTurns: 2, action: MinaCombatKit.BuriedEchoesFamily);
                var after = PeriodicStatusSnapshot.Capture(adjacent, clock);
                explosions.Add(new ActivationTicks(adjacent.Id.Value, adjacent.DisplayName, [], after, before));
            }
        }
        return explosions;
    }
}
