namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Immediate vitality change for this target at the current state; never an actual random roll.</summary>
public sealed record TacticalTargetPreviewDto(
    Guid TargetId,
    string Kind,
    int Amount,
    string? Effectiveness = null,
    int GuardAbsorbed = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool IsLeapingStrike = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? RedirectedToName = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? EffectiveManaCost = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? VitalitySacrifice = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? CasterHeal = null);
