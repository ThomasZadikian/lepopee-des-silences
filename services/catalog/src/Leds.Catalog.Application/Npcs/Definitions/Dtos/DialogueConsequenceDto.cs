using Leds.Catalog.Domain.Npcs;

namespace Leds.Catalog.Application.Npcs.Definitions.Dtos;

public sealed record DialogueConsequenceDto(
    string Kind,
    string? NarrativeFragmentKey,
    string? RewardCursePoolKey,
    string? EncounterKey,
    string? MemoryFlag,
    string? OfferingKey,
    IReadOnlyCollection<DialogueConsequenceDto>? OnWin,
    IReadOnlyCollection<DialogueConsequenceDto>? OnFlee,
    IReadOnlyCollection<DialogueConsequenceDto>? OnLose)
{
    // Old authored graphs remain readable. Only their neutral dialogue and quest flags are published.
    internal static DialogueConsequenceDto[] FromDomainList(IEnumerable<DialogueConsequence> consequences) =>
        consequences
            .Where(c => c.Kind is not (ConsequenceKind.AdjustRelationship or ConsequenceKind.ArmWound or ConsequenceKind.SootheWound)
                && c.WhenWoundState is null or WoundState.Latent)
            .Select(c => new DialogueConsequenceDto(
                (c.Kind == ConsequenceKind.PersistReputationMilestone ? ConsequenceKind.SetMemoryFlag : c.Kind).ToString(),
                c.NarrativeFragmentKey, c.RewardCursePoolKey, c.EncounterKey, c.MemoryFlag, c.OfferingKey,
                c.OnWin is null ? null : FromDomainList(c.OnWin),
                c.OnFlee is null ? null : FromDomainList(c.OnFlee),
                c.OnLose is null ? null : FromDomainList(c.OnLose)))
            .ToArray();
}
