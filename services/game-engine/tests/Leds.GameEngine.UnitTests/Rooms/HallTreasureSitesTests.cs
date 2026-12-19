using FluentAssertions;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.UnitTests.Rooms;

public sealed class HallTreasureSitesTests
{
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    public void CountIsSeededAndSitesStayStableWhenTheGraphIsRehydrated(int width, int expected)
    {
        var (id, nodes) = Graph(width);
        var first = CreateHallRun(id, nodes).VisibleHallTreasureNodeIds().ToArray();
        first.Should().HaveCount(expected).And.OnlyHaveUniqueItems();
        nodes.Where(node => first.Contains(node.Id)).Should()
            .OnlyContain(node => node.EventType == NodeEventType.Combat && node.Row >= 1 && node.Row <= 3);
        CreateHallRun(id, nodes.Reverse()).VisibleHallTreasureNodeIds().Should().Equal(first);
        CreateHallRun(id, nodes, RunMode.DeveloperSandbox).VisibleHallTreasureNodeIds().Should().BeEmpty();
    }

    [Fact]
    public void ClaimingOneSiteDoesNotConsumeAnotherSite()
    {
        var (id, nodes) = Graph(3);
        var candidates = CreateHallRun(id, nodes).VisibleHallTreasureNodeIds().ToArray();
        var first = candidates[0];
        var second = candidates[1];
        var run = CreateHallRun(id, nodes, currentNode: first, states: new Dictionary<Guid, HallTreasureState>
        {
            [first.Value] = HallTreasureState.Available,
            [second.Value] = HallTreasureState.Available,
        });
        run.CanClaimHallTreasure(second).Should().BeFalse("that is not the current node");
        run.ClaimHallTreasure(first);
        run.CurrentRoom.TreasureStates[first.Value].Should().Be(HallTreasureState.Claimed);
        run.CurrentRoom.TreasureStates[second.Value].Should().Be(HallTreasureState.Available);
        run.VisibleHallTreasureNodeIds().Should().NotContain(first);
    }

    [Fact]
    public void ANewCampaignRestTreasureBecomesClaimableOnlyAfterItsEventAndOnlyOnce()
    {
        var rest = MapNode.Create(NodeEventType.Rest, 0, "standard", 0, 0, []);
        var combat = MapNode.Create(NodeEventType.Combat, 0, "standard", 1, 0, [rest.Id]);
        var portal = MapNode.Create(NodeEventType.Exit, 0, "exit", 2, 0, [combat.Id]);
        var room = Room.Create(0, RoomType.Threshold, "Threshold", null, [rest, combat, portal]);
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.PalierCatalogKey, "Palier", null, null, null, null, null, false));
        var run = Run.StartNew(Guid.NewGuid(), "palace-test", Room.InfiniteWayLayout, "matrix-test",
            room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

        run.VisibleHallTreasureNodeIds().Should().BeEmpty("old non-Hall rooms are not retrospectively seeded");
        room.SeedCampaignTreasureSites();
        run.VisibleHallTreasureNodeIds().Should().BeEquivalentTo([rest.Id, combat.Id]);
        run.CanClaimHallTreasure(rest.Id).Should().BeFalse();
        run.SelectNode(rest.Id.Value);
        run.ResolveCurrentRest();
        run.CanClaimHallTreasure(rest.Id).Should().BeFalse("the player has not returned to exploration");
        run.ProgressCurrentRoom();

        run.CanClaimHallTreasure(rest.Id).Should().BeTrue();
        run.ClaimHallTreasure(rest.Id);
        room.SeedCampaignTreasureSites();
        run.CanClaimHallTreasure(rest.Id).Should().BeFalse();
        room.TreasureStates[rest.Id.Value].Should().Be(HallTreasureState.Claimed);
        run.VisibleHallTreasureNodeIds().Should().ContainSingle().Which.Should().Be(combat.Id);
    }

    private static Run CreateHallRun(RoomId id, IEnumerable<MapNode> nodes, RunMode mode = RunMode.Normal,
        NodeId? currentNode = null, IReadOnlyDictionary<Guid, HallTreasureState>? states = null)
    {
        var room = Room.Rehydrate(id, 0, RoomType.Threshold, "Threshold", null, RoomState.Active, 0, nodes,
            currentNodeId: null, treasureStates: states);
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, false));
        var run = Run.StartNew(Guid.NewGuid(), "hall-test", Room.InfiniteWayLayout, "matrix-test",
            room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), mode: mode);
        if (currentNode is { } nodeId)
        {
            run.SelectNode(room.AvailableNodes.Single().Id.Value);
            run.ResolveCurrentEvent();
            run.ProgressCurrentRoom();
            run.SelectNode(nodeId.Value);
            run.ResolveCurrentEvent();
            run.ProgressCurrentRoom();
        }
        return run;
    }

    private static (RoomId, MapNode[]) Graph(int countSeed)
    {
        var id = Guid.NewGuid().ToByteArray();
        id[4] = (byte)countSeed;
        var entry = MapNode.Create(NodeEventType.Combat, 0, "standard", 0, 0, []);
        var rest = MapNode.Create(NodeEventType.Rest, 0, "standard", 1, 8, [entry.Id]);
        var sites = Enumerable.Range(0, 6).Select(lane =>
            MapNode.Create(NodeEventType.Combat, 0, "standard", 1, lane, [entry.Id]));
        return (new RoomId(new Guid(id)), [entry, .. sites, rest]);
    }
}
