using FluentAssertions;
using Leds.GameEngine.Application.Events.Resolvers;

namespace Leds.GameEngine.UnitTests.Events.Resolvers;

public sealed class HimLitDialogueAttitudeResolverTests
{
    [Theory]
    [InlineData(1, "rencontre-p1-calme")]
    [InlineData(2, "rencontre-p2-calme")]
    [InlineData(4, "rencontre-p2-calme")]
    [InlineData(5, "rencontre-p3-calme")]
    [InlineData(9, "rencontre-p3-calme")]
    public void ResolveNodeKey_ShouldPickTierByTimesMet_WhenPrecedingRoomIsCalm(int timesMet, string expectedKey)
    {
        var key = HimLitDialogueAttitudeResolver.ResolveNodeKey(timesMet);

        key.Should().Be(expectedKey);
    }
}
