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
    [InlineData("grid-room-layout-1.0.0", 2006949815, 632498593, 1249129912, 1388120321, 1180784450, 212365759)]
    [InlineData("grid-room-layout-1.0.0:exits", 1820697817, 228903009, 725092921, 1759082023, 1591684887, 1501534161)]
    public void PreservesThePublishedRoomAndExitStreams(string version, params int[] expected)
    {
        var random = new SeededRandomFactory().CreateForRoom("room-seed", 2, version);

        Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(_ => random.Next()));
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
