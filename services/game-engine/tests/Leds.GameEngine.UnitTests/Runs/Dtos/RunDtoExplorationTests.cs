using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs.Dtos;

public sealed class RunDtoExplorationTests
{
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
