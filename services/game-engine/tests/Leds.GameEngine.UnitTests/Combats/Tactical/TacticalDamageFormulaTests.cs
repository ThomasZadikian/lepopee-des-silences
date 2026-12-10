using FluentAssertions;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class TacticalDamageFormulaTests
{
    [Fact]
    public void EqualStats_LeaveSkillPowerUnchanged()
    {
        TacticalDamageFormula.CalculateBaseDamage(skillPower: 100, attack: 10, defense: 10)
            .Should().Be(100);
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
        TacticalDamageFormula.CalculateBaseDamage(20, attack, defense).Should().Be(expected);
    }

    [Fact]
    public void DirectHits_AreMonotonic_AndExtremeStatsStayBounded()
    {
        const int power = 100;
        foreach (var stat in new[] { 0, 1, 5, 15, 20, 50, 100, int.MaxValue })
        {
            var higher = stat == int.MaxValue ? stat : stat + 1;
            var parity = TacticalDamageFormula.CalculateBaseDamage(power, stat, stat);
            parity.Should().Be(power);
            TacticalDamageFormula.CalculateBaseDamage(power, higher, stat).Should().BeGreaterThanOrEqualTo(parity);
            TacticalDamageFormula.CalculateBaseDamage(power, stat, higher).Should().BeLessThanOrEqualTo(parity);
        }
        TacticalDamageFormula.CalculateBaseDamage(power, int.MaxValue, 0).Should().Be(500);
        TacticalDamageFormula.CalculateBaseDamage(power, 0, int.MaxValue).Should().Be(20);
        TacticalDamageFormula.CalculateBaseDamage(0, int.MaxValue, 0).Should().Be(0);
    }
}
