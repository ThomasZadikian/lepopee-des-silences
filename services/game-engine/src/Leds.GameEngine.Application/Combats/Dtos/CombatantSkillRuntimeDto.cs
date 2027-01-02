using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Dtos;

public sealed record CombatantSkillRuntimeDto(
    string Key,
    string DisplayName,
    string SkillType,
    string TargetingType,
    string EffectType,
    int ManaCost,
    int ChargeCost,
    int BasePower,
    IReadOnlyCollection<string> Tags,
    // Catalog-authored register. Neutral is explicit; the client never derives a
    // second type from keys, tags or the caster.
    string EmotionalRegister,
    string Category = "Physical",
    string TacticalAreaShape = "Single",
    int Cooldown = 0,
    bool IsUltimate = false,
    int? EffectiveManaCost = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyCollection<Guid>? LegalTargetIds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyCollection<TacticalTargetPreviewDto>? TargetPreviews = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? UnavailableReason = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? RegisterChoices = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SkillMagnitudeDto? Magnitude = null,
    IReadOnlyDictionary<Guid,IReadOnlyList<Guid>>? AffectedTargetsByCenter = null,
    // Damage channel can differ from an authored casting style (Porteur).
    // The animation must continue to use Category, not this combat projection.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? ResolvedDamageCategory = null)
{
    public static CombatantSkillRuntimeDto FromDomain(CombatantSkill skill)
    {
        return new CombatantSkillRuntimeDto(
            Key: skill.Key,
            DisplayName: skill.DisplayName,
            SkillType: skill.SkillType,
            TargetingType: skill.TargetingType,
            EffectType: skill.EffectType,
            ManaCost: skill.ManaCost,
            ChargeCost: skill.ChargeCost,
            BasePower: skill.BasePower,
            Tags: skill.Tags,
            Category: skill.Category,
            EmotionalRegister: EmotionalTypeCode.ParseRequired(
                skill.EmotionalRegister,
                $"Skill '{skill.Key}' EmotionalRegister").ToString().ToLowerInvariant(),
            TacticalAreaShape: skill.TacticalAreaShape.ToString(),
            Cooldown: skill.Cooldown,
            IsUltimate: skill.IsUltimate);
    }
}
