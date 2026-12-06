namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>
/// Représentation d'un objet consommable utilisable pendant un combat,
/// exposé dans le runtime tactique pour que le frontend
/// l'affiche aux côtés des compétences.
/// </summary>
public sealed record CombatUsableItemDto(
    Guid ItemId,
    string DefinitionKey,
    string DisplayName,
    string EffectType,
    int EffectAmount,
    int Quantity,
    string TargetingType,
    string TacticalAreaShape,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyCollection<Guid>? LegalTargetIds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyCollection<TacticalTargetPreviewDto>? TargetPreviews = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? UnavailableReason = null);
