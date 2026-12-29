using FluentAssertions;
using Leds.Catalog.Domain.Errors;
using Leds.Catalog.Domain.Gameplay;
using Leds.Catalog.Domain.Npcs;

namespace Leds.Catalog.UnitTests.Domain.Gameplay;

public sealed class EmotionalAffinityMatrixTests
{
    [Fact]
    public void Canonical_matrix_should_match_the_validated_design()
    {
        var matrix = EmotionalAffinityMatrix.Canonical;

        matrix.Version.Should().Be(EmotionalAffinityMatrix.CanonicalVersion);
        matrix.Rules.Should().HaveCount(81);
        matrix.Rules.Should().OnlyContain(rule=>rule.Outcome==AffinityOutcome.Neutral && rule.Multiplier==1);
        matrix.Resolve(EmotionalRegister.Fire, EmotionalRegister.Water).Should().Be(AffinityOutcome.Neutral);
        EmotionalRegisterCatalog.Active.Select(r=>r.Value).Should().NotContain(EmotionalRegister.Silence);

    }

    [Fact]
    public void Canonical_matrix_should_resolve_all_81_pairs_from_its_published_rules()
    {
        var matrix = EmotionalAffinityMatrix.Canonical;

        foreach (var rule in matrix.Rules)
        {
            matrix.Resolve(rule.AttackingRegister, rule.DefendingRegister)
                .Should().Be(rule.Outcome,
                    $"the published pair {rule.AttackingRegister}->{rule.DefendingRegister} is authoritative");
        }

        matrix.Rules
            .Select(rule => (rule.AttackingRegister, rule.DefendingRegister))
            .Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Create_ShouldAcceptCompleteUniqueMatrix()
    {
        var rules = CompleteNeutralRules();

        var matrix = EmotionalAffinityMatrix.Create("affinity-1.0.0", rules);

        matrix.Rules.Should().HaveCount(
            EmotionalRegisterCatalog.Active.Count * EmotionalRegisterCatalog.Active.Count);
    }

    [Fact]
    public void Create_ShouldRejectMissingPair()
    {
        var rules = CompleteNeutralRules().Skip(1);

        var act = () => EmotionalAffinityMatrix.Create("affinity-1.0.0", rules);

        act.Should().Throw<DomainException>()
            .WithMessage("*must contain exactly*");
    }

    [Fact]
    public void Create_ShouldRejectDuplicatePair()
    {
        var rules = CompleteNeutralRules().ToList();
        rules.Add(rules[0]);

        var act = () => EmotionalAffinityMatrix.Create("affinity-1.0.0", rules);

        act.Should().Throw<DomainException>()
            .WithMessage("*duplicate pairs*");
    }

    [Fact]
    public void Create_rejects_elemental_immunity()
    {
        var rules=CompleteNeutralRules().Select(r=>r.AttackingRegister==EmotionalRegister.Fire && r.DefendingRegister==EmotionalRegister.Earth
            ? r with {Outcome=AffinityOutcome.Immune, Multiplier=0} : r);
        var act=()=>EmotionalAffinityMatrix.Create("invalid",rules);
        act.Should().Throw<DomainException>();
    }

    private static IReadOnlyCollection<EmotionalAffinityRule> CompleteNeutralRules() =>
        EmotionalRegisterCatalog.Active
            .SelectMany(attack => EmotionalRegisterCatalog.Active.Select(defense =>
                new EmotionalAffinityRule(attack.Value, defense.Value, AffinityOutcome.Neutral, 1.0)))
            .ToArray();
}
