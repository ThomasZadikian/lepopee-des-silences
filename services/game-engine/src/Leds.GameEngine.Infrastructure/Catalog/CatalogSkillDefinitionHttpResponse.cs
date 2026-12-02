using Leds.GameEngine.Application.Catalog;
namespace Leds.GameEngine.Infrastructure.Catalog;

public sealed record CatalogSkillDefinitionHttpResponse(
    string Key, string Name, string Description, string SkillType, string TargetingType,
    string EffectType, int ManaCost, int ChargeCost, int BasePower,
    IReadOnlyCollection<string> Tags,
    string EmotionalRegister,
    IReadOnlyCollection<CatalogSkillEffectSpecHttpResponse>? Effects = null,
    string Category = "Physical",
    bool BasePowerIsPercentOfMaxVitality = false,
    int TacticalRange = 1,
    string TacticalAreaShape = "Single",
    bool RequiresLineOfSight = false,
    int Cooldown = 0,
    bool IsUltimate = false,
    string Audience = "Player",
    IReadOnlyCollection<string>? AllowedArchetypes = null);

public sealed record CatalogSkillEffectSpecHttpResponse(
    string Kind,
    string? StatusKey,
    int Magnitude,
    int DurationTicks,
    int TickInterval,
    string? Stat,
    bool MagnitudeIsPercentOfMax,
    bool MagnitudeIsPercentOfBaseStat = false,
    bool AppliesToActor = false,
    bool IsPermanent = false,
    string? AffinityRegister = null,
    string? AffinityOutcome = null,
    int AffinityPriority = 0);
