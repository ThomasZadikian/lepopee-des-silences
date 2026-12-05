using FluentAssertions;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.UnitTests.Rooms;

public sealed class RoomGraphLifecycleTests
{
    [Fact]
    public void Create_RejectsNodesAtTheSameGraphPosition()
    {
        var entry = Node(0, 0);
        var duplicate = Node(0, 0);

        var create = () => Room.Create(0, RoomType.Threshold, "Threshold", null, [entry, duplicate]);

        create.Should().Throw<DomainException>();
    }

    [Fact]
    public void SelectAndResolve_ExposesOnlySuccessorsAndKeepsTheLatestNode()
    {
        var (room, entry, child, alternate) = CreateGraph();

        room.AvailableNodes.Should().BeEquivalentTo([entry, alternate]);
        var skipChild = () => room.SelectNode(child.Id);
        skipChild.Should().Throw<DomainException>();
        room.SelectNode(entry.Id);

        room.State.Should().Be(RoomState.NodeSelected);
        room.CurrentSelectedNode.Should().BeSameAs(entry);
        room.AvailableNodes.Should().BeEmpty();

        room.ResolveSelectedNodeEvent();
        room.State.Should().Be(RoomState.NodeResolved);
        room.CurrentResolvedNode.Should().BeSameAs(entry);
        room.ReturnToExploration();

        room.AvailableNodes.Should().BeEquivalentTo([child]);
        var switchBranch = () => room.SelectNode(alternate.Id);
        switchBranch.Should().Throw<DomainException>();
        room.SelectNode(child.Id);
        room.ResolveSelectedNodeEvent();

        room.CurrentResolvedNode.Should().BeSameAs(child);
        room.CurrentNodeId.Should().Be(child.Id);
        room.CurrentNodeDepth.Should().Be(1);
        entry.State.Should().Be(NodeState.Resolved);
    }

    [Fact]
    public void ResetProgress_RestoresInitialBranchesAndClearsTheCursor()
    {
        var (room, entry, child, alternate) = CreateGraph();

        room.SelectNode(entry.Id);
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
        room.SelectNode(child.Id);
        room.ResetProgress();

        room.State.Should().Be(RoomState.Active);
        room.CurrentNodeId.Should().BeNull();
        room.CurrentNodeDepth.Should().Be(0);
        room.AvailableNodes.Should().BeEquivalentTo([entry, alternate]);
        room.Nodes.Should().OnlyContain(node => node.State == NodeState.Available);
    }

    private static (Room Room, MapNode Entry, MapNode Child, MapNode Alternate) CreateGraph()
    {
        var entry = Node(0, 0);
        var alternate = Node(0, 1);
        var child = Node(1, 0, entry.Id);
        return (Room.Create(0, RoomType.Threshold, "Threshold", null, [entry, alternate, child]), entry, child, alternate);
    }

    private static MapNode Node(int row, int lane, params NodeId[] parents) =>
        MapNode.Create(NodeEventType.Item, 10, "standard", row, lane, parents);
}
