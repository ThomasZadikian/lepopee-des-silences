using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.NodeEvents;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.UnitTests.Common;

public sealed class CoverageClosureDomainTests
{
    [Fact]
    public void RoomBossProfile_ShouldValidateRequiredTextAndTrimValidValues()
    {
        FluentActions.Invoking(() => RoomBossProfile.Create(" ", "Boss", default, "Danger", "enemy"))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => RoomBossProfile.Create("boss", " ", default, "Danger", "enemy"))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => RoomBossProfile.Create("boss", "Boss", default, " ", "enemy"))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => RoomBossProfile.Create("boss", "Boss", default, "Danger", " "))
            .Should().Throw<DomainException>();

        var valid = RoomBossProfile.Create(" boss ", " Boss ", default, " Danger ", " enemy ");
        valid.BossId.Should().Be("boss");
        valid.Name.Should().Be("Boss");
        valid.DangerHint.Should().Be("Danger");
        valid.EnemyTemplateKey.Should().Be("enemy");
    }

    [Fact]
    public void NodeEvent_ShouldCoverAllLifecycleTransitions()
    {
        FluentActions.Invoking(() => NodeEvent.Create(NodeEventType.Combat, 0)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => NodeEvent.Create(NodeEventType.Combat, 5)).Should().Throw<DomainException>();

        var resolved = NodeEvent.Create(NodeEventType.Combat, 1);
        resolved.IsPlanned.Should().BeTrue();
        resolved.Resolve();
        resolved.IsResolved.Should().BeTrue();
        resolved.IsTerminal.Should().BeTrue();
        FluentActions.Invoking(resolved.Resolve).Should().Throw<DomainException>();
        FluentActions.Invoking(resolved.Close).Should().Throw<DomainException>();

        var closed = NodeEvent.Create(NodeEventType.Npc, 4);
        closed.Close();
        closed.IsClosed.Should().BeTrue();
        closed.IsTerminal.Should().BeTrue();
        FluentActions.Invoking(closed.Close).Should().NotThrow();
        FluentActions.Invoking(closed.Resolve).Should().Throw<DomainException>();
    }

    [Fact]
    public void EmotionalAffinityMatrixSnapshot_ShouldValidateShapeValuesAndLookupMisses()
    {
        var complete = CompleteAffinityRules().ToArray();

        FluentActions.Invoking(() => EmotionalAffinityMatrixSnapshot.Create(" ", complete))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => EmotionalAffinityMatrixSnapshot.Create("1", null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => EmotionalAffinityMatrixSnapshot.Create("1", complete[..^1]))
            .Should().Throw<DomainException>();

        var invalidMultiplier = complete.ToArray();
        invalidMultiplier[0] = invalidMultiplier[0] with { Multiplier = double.NaN };
        FluentActions.Invoking(() => EmotionalAffinityMatrixSnapshot.Create("1", invalidMultiplier))
            .Should().Throw<DomainException>();

        var negativeMultiplier = complete.ToArray();
        negativeMultiplier[0] = negativeMultiplier[0] with { Multiplier = -0.1 };
        FluentActions.Invoking(() => EmotionalAffinityMatrixSnapshot.Create("1", negativeMultiplier))
            .Should().Throw<DomainException>();

        var duplicate = complete.ToArray();
        duplicate[^1] = duplicate[0];
        FluentActions.Invoking(() => EmotionalAffinityMatrixSnapshot.Create("1", duplicate))
            .Should().Throw<DomainException>();

        var matrix = EmotionalAffinityMatrixSnapshot.Create(" 1 ", complete);
        matrix.Version.Should().Be("1");
        matrix.Rules.Should().HaveCount(complete.Length);
        matrix.Resolve(EmotionalType.Neutral, EmotionalType.Neutral).Should().Be(DamageEffectiveness.Neutral);
        matrix.ResolveMultiplier(EmotionalType.Neutral, EmotionalType.Neutral).Should().Be(1.0);
        FluentActions.Invoking(() => matrix.Resolve((EmotionalType)999, EmotionalType.Neutral))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => matrix.ResolveMultiplier(EmotionalType.Neutral, (EmotionalType)999))
            .Should().Throw<DomainException>();
    }

    private static IEnumerable<EmotionalAffinityRuleSnapshot> CompleteAffinityRules()
    {
        foreach (var attack in ElementalCombatRules.LegacyTypes.ToArray())
        foreach (var defense in ElementalCombatRules.LegacyTypes.ToArray())
            yield return new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1.0);
    }
}
