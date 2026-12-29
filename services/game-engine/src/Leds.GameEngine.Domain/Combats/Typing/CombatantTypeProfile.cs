namespace Leds.GameEngine.Domain.Combats.Typing;

/// <summary>
/// A combatant's emotional type identity: the type its attacks deal by default,
/// plus the fully resolved incoming profile from the run's Catalog snapshot.
/// All effectiveness and multiplier values are resolved from the run's Catalog snapshot.
/// </summary>
public sealed class CombatantTypeProfile
{
    public CombatantTypeProfile(
        EmotionalType attackType,
        IReadOnlyDictionary<EmotionalType, BaseEmotionalAffinity> baseAffinities,
        IReadOnlyCollection<EmotionalAffinityModifier>? modifiers = null, bool elemental = false)
    {
        AttackType = attackType;
        BaseAffinities = baseAffinities;
        Modifiers = modifiers ?? [];
        IsElemental = elemental;
    }

    /// <summary>The type this combatant's damaging skills deal when a skill declares none itself.</summary>
    public EmotionalType AttackType { get; }
    public bool IsElemental { get; }

    public IReadOnlyDictionary<EmotionalType, BaseEmotionalAffinity> BaseAffinities { get; }
    public IReadOnlyCollection<EmotionalAffinityModifier> Modifiers { get; }

    /// <summary>
    /// Resolves how effective an incoming attack type is against this profile.
    /// Local overrides win by explicit priority; otherwise the Catalog snapshot decides.
    /// </summary>
    public DamageEffectiveness EffectivenessAgainst(EmotionalType incoming)
    {
        if (IsElemental && incoming == EmotionalType.Neutral) return DamageEffectiveness.Neutral;
        var overriding = Modifiers
            .Where(modifier => !modifier.IsExpired
                && modifier.IncomingRegister == incoming
                && modifier.OutcomeOverride is not null)
            .OrderByDescending(modifier => modifier.Priority)
            .ThenBy(modifier => modifier.SourceKey, StringComparer.Ordinal)
            .FirstOrDefault();
        if (overriding?.OutcomeOverride is { } outcome)
            return IsElemental ? ElementalCombatRules.WithoutImmunity(outcome) : outcome;

        return IsElemental ? ElementalCombatRules.WithoutImmunity(BaseAffinityAgainst(incoming).Outcome) : BaseAffinityAgainst(incoming).Outcome;
    }

    public int MultiplierPercentAgainst(EmotionalType incoming) => IsElemental && incoming == EmotionalType.Neutral ? 0 : Modifiers
        .Where(modifier => !modifier.IsExpired && modifier.IncomingRegister == incoming)
        .Sum(modifier => modifier.MultiplierPercent);

    public double BaseMultiplierAgainst(EmotionalType incoming) => IsElemental
        ? ElementalCombatRules.Multiplier(EffectivenessAgainst(incoming)) : BaseAffinityAgainst(incoming).Multiplier;

    private BaseEmotionalAffinity BaseAffinityAgainst(EmotionalType incoming) =>
        BaseAffinities.TryGetValue(incoming, out var affinity)
            ? affinity
            : throw new InvalidOperationException(
                $"Catalog affinity profile has no rule for incoming register '{incoming}'.");
}

public sealed record BaseEmotionalAffinity(DamageEffectiveness Outcome, double Multiplier);
