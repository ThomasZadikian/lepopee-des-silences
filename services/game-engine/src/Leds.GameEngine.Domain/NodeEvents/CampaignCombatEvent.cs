namespace Leds.GameEngine.Domain.Nodes;

public static class CampaignCombatEvent
{
    /// <summary>Rarity belongs to spawned enemies, not the event that opens their fight.</summary>
    public static NodeEventType Normalize(NodeEventType eventType) =>
        eventType is NodeEventType.Elite or NodeEventType.Rare ? NodeEventType.Combat : eventType;
}
