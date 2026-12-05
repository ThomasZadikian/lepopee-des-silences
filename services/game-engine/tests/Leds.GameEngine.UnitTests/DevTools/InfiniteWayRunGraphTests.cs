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
            Assert.True(room.UsesInfiniteWay);
            Assert.Equal(6, room.AvailableNodes.Count);
            var arenaStart = (room.Grid.PartyX, room.Grid.PartyY);
            var opening = room.AvailableNodes.Single(node => node.EventType == entranceType);
            var later = room.Nodes.First(node => node.Row == 1);
            Assert.Throws<DomainException>(() => room.EnterNodeAtPartyPosition(later.Id));
            room.EnterNodeAtPartyPosition(opening.Id);
            Assert.Empty(room.AvailableNodes);
            Assert.Equal(arenaStart, (room.Grid.PartyX, room.Grid.PartyY));
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();

            Assert.Equal(2, room.AvailableNodes.Count);
            Assert.Contains(room.AvailableNodes, node => node.EventType == firstSuccessorType);
            Assert.Contains(room.AvailableNodes, node => node.EventType == secondSuccessorType);
            Assert.All(room.AvailableNodes, child => Assert.Contains(opening.Id, child.ParentNodeIds));
            var portal = room.Nodes.Single(n => n.EventType == NodeEventType.Exit);
            Assert.Throws<DomainException>(() => room.EnterNodeAtPartyPosition(portal.Id));

            room.EnterNodeAtPartyPosition(room.AvailableNodes.Single(node => node.EventType == successorType).Id);
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();
            Assert.Equal(2, room.AvailableNodes.Count);
            Assert.All(room.AvailableNodes, child => Assert.Contains(child.Id, portal.ParentNodeIds));

            SelectFirst(room);
            Assert.Equal(portal.Id, Assert.Single(room.AvailableNodes).Id);
        }
    }

    [Fact]
    public void HallHasSharedDestinationsRatherThanIsolatedPaths()
    {
        var room = Create();
        Assert.Equal(15, room.Nodes.Count);
        Assert.All(room.Nodes.Where(node => node.Row == 1), node =>
            Assert.True(node.ParentNodeIds.Count > 1, "Hall paths rejoin already on the middle row."));
        Assert.Equal(12, room.Nodes.Where(node => node.Row == 1).Sum(node => node.ParentNodeIds.Count));
        Assert.DoesNotContain(room.AvailableNodes, node => node.IsBoss);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ScopePreservesOtherRoomsAndDeveloperIslandAndAllowsDepthBeyondTheOldGrid(
        bool isHall, bool training)
    {
        var room = Create(14, isHall, training);
        var expectedOpenings = isHall ? 6 : 4;
        var expectedNodes = isHall ? 15 : 13;
        Assert.Equal(14, room.Depth);
        Assert.Equal(expectedNodes, room.Nodes.Count);
        Assert.Equal(expectedNodes, room.VisibleNodes.Count);
        Assert.Equal(expectedOpenings, room.AvailableNodes.Count);
        Assert.Contains(room.Nodes, n => n.EventType == NodeEventType.Combat);
        if (training)
            Assert.Equal(NodeEventType.Combat, room.AvailableNodes.MinBy(node => node.Lane)!.EventType);

        var open = room.AvailableNodes.First();
        room.EnterNodeAtPartyPosition(open.Id);
        room.ResetProgress();
        Assert.Null(room.CurrentGridNodeId);
        Assert.Equal(expectedOpenings, room.AvailableNodes.Count);
    }

    private static void SelectFirst(Room room)
    {
        room.EnterNodeAtPartyPosition(room.AvailableNodes.First().Id);
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
    }

    private static Room Create(int depth = 0, bool isHall = true, bool training = false) => InfiniteWayRoomGraph.Create(depth, RoomType.Threshold,
        PalaceRoomState.Neutral, "seuil", isHall, null,
        new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Threshold),
        new Random(11), [], training);
}
