namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Immediate vitality change for this target at the current state; never an actual random roll.</summary>
public sealed record TacticalTargetPreviewDto(
    Guid TargetId,
    string Kind,
    int Amount,
    string? Effectiveness = null,
    int GuardAbsorbed = 0);
