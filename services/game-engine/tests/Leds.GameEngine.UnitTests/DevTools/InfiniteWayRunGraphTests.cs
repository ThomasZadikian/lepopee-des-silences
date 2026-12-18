using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Selection;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Xunit;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class InfiniteWayRunGraphTests
{
    [Fact]
    public void AllSixOpeningsGiveTwoLegalChoicesAndEventuallyReachTheHallDoor()
    {
        foreach (var lane in Enumerable.Range(0, 6))
        {
            var room = Create();
            var opening = room.AvailableNodes.OrderBy(n => n.Lane).ElementAt(lane);
            var unstarted = room.Nodes.First(node => node.Row == 1);
            Assert.Throws<DomainException>(() => room.SelectNode(unstarted.Id));
            room.SelectNode(opening.Id);
            Assert.Empty(room.AvailableNodes);
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();

            var portal = room.Nodes.Single(n => n.EventType == NodeEventType.Exit);
            Assert.Equal(Room.HallCatalogKey, portal.ExitDestinationRoomKey);
            Assert.Throws<DomainException>(() => room.SelectNode(portal.Id));

            for (var row = 1; row < portal.Row; row++)
            {
                Assert.Equal(2, room.AvailableNodes.Count);
                Assert.All(room.AvailableNodes, child =>
                {
                    Assert.Contains(child.EventType, new[] { NodeEventType.Combat, NodeEventType.Rest });
                    Assert.Equal(row, child.Row);
                    Assert.Contains(room.CurrentNodeId!.Value, child.ParentNodeIds);
                });
                SelectFirst(room);
            }

            Assert.Equal(portal.Id, Assert.Single(room.AvailableNodes).Id);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void EveryCampaignRouteRequiresEightEventsBeforeAnExit(bool isHall, bool isPalier)
    {
        foreach (var seed in Enumerable.Range(0, 60))
        {
            var room = Create(isHall: isHall, isPalier: isPalier, seed: seed);
            var shortestRoute = new Dictionary<NodeId, int>();
            foreach (var node in room.Nodes.OrderBy(node => node.Row))
            {
                if (node.EventType == NodeEventType.Exit)
                {
                    Assert.NotEmpty(node.ParentNodeIds);
                    Assert.Equal(8, node.ParentNodeIds.Min(parent => shortestRoute[parent]));
                    continue;
                }

                if (node.Row > 0) Assert.NotEmpty(node.ParentNodeIds);
                shortestRoute[node.Id] = node.ParentNodeIds.Count == 0 ? 1
                    : 1 + node.ParentNodeIds.Min(parent => shortestRoute[parent]);
                Assert.Contains(room.Nodes, next => next.ParentNodeIds.Contains(node.Id));
            }
            Assert.InRange(room.ContentNodeCount, 8, 30);
        }
    }

    [Fact]
    public void HallHasSharedDestinationsRatherThanIsolatedPaths()
    {
        var room = Create();
        Assert.Equal(31, room.Nodes.Count);
        Assert.All(room.Nodes.Where(node => node.Row == 1), node =>
            Assert.True(node.ParentNodeIds.Count > 1, "Hall paths rejoin already on the middle row."));
        Assert.Equal(12, room.Nodes.Where(node => node.Row == 1).Sum(node => node.ParentNodeIds.Count));
        Assert.DoesNotContain(room.AvailableNodes, node => node.IsBoss);
    }

    [Fact]
    public void HallLinksAreStableAndIndependentOfRestPlacement()
    {
        int[][] expectedSuccessors =
        [
            [1, 3], [3, 5], [5, 7], [7, 9], [5, 9], [1, 7],
            [2, 5], [5, 8], [2, 8], [2, 5], [5, 8],
            [1, 3], [3, 7], [1, 9],
            [1, 7], [1, 7], [3, 7], [3, 9],
            [2, 5], [5, 8], [2, 8], [5, 8],
            [1, 5], [1, 9], [5, 9],
            [3, 7], [3, 7], [3, 7],
            [5], [5],
        ];
        foreach (var seed in Enumerable.Range(0, 60))
        {
            var room = Create(seed: seed);
            var choices = room.Nodes.Where(node => node.EventType != NodeEventType.Exit)
                .OrderBy(node => node.Row).ThenBy(node => node.Lane).ToArray();
            Assert.Equal(expectedSuccessors.Length, choices.Length);
            for (var index = 0; index < choices.Length; index++)
            {
                var node = choices[index];
                var childLanes = room.Nodes.Where(child => child.ParentNodeIds.Contains(node.Id))
                    .Select(child => child.Lane).Order().ToArray();
                Assert.Equal(expectedSuccessors[index], childLanes);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HallHasEightStagesAndOneOptionalRestNode(bool hasBoss)
    {
        var boss = hasBoss
            ? RoomBossProfile.Create("boss.hall", "Impératrice", RoomType.Threshold, "Fatal", "enemy.hall")
            : null;
        var room = Create(boss: boss, destinations: [Destination("room.palier", "Palier"), Destination("room.couloirs", "Couloirs")]);
        var rows = room.Nodes.GroupBy(node => node.Row).OrderBy(row => row.Key).ToArray();
        Assert.Equal(Enumerable.Range(0, 9), rows.Select(row => row.Key));
        Assert.Equal(new[] { 6, 5, 3, 4, 4, 3, 3, 2, 1 }, rows.Select(row => row.Count()));

        for (var row = 0; row < rows.Length - 1; row++)
        {
            var parents = rows[row].Select(node => node.Id).ToHashSet();
            foreach (var successor in rows[row + 1])
            {
                Assert.NotEmpty(successor.ParentNodeIds);
                Assert.All(successor.ParentNodeIds, id => Assert.Contains(id, parents));
            }

            foreach (var parent in rows[row])
            {
                var successors = rows[row + 1].Where(node => node.ParentNodeIds.Contains(parent.Id)).ToArray();
                var finalRow = row == rows.Length - 2;
                Assert.Equal(finalRow ? 1 : 2, successors.Length);
                if (finalRow)
                    Assert.All(successors, node => Assert.Equal(NodeEventType.Exit, node.EventType));
                else
                    Assert.Contains(successors, node => node.EventType == NodeEventType.Combat);
            }
        }

        var rests = room.Nodes.Where(node => node.EventType == NodeEventType.Rest).OrderBy(node => node.Row).ToArray();
        Assert.InRange(Assert.Single(rests).Row, 1, 3);
        Assert.All(rows[^2], node => Assert.Equal(NodeEventType.Combat, node.EventType));
        Assert.All(room.Nodes.Where(node => node.EventType != NodeEventType.Rest && node.Row < 8),
            node => Assert.Equal(NodeEventType.Combat, node.EventType));
        Assert.Equal(6, room.AvailableNodes.Count(node => node.EventType == NodeEventType.Combat));
    }

    [Fact]
    public void RestPositionsVaryBySeedWithoutMakingTheButlerOptional()
    {
        static (int Row, int Lane)[] Positions(Room room) => room.Nodes
            .Where(node => node.EventType == NodeEventType.Rest)
            .Select(node => (node.Row, node.Lane)).OrderBy(node => node.Row).ToArray();

        var seeds = Enumerable.Range(0, 60).ToArray();
        var positions = seeds.Select(seed => Positions(Create(seed: seed))).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, positions.Select(nodes => nodes[0].Row).Distinct().Order());
        Assert.True(positions.Select(nodes => nodes[0].Lane).Distinct().Count() > 1);

        foreach (var seed in seeds)
        {
            var room = Create(seed: seed);
            Assert.Equal(positions[seed], Positions(room));
            var restRows = Positions(room).Select(node => node.Row).ToHashSet();
            room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
            var run = Run.StartNew(Guid.NewGuid(), $"butler-placement-{seed}", Room.InfiniteWayLayout,
                "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            var butlerRow = Assert.Single(Enumerable.Range(1, 3), row => HallEncounterPlacement.IsButlerRow(run, room, row));
            Assert.DoesNotContain(butlerRow, restRows);
        }
    }

    [Fact]
    public void EntranceCounterDoesNotSelectANodeAndCannotBeOpenedAfterLeavingOrTrading()
    {
        var room = Create();
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "counter", Room.InfiniteWayLayout,
            "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var openings = room.AvailableNodes.Select(node => node.Id).ToArray();
        var offer = Leds.GameEngine.Domain.Rewards.RewardOfferId.New();
        Assert.True(run.CanOpenEntranceMerchant);
        run.OpenEntranceMerchant(offer);

        Assert.Equal(offer, run.PendingRewardOfferId);
        Assert.Null(room.CurrentNodeId);
        Assert.Equal(openings, room.AvailableNodes.Select(node => node.Id));
        Assert.False(run.CanOpenEntranceMerchant);
        Assert.Throws<DomainException>(() => run.SelectNode(openings[0].Value));
        run.ClearPendingRewardOffer();

        Assert.True(run.CanOpenEntranceMerchant);
        run.OpenEntranceMerchant(offer);
        run.RecordEntranceMerchantTrade();
        run.ClearPendingRewardOffer();
        Assert.False(run.CanOpenEntranceMerchant);
        Assert.Equal(openings, room.AvailableNodes.Select(node => node.Id));

        var next = Create(1);
        next.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        while (room.AvailableNodes.First().EventType != NodeEventType.Exit)
            SelectFirst(room);
        HallExitGuardTestSetup.DefeatGuardForTraversal(run, room.AvailableNodes.Single().Id);
        run.ConfirmRoomExit(room.AvailableNodes.Single().Id, next);
        Assert.True(run.CanOpenEntranceMerchant);
        run.SelectNode(next.AvailableNodes.First().Id.Value);
        Assert.False(run.CanOpenEntranceMerchant);
        Assert.Throws<DomainException>(() => run.OpenEntranceMerchant(offer));
    }

    [Fact]
    public void TheOptionalCounterCannotReplaceTheRequiredButlerEncounter()
    {
        var room = Create();
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        Run? run = null;
        for (var candidate = 0; candidate < 100; candidate++)
        {
            run = Run.StartNew(Guid.NewGuid(), $"butler-counter-{candidate}", Room.InfiniteWayLayout,
                "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            if (DeterministicSampler.NextUnitInterval(run.Seed, run.Id.Value, room.Id.Value, 3100) >= 0.8m)
                break;
            run = null;
        }

        Assert.NotNull(run);
        Assert.False(HallEncounterPlacement.IsButlerRow(run, room, 0));
        Assert.False(HallEncounterPlacement.IsButlerRow(run, room, 4));
        Assert.Single(Enumerable.Range(1, 3), row => HallEncounterPlacement.IsButlerRow(run, room, row));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void GraphSupportsOtherRoomsAndDeveloperIslandBeyondDepthTen(
        bool isHall, bool training)
    {
        var room = Create(14, isHall, training);
        var expectedOpenings = isHall || training ? 6 : 4;
        var expectedNodes = isHall ? 31 : training ? 23 : 28;
        Assert.Equal(14, room.Depth);
        Assert.Equal(expectedNodes, room.Nodes.Count);
        Assert.Equal(expectedOpenings, room.AvailableNodes.Count);
        Assert.Contains(room.Nodes, n => n.EventType == NodeEventType.Combat);
        if (training)
            Assert.Equal(NodeEventType.Combat, room.AvailableNodes.MinBy(node => node.Lane)!.EventType);

        var open = room.AvailableNodes.First();
        room.SelectNode(open.Id);
        room.ResetProgress();
        Assert.Null(room.CurrentNodeId);
        Assert.Equal(expectedOpenings, room.AvailableNodes.Count);
    }

    private static void SelectFirst(Room room)
    {
        room.SelectNode(room.AvailableNodes.First().Id);
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
    }

    private static Room Create(int depth = 0, bool isHall = true, bool training = false, RoomBossProfile? boss = null,
        IReadOnlyList<CatalogRoomDefinition>? destinations = null, int seed = 11, bool isPalier = false) => InfiniteWayRoomGraph.Create(depth, RoomType.Threshold,
        "seuil", isHall, boss,
        new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Threshold),
        new Random(seed), destinations ?? [], training, isPalier);

    private static CatalogRoomDefinition Destination(string key, string displayName) =>
        new(key, displayName, "", null, "Threshold", "Common", "Threshold",
            1, 10, 1, null, null, null, null, null, false, "palais", false, false, []);
}
