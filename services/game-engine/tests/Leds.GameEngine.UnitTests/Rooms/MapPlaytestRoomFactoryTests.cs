using FluentAssertions;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Xunit;

namespace Leds.GameEngine.UnitTests.Rooms;

public sealed class MapPlaytestRoomFactoryTests
{
    private static readonly MapPlaytestDraft Draft = new(
        "  Ma salle  ", "Forest", 4, 4, new(0, 0), new(3, 0),
        [new(0, 0, 0, false, false), new(1, 0, 2, false, true, "moss", "urn", true),
         new(2, 0, 0, false, false), new(3, 0, 0, false, false),
         new(2, 1, 0, true, false)]);

    [Fact]
    public void BuildsTheRealGridAndNodesWithoutFillingHoles()
    {
        var room = MapPlaytestRoomFactory.Build(Draft);
        room.RoomType.Should().Be(RoomType.Forest);
        room.CatalogBinding!.DisplayName.Should().Be("Ma salle");
        room.Grid.IsFloor(1, 1).Should().BeFalse();
        room.Grid.IsObstacle(2, 1).Should().BeTrue();
        room.Grid.IsDoor(1, 0).Should().BeTrue();
        room.Grid.SurfaceAt(1, 0).Should().Be("moss");
        room.Grid.DecorAt(1, 0).Should().Be("urn");
        room.Grid.FindPath(3, 0)!.Value.Cost.Should().Be(5);
        room.Nodes.Select(node => node.EventType).Should().BeEquivalentTo([NodeEventType.Exit, NodeEventType.Combat]);
        room.UsesInfiniteWay.Should().BeTrue();
        var encounter = room.AvailableNodes.Should().ContainSingle().Subject;
        encounter.EventType.Should().Be(NodeEventType.Combat);
        room.EnterNodeAtPartyPosition(encounter.Id);
        room.Grid.PartyX.Should().Be(Draft.Start!.X);
        room.Grid.PartyY.Should().Be(Draft.Start.Y);
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
        room.AvailableNodes.Should().ContainSingle(n => n.EventType == NodeEventType.Exit);
    }

    [Fact]
    public void SupportsAnExitOnlyPlaytestWithoutRelaxingTheNormalRunInvariant()
    {
        var room = MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = Draft.Cells!.Select(cell => cell! with { Encounter = false }).ToArray()
        });
        room.ContentNodeCount.Should().Be(0);
        room.Nodes.Should().ContainSingle(node => node.EventType == NodeEventType.Exit);
        Run Start(RunMode mode) => Run.StartNew(Guid.NewGuid(), "atelier", "v1", "v1", room,
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), mode: mode);

        Assert.Throws<DomainException>(() => Start(RunMode.Normal));
        Assert.Throws<DomainException>(() => Start(RunMode.DeveloperSandbox));
        Start(RunMode.DeveloperMapPlaytest).CurrentRoom.Id.Should().Be(room.Id);
    }

    [Fact]
    public void RejectsDisconnectedAnchorsAndDuplicateCells()
    {
        var disconnected = Draft with { Cells = Draft.Cells!.Where(cell => cell!.X != 2 || cell.Y != 0).ToArray() };
        var duplicate = Draft with { Cells = [.. Draft.Cells!, Draft.Cells![0]] };
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(disconnected));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(duplicate));
    }

    [Fact]
    public void RejectsSharedAnchorsBlockedDoorsAndUnsupportedValues()
    {
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Exit = Draft.Start }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Theme = "room.authored" }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, new(0, 1, 0, true, true)]
        }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, new(0, 1, 4, false, false)]
        }));
    }

    [Fact]
    public void MissingThemeFallsBackToThreshold()
    {
        var room = MapPlaytestRoomFactory.Build(Draft with { Theme = null });
        room.RoomType.Should().Be(RoomType.Threshold);
        room.Theme.Should().Be("Threshold");
    }

    [Fact]
    public void RejectsUnknownVisualsAndMoreThanOneEncounter()
    {
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, new(0, 1, 0, false, false, Surface: "none")]
        }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, new(0, 1, 0, false, false, Decor: "npc")]
        }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, new(0, 1, 0, false, false, Encounter: true)]
        }));
    }

    [Fact]
    public void RejectsUnsupportedDimensionsNamesAndMissingAnchors()
    {
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Name = "  " }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Name = new string('a', 61) }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Width = 3 }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Height = 27 }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Start = null }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Exit = null }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Cells = [] }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = Enumerable.Repeat<MapPlaytestCell?>(new(0, 0, 0, false, false), 17).ToArray()
        }));
    }

    [Fact]
    public void RejectsInvalidCellsAndNonWalkableAnchors()
    {
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, null]
        }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = [.. Draft.Cells!, new(4, 1, 0, false, false)]
        }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Start = new(-1, 0) }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with { Exit = new(0, 3) }));
        Assert.Throws<DomainException>(() => MapPlaytestRoomFactory.Build(Draft with
        {
            Cells = Draft.Cells!.Select(cell => cell! with { Encounter = false })
                .Append(new(0, 1, 0, true, false, Encounter: true)).ToArray()
        }));
    }
}
