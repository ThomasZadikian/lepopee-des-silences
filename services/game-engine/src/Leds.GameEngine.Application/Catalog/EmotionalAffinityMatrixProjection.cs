using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Catalog;

public static class EmotionalAffinityMatrixProjection
{
    public static EmotionalAffinityMatrixSnapshot ToDomain(
        CatalogEmotionalAffinityMatrixSnapshot source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return EmotionalAffinityMatrixSnapshot.Create(
            source.Version,
            source.Rules.Select(rule => new EmotionalAffinityRuleSnapshot(
                EmotionalTypeCode.ParseRequired(rule.AttackingRegister, "Affinity attacking register"),
                EmotionalTypeCode.ParseRequired(rule.DefendingRegister, "Affinity defending register"),
                Enum.TryParse<DamageEffectiveness>(rule.Outcome, true, out var outcome)
                    ? outcome
                    : throw new InvalidOperationException(
                        $"Catalog affinity outcome '{rule.Outcome}' is invalid."),
                rule.Multiplier)));
    }
}
