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
    [Theory]
    [InlineData(NodeEventType.Npc, NodeEventType.Rest, NodeEventType.Merchant)]
    [InlineData(NodeEventType.Item, NodeEventType.Merchant, NodeEventType.Npc)]
    [InlineData(NodeEventType.Memory, NodeEventType.Npc, NodeEventType.Item)]
    [InlineData(NodeEventType.Rest, NodeEventType.Item, NodeEventType.Combat)]
    [InlineData(NodeEventType.Merchant, NodeEventType.Npc, NodeEventType.Combat)]
    [InlineData(NodeEventType.Combat, NodeEventType.Rest, NodeEventType.Item)]
    public void HallBranchesAreAuthoritativeAndRejoinAtAnExit(
        NodeEventType entranceType, NodeEventType firstSuccessorType, NodeEventType secondSuccessorType)
    {
        foreach (var successorType in new[] { firstSuccessorType, secondSuccessorType })
        {
            var room = Create();
            Assert.Equal(6, room.AvailableNodes.Count);
            var opening = room.AvailableNodes.Single(node => node.EventType == entranceType);
            var later = room.Nodes.First(node => node.Row == 1);
            Assert.Throws<DomainException>(() => room.SelectNode(later.Id));
            room.SelectNode(opening.Id);
            Assert.Equal(opening.Id, room.CurrentNodeId);
            Assert.Empty(room.AvailableNodes);
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();

            Assert.Equal(2, room.AvailableNodes.Count);
            Assert.Contains(room.AvailableNodes, node => node.EventType == firstSuccessorType);
            Assert.Contains(room.AvailableNodes, node => node.EventType == secondSuccessorType);
            Assert.All(room.AvailableNodes, child => Assert.Contains(opening.Id, child.ParentNodeIds));
            var portal = room.Nodes.Single(n => n.EventType == NodeEventType.Exit);
            Assert.Throws<DomainException>(() => room.SelectNode(portal.Id));

            room.SelectNode(room.AvailableNodes.Single(node => node.EventType == successorType).Id);
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();
            for (var row = 2; row < portal.Row; row++)
            {
                Assert.Equal(2, room.AvailableNodes.Count);
                Assert.All(room.AvailableNodes, child =>
                {
                    Assert.Equal(row, child.Row);
                    Assert.Contains(room.CurrentNodeId!.Value, child.ParentNodeIds);
                });
                SelectFirst(room);
            }

            Assert.Equal(portal.Id, Assert.Single(room.AvailableNodes).Id);
            Assert.Contains(room.CurrentNodeId!.Value, portal.ParentNodeIds);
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
    public void HallHasSixLayersWithoutStrandedNodesOrForcedCombat(bool hasBoss)
    {
        var boss = hasBoss
            ? RoomBossProfile.Create("boss.hall", "Impératrice", RoomType.Threshold, "Fatal", "enemy.hall")
            : null;
        var room = Create(boss: boss, destinations: [Destination("room.palier", "Palier"), Destination("room.couloirs", "Couloirs")]);
        var rows = room.Nodes.GroupBy(node => node.Row).OrderBy(row => row.Key).ToArray();
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, rows.Select(row => row.Key));
        Assert.Equal(new[] { 6, 5, 3, 4, 4, 2 }, rows.Select(row => row.Count()));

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
                Assert.Equal(2, successors.Length);
                Assert.True(successors.Any(node => !MapNode.IsCombatFlavored(node.EventType)),
                    $"Row {row}, lane {parent.Lane} ({parent.EventType}) only leads to {string.Join(", ", successors.Select(node => node.EventType))}.");
            }
        }

        Assert.All(rows[^1], exit => Assert.Equal(NodeEventType.Exit, exit.EventType));
        Assert.Equal(new[] { "room.couloirs", "room.palier" }, rows[^1]
            .Select(exit => exit.ExitDestinationRoomKey)
            .OrderBy(key => key, StringComparer.Ordinal));
    }

    [Fact]
    public void HallAllowsAFiveEventPeacefulRouteToItsDoors()
    {
        var room = Create(destinations: [Destination("room.palier", "Palier"), Destination("room.couloirs", "Couloirs")]);
        NodeEventType[] peacefulRoute =
            [NodeEventType.Rest, NodeEventType.Item, NodeEventType.Memory, NodeEventType.Rest, NodeEventType.Memory];

        for (var row = 0; row < peacefulRoute.Length; row++)
        {
            Assert.DoesNotContain(room.AvailableNodes, node => node.EventType == NodeEventType.Exit);
            var stop = Assert.Single(room.AvailableNodes, node => node.EventType == peacefulRoute[row]);
            Assert.Equal(row, stop.Row);
            room.SelectNode(stop.Id);
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();
        }

        Assert.Equal(2, room.AvailableNodes.Count);
        Assert.All(room.AvailableNodes, node => Assert.Equal(NodeEventType.Exit, node.EventType));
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
