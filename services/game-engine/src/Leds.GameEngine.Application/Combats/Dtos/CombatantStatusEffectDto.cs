using System.Text.Json.Serialization;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>A durable status effect on a combatant, surfaced for the combat UI.</summary>
public sealed record CombatantStatusEffectDto(
    string Key,
    string DisplayName,
    string Kind,
    string Stat,
    int Magnitude,
    int Stacks,
    bool IsMagnitudePercentOfBaseStat,
    int PerTickAmount,
    int? TicksRemaining,
    bool IsPermanent,
    int? SignedPerTickAmount = null,
    int? TickIntervalTurns = null,
    int? NextTickInTurns = null,
    IReadOnlyList<CombatStatusOriginDto>? Sources = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<CombatStatusModifierDto>? Modifiers = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Detail = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Polarity = null)
{
    public string Element => Domain.Combats.Typing.CampaignStatusElements.Element(Key).ToString();
    public static CombatantStatusEffectDto FromPeriodicSnapshot(
        PeriodicStatusSnapshot effect,
        Func<Guid, string?>? resolveCaster = null)
    {
        var ticksUntilNext = Math.Max(0L, (long)effect.NextTickAtTick - effect.CurrentTick);
        return new(
            effect.Key, effect.DisplayName, effect.Kind.ToString(), "None", effect.Magnitude, effect.Stacks,
            IsMagnitudePercentOfBaseStat: false, effect.PerTickAmount,
            effect.IsPermanent ? null : Math.Max(0, effect.ExpiresAtTick - effect.CurrentTick),
            effect.IsPermanent,
            SignedPerTickAmount: effect.Kind == StatusEffectKind.DamageOverTime ? -effect.PerTickAmount : effect.PerTickAmount,
            // A non-integral interval may tick twice in one activation or skip some activations.
            TickIntervalTurns: effect.TickInterval % CombatTime.TicksPerTurn == 0
                ? effect.TickInterval / CombatTime.TicksPerTurn : null,
            NextTickInTurns: effect.NextTickAtTick <= effect.ExpiresAtTick
                ? (int)((ticksUntilNext + CombatTime.TicksPerTurn - 1) / CombatTime.TicksPerTurn) : null,
            Sources: ProjectOrigins(effect.Origins, resolveCaster),
            Modifiers: CombatStatusPresentation.CompoundModifiers(effect.Key,effect.Magnitude,effect.Stacks) is {Count:>0} modifiers?modifiers:null,
            Detail: effect.Key==Domain.Combats.Tactical.PorteurEarthTalents.MarkKey
                ?"Compteur du talent : explose à la dixième charge, puis disparaît. Ni les dégâts périodiques ni l’explosion n’ajoutent de charges.":null,Polarity: effect.Kind==StatusEffectKind.DamageOverTime?"Debuff":"Buff");
    }

    public static CombatantStatusEffectDto FromNonVitalitySnapshot(
        NonVitalityStatusSnapshot effect,
        Func<Guid, string?>? resolveCaster = null)
    {
        var ticksUntilNext = Math.Max(0L, (long)effect.NextTickAtTick - effect.CurrentTick);
        var hasCadence = effect.Kind == StatusEffectKind.GuardOverTime && effect.TickInterval > 0;
        var sources = ProjectOrigins(effect.Origins, resolveCaster);
        var presentation = CombatStatusPresentation.FromSnapshot(effect);
        // Butler bonuses remain in effect through the recipient's last turn. The
        // extra boundary tick prevents premature expiry, not a fourth turn.
        var endOfTurnBoundary = effect.Key is "hall.butler.inspired" or "hall.butler.tea-physical"
            or "hall.butler.tea-magic" or "hall.butler.tea-exposure"
            || Domain.Runs.EngravedStones.IsStatus(effect.Key)
            || Domain.Combats.Tactical.CampaignStatusCatalog.KeepsThroughLastActivation(effect.Key) ? 1 : 0;

        return new(
            effect.Key, effect.DisplayName, effect.Kind.ToString(), effect.Stat.ToString(),
            effect.Magnitude, effect.Stacks, effect.IsMagnitudePercentOfBaseStat, effect.PerTickAmount,
            effect.IsPermanent ? null : Math.Max(0, effect.ExpiresAtTick - effect.CurrentTick - endOfTurnBoundary),
            effect.IsPermanent,
            TickIntervalTurns: hasCadence && effect.TickInterval % CombatTime.TicksPerTurn == 0
                ? effect.TickInterval / CombatTime.TicksPerTurn : null,
            NextTickInTurns: hasCadence && effect.NextTickAtTick <= effect.ExpiresAtTick
                ? (int)((ticksUntilNext + CombatTime.TicksPerTurn - 1) / CombatTime.TicksPerTurn) : null,
            Sources: sources.Length > 0 ? sources : null,
            Modifiers: presentation.Modifiers, Detail: presentation.Detail, Polarity: presentation.Polarity);
    }

    private static CombatStatusOriginDto[] ProjectOrigins(
        IReadOnlyList<CombatStatusOrigin> origins,
        Func<Guid, string?>? resolveCaster) =>
        origins.Select(origin => new CombatStatusOriginDto(
                origin.ActionName,
                origin.CasterName ?? (origin.CasterId is { } casterId ? resolveCaster?.Invoke(casterId) : null)))
            .Where(origin => origin.ActionName is not null || origin.CasterName is not null)
            .Distinct()
            .ToArray();
}

public sealed record CombatStatusOriginDto(string? ActionName, string? CasterName);

public sealed record CombatStatusModifierDto(string Label, decimal Value, string Unit);
