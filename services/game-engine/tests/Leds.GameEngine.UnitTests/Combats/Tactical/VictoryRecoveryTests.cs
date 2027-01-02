using FluentAssertions;
using Leds.GameEngine.Application.Progression;
using Xunit;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class VictoryRecoveryTests
{
    [Theory]
    [InlineData(50,101,12,89,10,8)]
    [InlineData(99,101,88,89,2,1)]
    [InlineData(101,101,89,89,0,0)]
    [InlineData(0,101,12,89,0,0)]
    [InlineData(1,9,0,4,0,0)]
    public void RecoveryRestoresTenPercentOfCapacityWithoutRevivalOrOverflow(int hp,int maxHp,int mp,int maxMp,int health,int mana)
        => VictoryRecovery.Calculate(hp,maxHp,mp,maxMp).Should().Be(new VictoryRecovery(health,mana));
}
