using FluentAssertions;
using Leds.Catalog.Application.Npcs.Definitions.Dtos;
using Leds.Catalog.Domain.Npcs;

namespace Leds.Catalog.UnitTests.Domain.Npcs;

public sealed class RetiredDialogueFieldsTests
{
    [Fact]
    public void Choices_ShouldKeepFlagsAndNeutralOutcomes_WithoutReputationOrWoundMechanics()
    {
        var choice = new NpcDialogueChoice("ask", "Demander",
            [new(DialogueRequirementKind.FlagPresent, "met"),
                new(DialogueRequirementKind.RelationshipScoreAtLeast),
                new(DialogueRequirementKind.WoundStateAtLeast)],
            [new(ConsequenceKind.PersistReputationMilestone, MemoryFlag: "asked"),
                new(ConsequenceKind.Narrative, WhenWoundState: WoundState.Rompu, NarrativeFragmentKey: "rupture"),
                new(ConsequenceKind.Narrative, WhenWoundState: WoundState.Latent, NarrativeFragmentKey: "ordinary"),
                new(ConsequenceKind.AdjustRelationship, RelationshipDelta: 1),
                new(ConsequenceKind.ArmWound, WoundKey: "injury")],
            "answer");

        var dto = NpcDialogueChoiceDto.FromDomain(choice);

        dto.Requirements.Should().ContainSingle(x => x.Kind == "FlagPresent" && x.FlagKey == "met");
        dto.Requirements.Should().HaveCount(1);
        dto.Consequences.Should().HaveCount(2);
        dto.Consequences.Should().Contain(x => x.Kind == "SetMemoryFlag" && x.MemoryFlag == "asked");
        dto.Consequences.Should().Contain(x => x.Kind == "Narrative" && x.NarrativeFragmentKey == "ordinary");
        dto.NextNodeKey.Should().Be("answer");
    }
}
