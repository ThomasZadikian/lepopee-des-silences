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
    public void BranchesAreAuthoritativeAndRejoinAtAnExit()
    {
        var room = Create();
        Assert.True(room.UsesInfiniteWay);
        Assert.Equal(4, room.AvailableNodes.Count);
        var arenaStart = (room.Grid.PartyX, room.Grid.PartyY);
        var opening = room.AvailableNodes.First();
        var later = room.Nodes.First(node => node.Row == 1);
        Assert.Throws<DomainException>(() => room.EnterNodeAtPartyPosition(later.Id));
        room.EnterNodeAtPartyPosition(opening.Id);
        Assert.Empty(room.AvailableNodes);
        Assert.Equal(arenaStart, (room.Grid.PartyX, room.Grid.PartyY));
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
        Assert.Equal(3, room.AvailableNodes.Count);
        Assert.All(room.AvailableNodes, child => Assert.Contains(opening.Id, child.ParentNodeIds));
        Assert.Throws<DomainException>(() => room.EnterNodeAtPartyPosition(room.Nodes.Single(n => n.EventType == NodeEventType.Exit).Id));
        SelectFirst(room);
        SelectFirst(room);
        Assert.Single(room.AvailableNodes);
        Assert.Equal(NodeEventType.Exit, room.AvailableNodes.Single().EventType);
    }

    [Fact]
    public void GraphKeepsMultipleLanesAndIsNotCappedAtTheOldGridDepth()
    {
        var room = Create(14);
        Assert.Equal(14, room.Depth);
        Assert.Equal(13, room.Nodes.Count);
        Assert.Contains(room.Nodes, n => n.EventType == NodeEventType.Combat);
        Assert.Equal(13, room.VisibleNodes.Count);
        var open = room.AvailableNodes.First();
        room.EnterNodeAtPartyPosition(open.Id);
        room.ResetProgress();
        Assert.Null(room.CurrentGridNodeId);
        Assert.Equal(4, room.AvailableNodes.Count);
    }

    private static void SelectFirst(Room room)
    {
        room.EnterNodeAtPartyPosition(room.AvailableNodes.First().Id);
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
    }

    private static Room Create(int depth = 0) => InfiniteWayRoomGraph.Create(depth, RoomType.Threshold,
        PalaceRoomState.Neutral, "seuil", true, null,
        new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Threshold),
        new Random(11), []);
}
