using FluentAssertions;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class TacticalDamageFormulaTests
{
    [Theory]
    [InlineData(0.0, 85)]
    [InlineData(0.5, 100)]
    [InlineData(1.0, 115)]
    public void CalculateBaseDamage_ShouldApplyDeterministicVariationPerTarget(
        double roll,
        int expected)
    {
        TacticalDamageFormula.CalculateBaseDamage(
                skillPower: 100,
                attack: 10,
                defense: 10,
                deterministicRoll: roll)
            .Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 0, 20)]
    [InlineData(35, 0, 71)]
    [InlineData(70, 0, 82)]
    [InlineData(25, 19, 31)]
    [InlineData(50, 19, 55)]
    [InlineData(50, 30, 43)]
    [InlineData(20, 70, 6)]
    public void DirectHits_UseBothStatsIncludingZeroDefense(int attack, int defense, int expected)
    {
        TacticalDamageFormula.CalculateBaseDamage(20, attack, defense, .5).Should().Be(expected);
    }

    [Fact]
    public void DirectHits_AreMonotonic_AndExtremeStatsStayBounded()
    {
        const int power = 100;
        foreach (var stat in new[] { 0, 1, 5, 15, 20, 50, 100, int.MaxValue })
        {
            var higher = stat == int.MaxValue ? stat : stat + 1;
            var parity = TacticalDamageFormula.CalculateBaseDamage(power, stat, stat, .5);
            parity.Should().Be(power);
            TacticalDamageFormula.CalculateBaseDamage(power, higher, stat, .5).Should().BeGreaterThanOrEqualTo(parity);
            TacticalDamageFormula.CalculateBaseDamage(power, stat, higher, .5).Should().BeLessThanOrEqualTo(parity);
        }
        TacticalDamageFormula.CalculateBaseDamage(power, int.MaxValue, 0, 1).Should().Be(575);
        TacticalDamageFormula.CalculateBaseDamage(power, 0, int.MaxValue, 0).Should().Be(17);
        TacticalDamageFormula.CalculateBaseDamage(0, int.MaxValue, 0, 1).Should().Be(0);
    }
}
