using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Xunit;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class InfiniteWayPrototypeTests
{
    private readonly InfiniteWayPrototype _prototype = new(new SeededRandomFactory());

    [Fact]
    public void StartsWithSixOptionsAndEachHasTwoDistinctSuccessors()
    {
        var start = At(17);
        Assert.Equal(6, start.Choices.Count);
        var second = start.Choices.SelectMany(c => At(17, c.Id).Choices.Select(x => x.Id)).ToList();
        Assert.Equal(12, second.Count);
        Assert.Equal(12, second.Distinct().Count());
    }

    [Fact]
    public void EveryPathCanFinishAndTheGraphActuallyConverges()
    {
        var start = At(17);
        var paths = CountRoutes(start);
        Assert.Equal(48, paths);
        var inbound = start.Edges.GroupBy(e => e.To).Where(g => g.Count() > 1);
        Assert.Contains(inbound, g => start.Nodes.Single(n => n.Id == g.Key).Level == 3);
    }

    [Fact]
    public void DifferentPathsRetainTheirEffectAtTheSameJunction()
    {
        var clue = At(17, "archive", "archive-1", "auction");
        var coin = At(17, "counter", "counter-1", "auction");
        Assert.Equal(clue.CurrentNodeId, coin.CurrentNodeId);
        Assert.NotEqual(clue.Visits.Last().Text, coin.Visits.Last().Text);
        Assert.NotEqual(clue.Resources, coin.Resources);
        Assert.Equal(clue.Choices.Select(c => c.Id), coin.Choices.Select(c => c.Id));
    }

    [Fact]
    public void SeedIsReplayableAndDifferentSeedsChangeEvents()
    {
        var one = At(17, "archive", "archive-1");
        var replay = At(17, "archive", "archive-1");
        Assert.Equal(one.Visits, replay.Visits);
        var texts = Enumerable.Range(1, 12).Select(s => At(s, "archive", "archive-1").Visits.Last().Title);
        Assert.True(texts.Distinct().Count() > 1);
    }

    [Theory]
    [InlineData("archive-1")]
    [InlineData("archive", "counter-1")]
    [InlineData("archive", "archive")]
    [InlineData("archive", "archive-1", "auction", "exit", "finish", "finish")]
    public void InvalidOrImpossiblePathsAreRejected(params string[] path) =>
        Assert.Null(_prototype.Replay(17, path));

    private int CountRoutes(InfiniteWaySnapshot state)
    {
        if (state.IsComplete)
        {
            Assert.Equal(5, state.Visits.Count);
            Assert.Empty(state.Choices);
            return 1;
        }

        Assert.NotEmpty(state.Choices);
        return state.Choices.Sum(choice => CountRoutes(At(state.Seed,
            [.. state.Visits.Select(v => v.NodeId), choice.Id])));
    }

    private InfiniteWaySnapshot At(int seed, params string[] path) =>
        _prototype.Replay(seed, path) ?? throw new InvalidOperationException("Expected a valid route.");
}
