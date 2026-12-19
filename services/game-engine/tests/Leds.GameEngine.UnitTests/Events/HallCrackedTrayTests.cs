using FluentAssertions;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Domain.Nodes;

namespace Leds.GameEngine.UnitTests.Events;

public sealed class HallCrackedTrayTests
{
    [Theory]
    [InlineData("help")]
    [InlineData("ask")]
    [InlineData("report")]
    [InlineData("pass")]
    public void TheCurrentEventRequiresExactlyOneChoiceAndRestoresItsReply(string id)
    {
        var node = MapNode.Rehydrate(NodeId.New(), NodeEventType.Memory, 1, 1,
            0, HallCrackedTray.NodeKey, [], isBoss: false, state: NodeState.Resolved, chosenEventOptionId: null);
        var requirement = new CurrentEventChoiceRequirementResolver([]);
        requirement.RequiresChoice(node).Should().BeTrue();
        var initial = ResolvedNodeEventOutcomeDto.FromResult(node, HallCrackedTray.Describe(node));
        initial.PrimaryEventType.Should().Be("Memory");
        initial.RequiresPlayerChoice.Should().BeTrue();
        initial.Choices.Select(choice => choice.ChoiceId).Should().Equal("help", "ask", "report", "pass");

        var answer = HallCrackedTray.Choose(id);
        answer.Accepted.Should().BeTrue();
        answer.EncounterCompleted.Should().BeTrue();
        answer.AppliedEffects.Should().BeEmpty();

        node.ChooseEventOption(answer.ChoiceId);
        var resumed = HallCrackedTray.Describe(node);
        resumed.RequiresPlayerChoice.Should().BeFalse();
        resumed.Choices.Should().BeEmpty();
        resumed.NarrativeFragments.Should().Equal(answer.NarrativeFragments);
    }

    [Fact]
    public void UnknownChoiceDoesNotFinishTheEncounter()
    {
        var answer = HallCrackedTray.Choose("trade");
        answer.Accepted.Should().BeFalse();
        answer.EncounterCompleted.Should().BeFalse();
        answer.AppliedEffects.Should().BeEmpty();
    }
}
