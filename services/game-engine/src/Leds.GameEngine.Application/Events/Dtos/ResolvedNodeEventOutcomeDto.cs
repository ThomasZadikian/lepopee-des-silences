using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Domain.Nodes;

namespace Leds.GameEngine.Application.Events.Dtos;

public sealed record ResolvedNodeEventOutcomeDto(
    Guid NodeId,
    IReadOnlyCollection<string> EventTypes,
    string PrimaryEventType,
    string ResolutionKind,
    int RiskLevel,
    string RewardProfile,
    string Title,
    string Description,
    bool RequiresPlayerChoice,
    IReadOnlyCollection<NodeEventChoiceDto> Choices,
    IReadOnlyCollection<NarrativeFragmentDto> NarrativeFragments)
{
    public static ResolvedNodeEventOutcomeDto FromResult(
        MapNode node,
        NodeEventResolutionResult result)
    {
        return new ResolvedNodeEventOutcomeDto(
            node.Id.Value,
            new[] { node.EventType.ToString() },
            node.EventType.ToString(),
            result.ResolutionKind.ToString(),
            MapNode.IsCombatFlavored(node.EventType) ? 0 : node.RiskLevel,
            node.RewardProfile,
            result.Title,
            result.Description,
            result.RequiresPlayerChoice,
            result.Choices,
            result.NarrativeFragments);
    }
}