using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs.Dtos;

public sealed class RunDtoExplorationTests
{
    [Theory]
    [InlineData(RunMode.Normal, 18)]
    [InlineData(RunMode.DeveloperSandbox, 0)]
    public void FromDomain_ProjectsTheEnemyBonusFromConfirmedRoomsOnly(RunMode mode, int expected)
    {
        static Room RoomWithExit(int depth)
        {
            var item = TestGameEngineFactory.CreateMapNode(eventType: NodeEventType.Item);
            var exit = TestGameEngineFactory.CreateMapNode(eventType: NodeEventType.Exit, row: 1,
                parentNodeIds: [item.Id]);
            return Room.Create(depth, RoomType.Threshold, "Threshold", bossProfile: null, [item, exit]);
        }

        var run = Run.StartNew(Guid.NewGuid(), "room-scaling", "test", "test", RoomWithExit(0),
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), mode: mode);
        RunDto.FromDomain(run).EnemyRoomStatBonusPercent.Should().Be(0);
        for (var depth = 1; depth <= 9; depth++)
        {
            var before = RunDto.FromDomain(run).EnemyRoomStatBonusPercent;
            run.SelectNode(run.CurrentRoom.AvailableNodes.Single().Id.Value);
            run.ResolveCurrentEvent();
            run.ProgressCurrentRoom();
            RunDto.FromDomain(run).EnemyRoomStatBonusPercent.Should().Be(before);
            run.ConfirmRoomExit(run.CurrentRoom.AvailableNodes.Single().Id, RoomWithExit(depth));
        }

        var dto = RunDto.FromDomain(run);
        dto.CurrentRoomNumber.Should().Be(10);
        dto.EnemyRoomStatBonusPercent.Should().Be(expected);
    }

    [Fact]
    public void FromDomain_ProjectsTheWholeGraphSeparatelyFromReachableNodes()
    {
        var fixture = TestGameEngineFactory.CreateRunWithTargetInitialNode(NodeEventType.Item);
        var run = fixture.Run;
        var initial = RunDto.FromDomain(run).CurrentRoom;

        initial.Nodes.Count.Should().Be(run.CurrentRoom.TotalNodeCount);
        initial.Nodes.Should().Contain(node => node.IsBoss);
        initial.AvailableNodes.Should().OnlyContain(node => node.Row == 0);

        run.SelectNode(fixture.TargetNode.Id.Value);
        run.ResolveCurrentEvent();
        run.ProgressCurrentRoom();

        var progressed = RunDto.FromDomain(run).CurrentRoom;
        progressed.Nodes.Count.Should().Be(initial.Nodes.Count);
        progressed.AvailableNodes.Should().ContainSingle()
            .Which.ParentNodeIds.Should().Contain(fixture.TargetNode.Id.Value);
    }
}
