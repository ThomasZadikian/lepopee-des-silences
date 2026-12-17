namespace Leds.GameEngine.Application.Combats.Actions;

public sealed record CombatLogEntryDto(
    DateTime OccurredAtUtc,
    string Type,
    string Message,
    Guid? ActorId,
    string? SkillKey,
    IReadOnlyCollection<Guid> TargetIds)
{
    internal ResolvedReflectionPresentation? Reflection { get; init; }
}

/// <summary>Source/recipient of a resolved reaction, separate from damage accounting and log prose.</summary>
internal sealed record ResolvedReflectionPresentation(string Kind, Guid ProtectedId, Guid AttackerId, bool Returned);