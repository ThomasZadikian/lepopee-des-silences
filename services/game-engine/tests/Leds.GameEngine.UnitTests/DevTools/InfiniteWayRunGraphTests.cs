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
                    Assert.True(child.EventType == NodeEventType.Combat || row == 4 && child.EventType == NodeEventType.Merchant);
                    Assert.Equal(row, child.Row);
                    Assert.Contains(room.CurrentNodeId!.Value, child.ParentNodeIds);
                });
                SelectFirst(room);
            }

            Assert.Equal(portal.Id, Assert.Single(room.AvailableNodes).Id);
        }
    }

    [Fact]
    public void HallHasSharedDestinationsRatherThanIsolatedPaths()
    {
        var room = Create();
        Assert.Equal(23, room.Nodes.Count);
        Assert.All(room.Nodes.Where(node => node.Row == 1), node =>
            Assert.True(node.ParentNodeIds.Count > 1, "Hall paths rejoin already on the middle row."));
        Assert.Equal(12, room.Nodes.Where(node => node.Row == 1).Sum(node => node.ParentNodeIds.Count));
        Assert.DoesNotContain(room.AvailableNodes, node => node.IsBoss);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HallHasSixLayersAndTwoOptionalMerchantsWithoutLeakingOtherEvents(bool hasBoss)
    {
        var boss = hasBoss
            ? RoomBossProfile.Create("boss.hall", "Impératrice", RoomType.Threshold, "Fatal", "enemy.hall")
            : null;
        var room = Create(boss: boss, destinations: [Destination("room.palier", "Palier"), Destination("room.couloirs", "Couloirs")]);
        var rows = room.Nodes.GroupBy(node => node.Row).OrderBy(row => row.Key).ToArray();
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, rows.Select(row => row.Key));
        Assert.Equal(new[] { 6, 5, 3, 4, 4, 1 }, rows.Select(row => row.Count()));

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

        var merchants = room.Nodes.Where(node => node.EventType == NodeEventType.Merchant)
            .OrderBy(node => node.Row).ToArray();
        Assert.Equal(new[] { 0, 4 }, merchants.Select(node => node.Row));
        Assert.Contains(merchants[0], room.AvailableNodes);
        Assert.All(rows[3], previous => Assert.Contains(previous.Id, merchants[1].ParentNodeIds));
        Assert.Equal(5, room.AvailableNodes.Count(node => node.EventType == NodeEventType.Combat));
        var exit = Assert.Single(rows[^1]);
        var allPaths = RoutesTo(exit).ToArray();
        Assert.Contains(allPaths, path => path.All(node => node.EventType != NodeEventType.Merchant));
        Assert.Contains(allPaths, path => merchants.All(path.Contains));

        IEnumerable<MapNode[]> RoutesTo(MapNode node)
        {
            if (node.ParentNodeIds.Count == 0)
                return [[node]];

            return node.ParentNodeIds.SelectMany(parent => RoutesTo(room.GetNode(parent)))
                .Select(path => path.Append(node).ToArray());
        }
        Assert.All(room.Nodes, node => Assert.Contains(node.EventType,
            new[] { NodeEventType.Combat, NodeEventType.Merchant, NodeEventType.Exit }));

        Assert.All(room.Nodes.Where(node => node.EventType == NodeEventType.Combat), node =>
        {
            Assert.Null(node.CombatRiskTier);
            Assert.Equal(0, node.RiskLevel);
        });
        Assert.All(rows[^1], exit => Assert.Equal(NodeEventType.Exit, exit.EventType));
        Assert.Equal(Room.HallCatalogKey, Assert.Single(rows[^1]).ExitDestinationRoomKey);
        Assert.Null(room.BossProfile);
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
        var expectedNodes = isHall || training ? 23 : 13;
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
        IReadOnlyList<CatalogRoomDefinition>? destinations = null) => InfiniteWayRoomGraph.Create(depth, RoomType.Threshold,
        PalaceRoomState.Neutral, "seuil", isHall, boss,
        new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Threshold),
        new Random(11), destinations ?? [], training);

    private static CatalogRoomDefinition Destination(string key, string displayName) =>
        new(key, displayName, "", null, "Threshold", "Common", "Threshold",
            1, 10, 1, null, null, null, null, null, false, "palais", false, false, []);
}
