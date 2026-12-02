using Leds.GameEngine.Infrastructure.Generation.Randomness;

namespace Leds.GameEngine.UnitTests.Generation.Randomness;

public sealed class SeededRandomFactoryTests
{
    [Fact]
    public void RecreatesTheRoomStreamForTheSameInputs()
    {
        var factory = new SeededRandomFactory();

        var first = factory.CreateForRoom("room-seed", 2, "v1");
        var replay = factory.CreateForRoom("room-seed", 2, "v1");
        var nextRoom = factory.CreateForRoom("room-seed", 3, "v1");
        var expected = Enumerable.Range(0, 16).Select(_ => first.Next()).ToArray();

        Assert.Equal(expected, Enumerable.Range(0, 16).Select(_ => replay.Next()));
        Assert.False(expected.SequenceEqual(Enumerable.Range(0, 16).Select(_ => nextRoom.Next())));
    }

    [Theory]
    [InlineData("", "v1", "seed")]
    [InlineData("room-seed", " ", "generatorVersion")]
    public void RejectsAnIncompleteGenerationKey(string seed, string version, string parameter)
    {
        var factory = new SeededRandomFactory();
        Assert.Throws<ArgumentException>(parameter, () => factory.CreateForRoom(seed, 2, version));
    }
}
