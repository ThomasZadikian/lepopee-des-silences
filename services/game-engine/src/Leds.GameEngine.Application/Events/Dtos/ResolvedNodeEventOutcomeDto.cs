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
        var eventType = CampaignCombatEvent.Normalize(node.EventType).ToString();
        return new ResolvedNodeEventOutcomeDto(
            node.Id.Value,
            new[] { eventType },
            eventType,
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