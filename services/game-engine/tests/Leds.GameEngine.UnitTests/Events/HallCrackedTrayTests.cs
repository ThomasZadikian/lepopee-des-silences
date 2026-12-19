using FluentAssertions;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Events;

public sealed class HallCrackedTrayTests
{
    [Theory]
    [InlineData("help", 3)]
    [InlineData("watch", 2)]
    [InlineData("report", 2)]
    [InlineData("pass", 0)]
    [InlineData("ask", 0)]
    public void TheCurrentEventRequiresExactlyOneChoiceAndRestoresItsReply(string id, int effects)
    {
        var node = MapNode.Rehydrate(NodeId.New(), NodeEventType.Memory, 1, 1,
            0, HallCrackedTray.NodeKey, [], isBoss: false, state: NodeState.Resolved, chosenEventOptionId: null);
        var requirement = new CurrentEventChoiceRequirementResolver([]);
        requirement.RequiresChoice(node).Should().BeTrue();
        var initial = ResolvedNodeEventOutcomeDto.FromResult(node, HallCrackedTray.Describe(node));
        initial.PrimaryEventType.Should().Be("Memory");
        initial.RequiresPlayerChoice.Should().BeTrue();
        initial.Choices.Select(choice => choice.ChoiceId).Should().Equal("help", "watch", "report", "pass");
        initial.Choices.Select(choice => choice.Label).Should().Equal("L’aider discrètement",
            "La regarder sans rien dire", "Prévenir le Majordome", "Ignorer la rencontre");
        initial.Choices.Single(choice => choice.ChoiceId == "help").ConsequencePreview.Should()
            .Contain("50 Éclats du Palais au Palier").And.Contain("+2 %");
        initial.Choices.Single(choice => choice.ChoiceId == "watch").ConsequencePreview.Should()
            .Contain("25 Éclats du Palais au Palier").And.Contain("s’il est rencontré");
        initial.NarrativeFragments.Single().Text.Should().Contain("enveloppe");

        var answer = HallCrackedTray.Choose(id);
        answer.Accepted.Should().BeTrue();
        answer.EncounterCompleted.Should().BeTrue();
        answer.AppliedEffects.Should().HaveCount(effects);

        node.ChooseEventOption(answer.ChoiceId);
        var resumed = HallCrackedTray.Describe(node);
        resumed.RequiresPlayerChoice.Should().BeFalse();
        resumed.Choices.Should().BeEmpty();
        resumed.NarrativeFragments.Should().Equal(answer.NarrativeFragments);
        resumed.Description.Should().Be(answer.Message);
    }

    [Fact]
    public void WatchUsesTheAuthoredLineAndPromisesNoGuaranteedFight()
    {
        var choice = HallCrackedTray.Choose("watch");
        choice.NarrativeFragments.Single().Text.Should().Be(
            "Le Majordome et ses satanées politesses. Et dire qu’il suffit de les lui rendre pour ne pas subir ses frappes entièrement.");
        choice.Message.Should().Contain("Si tu rencontres le Majordome");
        choice.AppliedEffects!.Should().Contain(effect => effect.Kind == "palace-shards-deferred" && effect.Amount == HallCrackedTrayEffects.WatchPalaceShards);
    }

    [Theory]
    [InlineData("help", HallCrackedTrayEffects.Help, 50, 2, false, false)]
    [InlineData("watch", HallCrackedTrayEffects.Watch, 25, 0, true, false)]
    [InlineData("report", HallCrackedTrayEffects.Report, 0, 0, false, true)]
    [InlineData("pass", null, 0, 0, false, false)]
    [InlineData("ask", null, 0, 0, false, false)]
    public void OnlyTheRecordedChoiceContributesADeferredOrCombatBenefit(
        string choice, string? marker, int shards, int damage, bool butler, bool escort)
    {
        var run = TestGameEngineFactory.CreateRun();
        var node = MapNode.Rehydrate(NodeId.New(), NodeEventType.Memory, 1, 1, 0, HallCrackedTray.NodeKey,
            [], isBoss: false, state: NodeState.Resolved, chosenEventOptionId: choice);
        HallCrackedTray.RecordChoice(run, node);
        HallCrackedTray.RecordChoice(run, node);

        run.MemoryFragments.Should().Equal(marker is null ? [] : new[] { marker });
        HallCrackedTrayEffects.DeferredPalaceShards(run).Should().Be(shards);
        var benefits = HallCrackedTrayBenefitsDto.FromDomain(run);
        if (marker is null) benefits.Should().BeNull();
        else benefits.Should().Be(new HallCrackedTrayBenefitsDto(shards, damage, butler, escort));

        run.AddMemoryFragment("hall.cracked-tray.passage-confirmed");
        run.AddMemoryFragment(HallCrackedTrayEffects.WatchConsumed);
        run.AddMemoryFragment(HallCrackedTrayEffects.ReportConsumed);
        benefits = HallCrackedTrayBenefitsDto.FromDomain(run);

        // A confirmed handoff clears what is owed, but never removes the past choice
        // or the rest-of-traversal damage modifier.
        if (damage > 0) benefits.Should().Be(new HallCrackedTrayBenefitsDto(0, damage, false, false));
        else benefits.Should().BeNull();
        HallCrackedTrayEffects.DeferredPalaceShards(run).Should().Be(shards);
    }

    [Fact]
    public void ReportCarriesTheTwoSpeakersAndThePersistentNegativeFact()
    {
        var answer = HallCrackedTray.Choose("report");
        answer.NarrativeFragments.Select(line => line.Speaker).Should().Equal("Le Majordome", "La servante");
        answer.AppliedEffects!.Should().Contain(effect => effect.Kind == "servant-negative-memory");
        answer.AppliedEffects!.Should().NotContain(effect => effect.Kind == "palace-shards-deferred");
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
