using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.RoomMaps;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;

namespace Leds.GameEngine.Infrastructure.Generation.InfiniteWay;

/// <summary>Génère le graphe des événements et sorties d’une pièce.</summary>
public static class InfiniteWayRoomGraph
{
    private static readonly NodeEventType[] DefaultEntry =
        [NodeEventType.Npc, NodeEventType.Item, NodeEventType.Memory, NodeEventType.Rest];

    // Hall authors the opportunities visible after each entry without creating new event rules.
    private static readonly (NodeEventType Entry, NodeEventType Left, NodeEventType Right)[] HallBranches =
    [
        (NodeEventType.Npc, NodeEventType.Rest, NodeEventType.Merchant),
        (NodeEventType.Item, NodeEventType.Merchant, NodeEventType.Npc),
        (NodeEventType.Memory, NodeEventType.Npc, NodeEventType.Item),
        (NodeEventType.Rest, NodeEventType.Item, NodeEventType.Combat),
        (NodeEventType.Merchant, NodeEventType.Npc, NodeEventType.Combat),
        (NodeEventType.Combat, NodeEventType.Rest, NodeEventType.Item),
    ];
    // La première entrée reste un Combat standard pour le lanceur de scénarios.
    private static readonly (NodeEventType Entry, NodeEventType Left, NodeEventType Right)[] TrainingBranches =
    [
        (NodeEventType.Combat, NodeEventType.Rest, NodeEventType.Item),
        (NodeEventType.Npc, NodeEventType.Rest, NodeEventType.Merchant),
        (NodeEventType.Item, NodeEventType.Merchant, NodeEventType.Npc),
        (NodeEventType.Rest, NodeEventType.Item, NodeEventType.Combat),
        (NodeEventType.Merchant, NodeEventType.Npc, NodeEventType.Combat),
        (NodeEventType.Memory, NodeEventType.Npc, NodeEventType.Item),
    ];
    private static readonly NodeEventType[] TrainingLast = [NodeEventType.Memory, NodeEventType.Combat, NodeEventType.Rest];

    private static readonly NodeEventType[] HallMiddle = [NodeEventType.Rest, NodeEventType.Merchant, NodeEventType.Npc, NodeEventType.Item, NodeEventType.Combat];
    private static readonly NodeEventType[] HallLast = [NodeEventType.Memory, NodeEventType.Curse, NodeEventType.Combat];

