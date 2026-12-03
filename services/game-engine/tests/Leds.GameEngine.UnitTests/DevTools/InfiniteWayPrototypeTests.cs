using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Application.Events.Resolvers;
using Xunit;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class InfiniteWayPrototypeTests
{
    private readonly InfiniteWayPrototype _prototype = new(new SeededRandomFactory(),
        new NodeEventResolverDispatcher([
            new RestNodeEventResolver(), new MemoryNodeEventResolver(), new ItemNodeEventResolver(),
            new MerchantNodeEventResolver(), new NpcNodeEventResolver(), new CurseNodeEventResolver()
        ]), TestEmotionalAffinityMatrix.Create());

    [Fact]
    public void StartsWithSixOptionsAndEachHasThreeDistinctSuccessors()
    {
        var start = At(17);
        Assert.Equal(6, start.Choices.Count);
        var second = new List<string>();
        foreach (var choice in start.Choices)
        {
            var opening = At(17, choice.Id);
            if (opening.PendingEvent is { } pending)
                opening = At(17, choice.Id + "~" + pending.Choices.First().ChoiceId);
            Assert.Equal(3, opening.Choices.Count);
            second.AddRange(opening.Choices.Select(next => next.Id));
        }
        Assert.Equal(18, second.Count);
        Assert.Equal(18, second.Distinct().Count());
    }

    [Fact]
    public void EveryPathCanFinishAndTheGraphActuallyConverges()
    {
        var start = At(17);
        var paths = CountRoutes(start);
        Assert.Equal(432, paths);
        var inbound = start.Edges.GroupBy(e => e.To).Where(g => g.Count() > 1);
        Assert.Contains(inbound, g => start.Nodes.Single(n => n.Id == g.Key).Level == 3);
        Assert.Contains(inbound, g => start.Nodes.Single(n => n.Id == g.Key).Level == 5);
        Assert.Equal(start.Nodes.Count - 1, start.Edges.Select(edge => edge.To).Distinct().Count());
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
        Assert.Equal(one.Visits.Select(v => (v.Title, v.Event.Description)), replay.Visits.Select(v => (v.Title, v.Event.Description)));
        var texts = Enumerable.Range(1, 12).Select(s => At(s, "archive", "archive-1").Visits.Last().Title);
        Assert.True(texts.Distinct().Count() > 1);
    }

    [Fact]
    public void UsesCanonicalEventsAndBlocksTheNextPointUntilARequiredChoice()
    {
        var open = At(17, "courier");
        Assert.Equal("Npc", open.Visits.Last().Event.EventType);
        Assert.Equal("Rencontre incertaine", open.Visits.Last().Event.Title);
        Assert.Contains(open.PendingEvent!.Choices, x => x.ChoiceId == "listen");
        Assert.Empty(open.Choices);
        Assert.Null(_prototype.Replay(17, ["courier", "courier-1"]));
        Assert.Null(_prototype.Replay(17, ["courier~invalid"]));
        var resolved = At(17, "courier~listen");
        Assert.Null(resolved.PendingEvent);
        Assert.Equal(1, resolved.Resources.Indices);
        Assert.Equal(3, resolved.Choices.Count);
    }

    [Fact]
    public void TheFirstPooledPointsUseTheExistingMemoryAndItemTitles()
    {
        var archive = At(17, "archive");
        var counter = At(17, "counter");
        Assert.Equal("Fragment de Mémoire", archive.Visits.Single().Event.Title);
        Assert.Equal("Éclat retrouvé", counter.Visits.Single().Event.Title);
    }

    [Theory]
    [InlineData("archive-1")]
    [InlineData("archive", "counter-1")]
    [InlineData("archive", "archive")]
    [InlineData("archive", "archive-1", "auction", "bridge", "lantern", "observe", "finish", "finish")]
    public void InvalidOrImpossiblePathsAreRejected(params string[] path) =>
        Assert.Null(_prototype.Replay(17, path));

    private int CountRoutes(InfiniteWaySnapshot state)
    {
        if (state.IsComplete)
        {
            Assert.Equal(7, state.Visits.Count);
            Assert.Empty(state.Choices);
            return 1;
        }

        if (state.PendingEvent is { } pending)
        {
            var resolved = state.Visits.Select(v => v.NodeId == pending.NodeId
                ? $"{v.PathToken}~{pending.Choices.First().ChoiceId}"
                : v.PathToken);
            return CountRoutes(At(state.Seed, [.. resolved]));
        }

        Assert.NotEmpty(state.Choices);
        return state.Choices.Sum(choice => CountRoutes(At(state.Seed,
            [.. state.Visits.Select(v => v.PathToken), choice.Id])));
    }

    private InfiniteWaySnapshot At(int seed, params string[] path) =>
        _prototype.Replay(seed, path) ?? throw new InvalidOperationException("Expected a valid route.");
}
