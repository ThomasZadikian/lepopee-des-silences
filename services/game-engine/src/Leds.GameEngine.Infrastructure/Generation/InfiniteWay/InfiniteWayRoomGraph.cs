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
    public const int MinCampaignSteps = 8;

    private static readonly NodeEventType[] DefaultEntry =
        [NodeEventType.Npc, NodeEventType.Item, NodeEventType.Memory, NodeEventType.Rest];

    // Geometry only: rows reference positions, not event kinds.
    private static readonly int[][][] HallParentsByRow =
    [
        [[0, 5], [0, 1], [1, 2, 4], [2, 3, 5], [3, 4]],
        [[0, 2, 3], [0, 1, 3, 4], [1, 2, 4]],
        [[0, 2], [0, 1], [1], [2]],
        [[0, 1], [2, 3], [0, 1, 2], [3]],
        [[0, 2], [0, 1, 3], [1, 2, 3]],
        [[0, 1], [0, 2], [1, 2]],
        [[0, 1, 2], [0, 1, 2]],
    ];

    private static readonly int[][] HallLanesByRow =
    [
        [0, 2, 4, 6, 8, 10],
        [1, 3, 5, 7, 9],
        [2, 5, 8],
        [1, 3, 7, 9],
        [1, 3, 7, 9],
        [2, 5, 8],
        [1, 5, 9],
        [3, 7],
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

    private static readonly NodeEventType[] StandardMiddle = [NodeEventType.Rest, NodeEventType.Merchant, NodeEventType.Npc, NodeEventType.Item, NodeEventType.Combat];
    private static readonly NodeEventType[] StandardLast = [NodeEventType.Memory, NodeEventType.Curse, NodeEventType.Combat];

    public static Room Create(
        int depth, RoomType type, string theme, bool isHall, RoomBossProfile? boss,
        RoomTypeGenerationProfile profile, Random stream, IReadOnlyList<CatalogRoomDefinition> destinations,
        bool training = false, bool isPalier = false)
    {
        if (isHall)
            return CreateHall(depth, type, theme, profile, stream,
                depth == 0 ? destinations.FirstOrDefault(destination => destination.Key == Room.PalierCatalogKey) : null);

        var opening = new List<MapNode>();
        var middle = new List<MapNode>();
        var last = new List<MapNode>();

        MapNode Event(NodeEventType eventType, int row, int x, IReadOnlyCollection<NodeId> parents)
        {
            eventType = !training && eventType == NodeEventType.Merchant
                ? NodeEventType.Combat : CampaignCombatEvent.Normalize(eventType);
            // The archive has no authored item, curse or narrative nodes yet.
            // Reuse the campaign encounters and rests without exposing legacy
            // placeholder rewards or dialogues. Entry trade is a separate action.
            if (isPalier && eventType is not (NodeEventType.Combat or NodeEventType.Rest or NodeEventType.RoomBoss))
                eventType = NodeEventType.Combat;
            return CreateEvent(eventType, row, x, parents, profile, stream);
        }

        NodeEventType Pick(NodeEventType fallback) =>
            NodeGenerationHeuristics.PickWeightedNodeType(profile, stream) switch
            {
                NodeEventType.Exit or NodeEventType.RoomBoss or NodeEventType.FinalBoss or NodeEventType.Law => fallback,
                var picked => picked,
            };

        if (training)
        {
            var branches = TrainingBranches;
            for (var i = 0; i < branches.Length; i++)
                opening.Add(Event(branches[i].Entry, 0, i * 2, []));

            for (var i = 0; i < StandardMiddle.Length; i++)
            {
                var eventType = StandardMiddle[i];
                var parents = opening.Where((_, j) =>
                    branches[j].Left == eventType || branches[j].Right == eventType)
                    .Select(p => p.Id).ToArray();
                middle.Add(Event(eventType, 1, 1 + i * 2, parents));
            }
        }
        else
        {
            for (var i = 0; i < DefaultEntry.Length; i++)
            {
                var kind = Pick(DefaultEntry[i]);
                // Keep the optional entry rest. The first Hall passage's vitality
                // restoration is handled by the run, not by room generation.
                opening.Add(Event(isPalier && i == 0 ? NodeEventType.Rest : kind, 0, 2 + i * 2, []));
            }

            for (var i = 0; i < StandardMiddle.Length; i++)
            {
                var parents = opening.Where((_, j) => (i - j + StandardMiddle.Length) % StandardMiddle.Length < 3)
                    .Select(p => p.Id).ToArray();
                middle.Add(Event(i == 4 ? StandardMiddle[i] : Pick(StandardMiddle[i]), 1, 1 + i * 2, parents));
            }
        }

        var depthExtension = new List<MapNode>();
        IReadOnlyList<MapNode> previous = middle;
        var lastRow = training ? 2 : MinCampaignSteps - 1;
        for (var row = 2; row < lastRow; row++)
        {
            // Keep each choice connected to the previous rank. Every parent
            // has two successors, so no route can bypass a traversal stage.
            var choices = new List<MapNode>(3);
            for (var slot = 0; slot < 3; slot++)
                choices.Add(Event(slot == 0 ? NodeEventType.Combat : Pick(StandardMiddle[(row + slot) % StandardMiddle.Length]),
                    row, 2 + slot * 3, CampaignParents(previous, slot)));
            depthExtension.AddRange(choices);
            previous = choices;
        }

        for (var i = 0; i < StandardLast.Length; i++)
        {
            var eventType = training ? TrainingLast[i] : boss is not null && i == 1
                ? NodeEventType.RoomBoss : Pick(StandardLast[i]);
            last.Add(Event(eventType, lastRow, 2 + i * 3, CampaignParents(previous, i)));
        }

        var exitRow = lastRow + 1;
        var exitSources = last;
        if (training)
        {
            var gallery = new[]
            {
                Event(NodeEventType.Rest, 3, 1, [last[0].Id, last[2].Id]),
                Event(NodeEventType.Item, 3, 3, [last[0].Id, last[1].Id]),
                Event(NodeEventType.Npc, 3, 7, [last[1].Id]),
                Event(NodeEventType.Combat, 3, 9, [last[2].Id])
            };
            var landing = new List<MapNode>
            {
                Event(NodeEventType.Memory, 4, 1, [gallery[0].Id, gallery[1].Id]),
                Event(NodeEventType.Rest, 4, 3, [gallery[2].Id, gallery[3].Id]),
                Event(NodeEventType.Merchant, 4, 7, [gallery[0].Id, gallery[1].Id, gallery[2].Id]),
                Event(NodeEventType.Combat, 4, 9, [gallery[3].Id])
            };
            depthExtension.AddRange(gallery);
            depthExtension.AddRange(landing);
            exitSources = landing;
            exitRow = 5;
        }

        var exitParents = exitSources.Select(node => node.Id).ToArray();
        var exits = destinations.Take(3).Select((destination, i) => MapNode.Create(NodeEventType.Exit, 0,
            "exit", exitRow, destinations.Count == 1 ? 5 : 2 + i * 3, exitParents,
            exitDestinationRoomKey: destination.Key,
            exitDestinationDisplayName: isPalier && destination.Key == Room.HallCatalogKey
                ? "Retour au Hall" : destination.DisplayName)).ToList();
        if (exits.Count == 0)
            exits.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", exitRow, 5, exitParents, exitDestinationDisplayName: "Poursuivre"));

        return Room.Create(depth, type, theme, boss, [.. opening, .. middle,
            .. (training ? last : depthExtension), .. (training ? depthExtension : last), .. exits]);
    }

    private static NodeId[] CampaignParents(IReadOnlyList<MapNode> previous, int slot) =>
        previous.Where((_, j) => (slot - j % 3 + 3) % 3 < 2)
            .Select(node => node.Id).ToArray();

    private static Room CreateHall(int depth, RoomType type, string theme, RoomTypeGenerationProfile profile, Random stream, CatalogRoomDefinition? destination)
    {
        var restRow = stream.Next(1, 4);
        var restIndex = stream.Next(HallLanesByRow[restRow].Length);
        var all = new List<MapNode>();
        MapNode[] previous = [];
        for (var row = 0; row < HallLanesByRow.Length; row++)
        {
            var lanes = HallLanesByRow[row];
            var current = new MapNode[lanes.Length];
            for (var index = 0; index < lanes.Length; index++)
            {
                NodeId[] parents = row == 0 ? [] : HallParentsByRow[row - 1][index]
                    .Select(parent => previous[parent].Id).ToArray();
                var kind = row == restRow && index == restIndex ? NodeEventType.Rest : NodeEventType.Combat;
                current[index] = CreateEvent(kind, row, lanes[index], parents, profile, stream);
            }
            all.AddRange(current);
            previous = current;
        }

        all.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", HallLanesByRow.Length, 5, previous.Select(node => node.Id).ToArray(),
            exitDestinationRoomKey: destination?.Key ?? Room.HallCatalogKey,
            exitDestinationDisplayName: destination?.DisplayName ?? "Retour au Hall"));
        // The scripted guardian belongs to the exit, never to a graph lane.
        return Room.Create(depth, type, theme, null, all);
    }

    private static MapNode CreateEvent(NodeEventType kind, int row, int lane, IReadOnlyCollection<NodeId> parents,
        RoomTypeGenerationProfile profile, Random stream)
    {
        var risk = MapNode.IsCombatFlavored(kind) ? 0 : stream.Next(profile.RiskMin, profile.RiskMax);
        return MapNode.Create(kind, risk, NodeGenerationHeuristics.PickRewardProfile(kind, profile, stream),
            row, lane, parents, isBoss: kind == NodeEventType.RoomBoss);
    }
}