    public static Room Create(
        int depth, RoomType type, string theme, bool isHall, RoomBossProfile? boss,
        RoomTypeGenerationProfile profile, Random stream, IReadOnlyList<CatalogRoomDefinition> destinations,
        bool training = false)
    {
        var opening = new List<MapNode>();
        var middle = new List<MapNode>();
        var last = new List<MapNode>();

        // One optional rest on a middle row and one on the landing. A single
        // rest per row keeps a combat available from every incoming branch.
        var restRow = isHall ? stream.Next(1, 4) : -1;
        var restIndex = restRow switch
        {
            1 => stream.Next(HallMiddle.Length),
            2 => stream.Next(HallLast.Length - (boss is null ? 0 : 1)),
            3 => stream.Next(4),
            _ => -1,
        };
        // Leave the boss slot untouched when a Hall profile provides one.
        if (restRow == 2 && boss is not null && restIndex >= 1)
            restIndex++;
        var landingRestIndex = isHall ? stream.Next(4) : -1;

        bool IsHallRest(int row, int index) => row == restRow && index == restIndex
            || row == 4 && index == landingRestIndex;

        MapNode Event(NodeEventType eventType, int row, int x, IReadOnlyCollection<NodeId> parents, bool hallRest = false)
        {
            // The normal-run entrance counter is an interaction, not a graph node.
            eventType = isHall ? hallRest ? NodeEventType.Rest : NodeEventType.Combat
                : !training && eventType == NodeEventType.Merchant
                    ? NodeEventType.Combat : CampaignCombatEvent.Normalize(eventType);
            var risk = MapNode.IsCombatFlavored(eventType) ? 0
                : stream.Next(profile.RiskMin, profile.RiskMax);
            return MapNode.Create(eventType, risk, NodeGenerationHeuristics.PickRewardProfile(eventType, profile, stream),
                row, x, parents, isBoss: eventType == NodeEventType.RoomBoss);
        }

        NodeEventType Pick(NodeEventType fallback) =>
            NodeGenerationHeuristics.PickWeightedNodeType(profile, stream) switch
            {
                NodeEventType.Exit or NodeEventType.RoomBoss or NodeEventType.FinalBoss or NodeEventType.Law => fallback,
                var picked => picked,
            };

        if (isHall || training)
        {
            var branches = training ? TrainingBranches : HallBranches;
            for (var i = 0; i < branches.Length; i++)
                opening.Add(Event(branches[i].Entry, 0, i * 2, []));

            for (var i = 0; i < HallMiddle.Length; i++)
            {
                var eventType = HallMiddle[i];
                var parents = opening.Where((_, j) =>
                    branches[j].Left == eventType || branches[j].Right == eventType)
                    .Select(p => p.Id).ToArray();
                middle.Add(Event(eventType, 1, 1 + i * 2, parents, IsHallRest(1, i)));
            }
        }
        else
        {
            for (var i = 0; i < DefaultEntry.Length; i++)
                opening.Add(Event(Pick(DefaultEntry[i]),
                    0, 2 + i * 2, []));

            for (var i = 0; i < HallMiddle.Length; i++)
            {
                var parents = opening.Where((_, j) => (i - j + HallMiddle.Length) % HallMiddle.Length < 3)
                    .Select(p => p.Id).ToArray();
                middle.Add(Event(i == 4 ? HallMiddle[i] : Pick(HallMiddle[i]), 1, 1 + i * 2, parents));
            }
        }

        for (var i = 0; i < HallLast.Length; i++)
        {
            var parents = middle.Where((_, j) =>
                // Lorsque la malédiction cède sa place au boss du Hall, les deux branches
                // qui aboutiraient uniquement à des combats gardent accès au Souvenir.
                isHall && boss is not null && j % 3 == 1
                    ? i != 1
                    : (i - j % 3 + 3) % 3 < 2).Select(p => p.Id).ToArray();
            var eventType = training ? TrainingLast[i] : boss is not null && i == 1
                ? NodeEventType.RoomBoss : isHall ? HallLast[i] : Pick(HallLast[i]);
            last.Add(Event(eventType, 2, 2 + i * 3, parents, IsHallRest(2, i)));
        }

        var exitRow = 3;
        var exitSources = last;
        var depthExtension = new List<MapNode>();
        if (isHall || training)
        {
            // Les deux derniers paliers prolongent les embranchements existants. Un choix
            // pacifique reste possible depuis chaque nœud, même en sortant d'un combat.
            var gallery = new[]
            {
                Event(NodeEventType.Rest, 3, 1, [last[0].Id, last[2].Id], IsHallRest(3, 0)),
                Event(NodeEventType.Item, 3, 3, [last[0].Id, last[1].Id], IsHallRest(3, 1)),
                Event(NodeEventType.Npc, 3, 7, [last[1].Id], IsHallRest(3, 2)),
                Event(NodeEventType.Combat, 3, 9, [last[2].Id], IsHallRest(3, 3))
            };
            var landing = new List<MapNode>
            {
                Event(NodeEventType.Memory, 4, 1, [gallery[0].Id, gallery[1].Id], IsHallRest(4, 0)),
                Event(NodeEventType.Rest, 4, 3, [gallery[2].Id, gallery[3].Id], IsHallRest(4, 1)),
                Event(NodeEventType.Merchant, 4, 7, [gallery[0].Id, gallery[1].Id, gallery[2].Id], IsHallRest(4, 2)),
                Event(NodeEventType.Combat, 4, 9, [gallery[3].Id], IsHallRest(4, 3))
            };
            depthExtension.AddRange(gallery);
            depthExtension.AddRange(landing);
            exitSources = landing;
            exitRow = 5;
        }

        var exitParents = exitSources.Select(node => node.Id).ToArray();
        var exits = isHall
            ? new List<MapNode> { MapNode.Create(NodeEventType.Exit, 0, "exit", exitRow, 5, exitParents,
                exitDestinationRoomKey: Room.HallCatalogKey, exitDestinationDisplayName: "Retour au Hall") }
            : destinations.Take(3).Select((destination, i) => MapNode.Create(NodeEventType.Exit, 0,
            "exit", exitRow, destinations.Count == 1 ? 5 : 2 + i * 3, exitParents,
            exitDestinationRoomKey: destination.Key, exitDestinationDisplayName: destination.DisplayName)).ToList();
        if (exits.Count == 0)
            exits.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", exitRow, 5, exitParents, exitDestinationDisplayName: "Poursuivre"));

        return Room.Create(depth, type, theme, isHall ? null : boss, [.. opening, .. middle, .. last, .. depthExtension, .. exits]);
    }
}
