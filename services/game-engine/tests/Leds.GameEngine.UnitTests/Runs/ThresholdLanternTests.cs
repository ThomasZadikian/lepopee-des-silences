using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.UseThresholdLantern;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class ThresholdLanternTests
{
    [Fact]
    public void ChargesAreOptionalAndCanOnlyBePreparedOnceBeforeDeparting()
    {
        var run = TestGameEngineFactory.CreateRun();
        RunDto.FromDomain(run).ThresholdLantern.Should().BeNull();
        run.PrepareThresholdLantern();
        var dto = RunDto.FromDomain(run);
        dto.ThresholdLantern!.ChargesRemaining.Should().Be(1);
        dto.ThresholdLantern.EligibleBranchNodeIds.Should()
            .BeEquivalentTo(run.CurrentRoom.AvailableNodes.Select(node => node.Id.Value));
        dto.ActiveModifiers.Should().BeNull();
        run.Invoking(value => value.PrepareThresholdLantern()).Should().Throw<DomainException>();
        TestGameEngineFactory.CreateRun(mode: RunMode.DeveloperSandbox)
            .Invoking(value => value.PrepareThresholdLantern()).Should().Throw<DomainException>();
    }

    [Fact]
    public void IlluminatingAnAvailableBranchPersistsAcrossReloadAndDoesNotAdvanceTheGraph()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.PrepareThresholdLantern();
        var room = run.CurrentRoom;
        var available = room.AvailableNodes.Select(node => node.Id.Value).ToArray();
        var branch = room.AvailableNodes.First();
        var successor = room.Nodes.Single(node => node.ParentNodeIds.Contains(branch.Id));

        run.Invoking(value => value.UseThresholdLantern(successor.Id.Value, DateTimeOffset.UtcNow))
            .Should().Throw<DomainException>();
        run.HasThresholdLanternCharge.Should().BeTrue();
        run.UseThresholdLantern(branch.Id.Value, DateTimeOffset.UtcNow);

        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var state = RunDto.FromDomain(reloaded).ThresholdLantern!;
        state.ChargesRemaining.Should().Be(0);
        state.RevealedBranchNodeId.Should().Be(branch.Id.Value);
        state.RevealedNodeIds.Should().Equal(successor.Id.Value);
        reloaded.CurrentRoom.CurrentNodeId.Should().BeNull();
        reloaded.CurrentRoom.AvailableNodes.Select(node => node.Id.Value).Should().BeEquivalentTo(available);
        reloaded.Invoking(value => value.UseThresholdLantern(available.Last(), DateTimeOffset.UtcNow))
            .Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RewindingTheFirstRoomDoesNotRemoveOrRefundTheRunCharge(bool spend)
    {
        var run = TestGameEngineFactory.CreateRun();
        run.PrepareThresholdLantern();
        var branch = run.CurrentRoom.AvailableNodes.First().Id.Value;
        if (spend)
            run.UseThresholdLantern(branch, DateTimeOffset.UtcNow);

        run.ExitMidRoom(DateTimeOffset.UtcNow);
        var lantern = RunDto.FromDomain(run).ThresholdLantern!;

        lantern.ChargesRemaining.Should().Be(spend ? 0 : 1);
        lantern.RevealedBranchNodeId.Should().Be(spend ? branch : null);
        run.CurrentRoom.CurrentNodeId.Should().BeNull();
    }

    [Fact]
    public void CannotSpendTheChargeDuringResolution()
    {
        var run = TestGameEngineFactory.CreateRun(NodeEventType.Rest);
        run.PrepareThresholdLantern();
        var branch = run.CurrentRoom.AvailableNodes.First(node => node.EventType == NodeEventType.Rest);
        run.SelectNode(branch.Id.Value);
        run.Invoking(value => value.UseThresholdLantern(branch.Id.Value, DateTimeOffset.UtcNow))
            .Should().Throw<DomainException>();
        run.HasThresholdLanternCharge.Should().BeTrue();
    }

    [Fact]
    public async Task InvalidBranchOrForeignOwnerCannotSpendTheCharge()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.PrepareThresholdLantern();
        var repo = new Mock<IRunRepository>();
        repo.Setup(repository => repository.GetByIdAsync(run.Id, CancellationToken.None)).ReturnsAsync(run);
        var clock = new Mock<IClock>();
        clock.SetupGet(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var handler = new UseThresholdLanternCommandHandler(repo.Object, clock.Object);

        var foreign = new UseThresholdLanternCommand(run.Id.Value,
            run.CurrentRoom.AvailableNodes.First().Id.Value, Guid.NewGuid());
        await handler.Invoking(value => value.Handle(foreign, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>();

        var badNode = foreign with { PlayerId = run.PlayerId, NodeId = Guid.NewGuid() };
        await handler.Invoking(value => value.Handle(badNode, CancellationToken.None))
            .Should().ThrowAsync<ConflictException>();
        run.HasThresholdLanternCharge.Should().BeTrue();
        repo.Verify(repository => repository.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
