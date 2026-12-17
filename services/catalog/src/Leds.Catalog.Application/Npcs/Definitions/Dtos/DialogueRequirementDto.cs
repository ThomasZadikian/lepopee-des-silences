using Leds.Catalog.Domain.Npcs;

namespace Leds.Catalog.Application.Npcs.Definitions.Dtos;

public sealed record DialogueRequirementDto(string Kind, string? FlagKey)
{
    internal static DialogueRequirementDto[] FromDomainList(IEnumerable<DialogueRequirement> requirements) =>
        requirements
            .Where(r => r.Kind is not (DialogueRequirementKind.WoundStateAtLeast or DialogueRequirementKind.RelationshipScoreAtLeast))
            .Select(r => new DialogueRequirementDto(r.Kind.ToString(), r.FlagKey))
            .ToArray();
}
