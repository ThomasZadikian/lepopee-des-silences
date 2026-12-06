namespace Leds.GameEngine.Domain.Combats.StatusEffects;

/// <summary>Immutable state for replay: later actions must not change this impact's status list.</summary>
public sealed record PeriodicStatusSnapshot(
    string Key,
    string DisplayName,
    StatusEffectKind Kind,
    int Magnitude,
    int Stacks,
    int PerTickAmount,
    int CurrentTick,
    int TickInterval,
    int NextTickAtTick,
    int ExpiresAtTick,
    bool IsPermanent,
    IReadOnlyList<CombatStatusOrigin> Origins)
{
    public static bool IsVitalityOverTime(CombatStatusEffect effect) =>
        effect.IsPeriodic && effect.Kind is StatusEffectKind.DamageOverTime or StatusEffectKind.HealOverTime;

    public static IReadOnlyList<PeriodicStatusSnapshot> Capture(Combatant combatant, int statusClock) =>
        combatant.IsDefeated ? [] : [.. combatant.StatusEffects.Where(IsVitalityOverTime).Select(effect =>
            new PeriodicStatusSnapshot(
                effect.Key,
                effect.DisplayName,
                effect.Kind,
                effect.Magnitude,
                effect.Stacks,
                combatant.PeekStatusPerTickAmount(effect),
                statusClock,
                effect.TickInterval,
                effect.NextTickAtTick,
                effect.ExpiresAtTick,
                effect.IsPermanent,
                effect.StackOrigins.ToArray()))];
}
