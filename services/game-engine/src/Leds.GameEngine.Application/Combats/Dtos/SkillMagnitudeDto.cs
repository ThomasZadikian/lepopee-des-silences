namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Uncapped direct action magnitude from the caster alone. The values
/// omit the defense, affinity, guard, effects and health of any recipient,
/// and do not assume hits, criticals, or periodic/conditional secondary effects.</summary>
public sealed record SkillMagnitudeDto(
    int? BasePower = null,
    int? EstimatedDamage = null,
    int? BaseHealingPower = null,
    int? EstimatedHealing = null,
    decimal? EstimatedHealingPercent = null,
    int Hits = 1,
    int? MaxHits = null,
    int? EstimatedDamageMax = null, int? BaseGuardPower = null, int? EstimatedGuard = null);
