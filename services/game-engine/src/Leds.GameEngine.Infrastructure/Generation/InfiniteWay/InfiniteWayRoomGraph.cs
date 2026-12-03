using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.RoomMaps;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;

namespace Leds.GameEngine.Infrastructure.Generation.InfiniteWay;

/// <summary>Mode normal : la salle contient un graphe ; le petit terrain fixe ne sert qu’au combat.</summary>
public static class InfiniteWayRoomGraph
{
    private static readonly NodeEventType[] HallEntry = [NodeEventType.Npc, NodeEventType.Item, NodeEventType.Memory, NodeEventType.Rest];
    private static readonly NodeEventType[] HallMiddle = [NodeEventType.Rest, NodeEventType.Merchant, NodeEventType.Npc, NodeEventType.Item, NodeEventType.Combat];
    private static readonly NodeEventType[] HallLast = [NodeEventType.Memory, NodeEventType.Curse, NodeEventType.Combat];

    public static Room Create(
        int depth, RoomType type, PalaceRoomState state, string theme, bool isHall, RoomBossProfile? boss,
        RoomTypeGenerationProfile profile, Random stream, IReadOnlyList<CatalogRoomDefinition> destinations,
        bool training = false)
    {
        const int width = 11;
        const int height = 9;
        var opening = new List<MapNode>();
        var middle = new List<MapNode>();
        var last = new List<MapNode>();

        MapNode Event(NodeEventType eventType, int row, int x, IReadOnlyCollection<NodeId> parents)
        {
            var risk = eventType == NodeEventType.RoomBoss ? 85
                : eventType == NodeEventType.Combat && depth == 0 ? 14
                : stream.Next(profile.RiskMin, profile.RiskMax);
            return MapNode.Create(eventType, risk, NodeGenerationHeuristics.PickRewardProfile(eventType, profile, stream),
                row, x, parents, isBoss: eventType == NodeEventType.RoomBoss,
                combatRiskTier: NodeGenerationHeuristics.DeriveCombatRiskTier(eventType, risk));
        }

        NodeEventType Pick(NodeEventType fallback) =>
            NodeGenerationHeuristics.PickWeightedNodeType(profile, stream) switch
            {
                NodeEventType.Exit or NodeEventType.RoomBoss or NodeEventType.FinalBoss or NodeEventType.Law => fallback,
                var picked => picked,
            };

        for (var i = 0; i < HallEntry.Length; i++)
            opening.Add(Event(training && i == 0 ? NodeEventType.Combat : isHall ? HallEntry[i] : Pick(HallEntry[i]),
                0, 2 + i * 2, []));

        for (var i = 0; i < HallMiddle.Length; i++)
        {
            var parents = opening.Where((_, j) => (i - j + HallMiddle.Length) % HallMiddle.Length < 3)
                .Select(p => p.Id).ToArray();
            middle.Add(Event(isHall || i == 4 ? HallMiddle[i] : Pick(HallMiddle[i]), 1, 1 + i * 2, parents));
        }

        for (var i = 0; i < HallLast.Length; i++)
        {
            var parents = middle.Where((_, j) => (i - j % 3 + 3) % 3 < 2).Select(p => p.Id).ToArray();
            var eventType = boss is not null && i == 1
                ? NodeEventType.RoomBoss : isHall ? HallLast[i] : Pick(HallLast[i]);
            last.Add(Event(eventType, 2, 2 + i * 3, parents));
        }

        var exitParents = last.Select(node => node.Id).ToArray();
        var exits = destinations.Take(3).Select((destination, i) => MapNode.Create(NodeEventType.Exit, 0,
            "exit", 3, destinations.Count == 1 ? 5 : 2 + i * 3, exitParents,
            exitDestinationRoomKey: destination.Key, exitDestinationDisplayName: destination.DisplayName)).ToList();
        if (exits.Count == 0)
            exits.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", 3, 5, exitParents, exitDestinationDisplayName: "Poursuivre"));

        // The exploration graph does not consume, generate or expose a navigable map.
        // Keeps the existing combat geometry contract: a compact stage with two pillars and a flank.
        var relief = new int[width * height];
        for (var y = 4; y <= 6; y++)
            relief[y * width + 8] = 1;
        return Room.Create(depth, type, state, theme, boss, [.. opening, .. middle, .. last, .. exits],
            width, height, 0, 9, 1, Room.InfiniteWayLayout, "1",
            elevation: relief, obstacles: [(3, 5), (7, 5)]);
    }
}
