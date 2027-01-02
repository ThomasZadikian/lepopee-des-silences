using FluentAssertions;
using Leds.GameEngine.Application.Runs;
using Xunit;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class ExplorationVeilCycleTests
{
    [Fact]
    public void EffectExpiresAtTenSecondsAndCannotRestartForTenSeconds()
    {
        var clock = new ExplorationVeilCycle();
        clock.Toggle(false).Should().BeFalse();
        clock.Toggle(true).Should().BeTrue();
        clock.ActiveRemaining.Should().Be(10);
        clock.Advance(9.99).Should().BeFalse();
        clock.Active.Should().BeTrue();
        clock.Advance(.01).Should().BeTrue();
        clock.Active.Should().BeFalse();
        clock.CooldownRemaining.Should().BeApproximately(10, .0001);
        clock.Toggle(true).Should().BeFalse();
        clock.Advance(9.99).Should().BeFalse();
        clock.Toggle(true).Should().BeFalse();
        clock.Advance(.01).Should().BeFalse();
        clock.Ready.Should().BeTrue();
        clock.Toggle(true).Should().BeTrue();
    }

    [Fact]
    public void CancellationStartsFullRechargeAndLargeTickCarriesExcessTime()
    {
        var clock = new ExplorationVeilCycle();
        clock.Toggle(true);
        clock.Advance(2);
        clock.Toggle(true).Should().BeTrue();
        clock.CooldownRemaining.Should().Be(10);
        clock.Toggle(true).Should().BeFalse();
        clock.Advance(10);
        clock.Toggle(true).Should().BeTrue();
        clock.Advance(11).Should().BeTrue();
        clock.CooldownRemaining.Should().Be(9);
        clock.Advance(9);
        clock.Ready.Should().BeTrue();
    }
}
