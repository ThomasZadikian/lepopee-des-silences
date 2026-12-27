namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Separate Art register. This DTO is never included in the fighter’s
/// learned Talents, and exposes only legal targets and available directions.</summary>
public sealed record CombatArtRuntimeDto(
    string Key, string DisplayName, string Description, int ManaCost, string TargetingType,
    IReadOnlyList<Guid> LegalTargetIds, string? UnavailableReason = null,
    IReadOnlyDictionary<Guid,IReadOnlyList<string>>? Directions = null,
    IReadOnlyList<TacticalTargetPreviewDto>? TargetPreviews = null);
