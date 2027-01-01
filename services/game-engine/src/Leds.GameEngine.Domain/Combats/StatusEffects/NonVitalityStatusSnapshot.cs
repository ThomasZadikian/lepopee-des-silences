using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.StatusEffects;

/// <summary>Immutable state for buffs and control effects at an exact replay boundary.</summary>
public sealed record NonVitalityStatusSnapshot(
    string Key,
    string DisplayName,
    StatusEffectKind Kind,
    CombatStat Stat,
    int Magnitude,
    int Stacks,
    bool IsMagnitudePercentOfBaseStat,
    int PerTickAmount,
    int CurrentTick,
    int TickInterval,
    int NextTickAtTick,
    int ExpiresAtTick,
    bool IsPermanent,
    IReadOnlyList<CombatStatusOrigin> Origins,
    EmotionalType? EmotionalType = null,
    DamageEffectiveness? AffinityOutcome = null)
{
    public static NonVitalityStatusSnapshot FromEffect(CombatStatusEffect effect, Combatant holder, int statusClock, Func<Guid,int>? sourceClock=null) =>
        new(effect.Key, effect.DisplayName, effect.Kind, effect.Stat, effect.Magnitude, effect.Stacks,
            effect.IsMagnitudePercentOfBaseStat, effect.PeekPerTickAmount(holder.MaxVitality),
            effect.Key==Tactical.MinaDarkTalents.MarkKey&&effect.FirstStackSourceId is {} owner&&sourceClock!=null?sourceClock(owner):statusClock, effect.TickInterval, effect.NextTickAtTick, effect.ExpiresAtTick,
            effect.IsPermanent, effect.StackOrigins.ToArray(), effect.EmotionalType, effect.AffinityOutcome);

    public static IReadOnlyList<NonVitalityStatusSnapshot> Capture(Combatant holder, int statusClock, Func<Guid,int>? sourceClock=null) =>
        [.. holder.StatusEffects.Where(effect => !PeriodicStatusSnapshot.IsVitalityOverTime(effect)
                && !Tactical.TacticalCombat.IsPrivateWatcherMarker(effect.Key) && !Tactical.ManeTalents.IsPrivateStatus(effect.Key))
            .Select(effect => FromEffect(effect, holder, statusClock,sourceClock))];

    public static bool StateChanged(
        IReadOnlyList<NonVitalityStatusSnapshot> before, IReadOnlyList<NonVitalityStatusSnapshot> after) =>
        before.Count != after.Count || before.Zip(after).Any(pair =>
        {
            var (previous, current) = pair;
            // Do not emit no-op frames just because the clock moved for a permanent modifier.
            if (previous.IsPermanent && current.IsPermanent && previous.TickInterval == 0 && current.TickInterval == 0)
                previous = previous with { CurrentTick = current.CurrentTick };
            return previous with { Origins = current.Origins } != current
                || !previous.Origins.SequenceEqual(current.Origins);
        });
}
