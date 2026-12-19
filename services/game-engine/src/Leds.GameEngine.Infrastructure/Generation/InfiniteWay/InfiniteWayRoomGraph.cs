using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Events;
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

    private const int HallSteps = 8;
    private const int PalierSteps = 5;
    internal const string PalierLeftKey = "room.couloirs";
    internal const string PalierRightKey = "room.meditation";
    private static readonly int[] HallEntrances = [1, 3, 7, 9];
    private static readonly int[] HallForkLanes = [0, 2, 3, 4, 6, 7, 8, 10];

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
                destinations.FirstOrDefault(destination => destination.Key == Room.PalierCatalogKey),
                includeCrackedTray: depth == 0 && !training);
        if (isPalier && !training)
            return CreatePalier(depth, type, theme, boss, profile, stream, destinations);

        var opening = new List<MapNode>();
        var middle = new List<MapNode>();
        var last = new List<MapNode>();
        var restPlaced = false;

        MapNode Event(NodeEventType eventType, int row, int x, IReadOnlyCollection<NodeId> parents)
        {
            eventType = !training && eventType == NodeEventType.Merchant
                ? NodeEventType.Combat : CampaignCombatEvent.Normalize(eventType);
            // The authored testing gallery deliberately keeps multiple resting scenarios.
            if (!training && eventType == NodeEventType.Rest)
            {
                if (restPlaced)
                    eventType = NodeEventType.Combat;
                else
                    restPlaced = true;
            }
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
                opening.Add(Event(kind, 0, 2 + i * 2, []));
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
            exitDestinationRoomKey: destination.Key, exitDestinationDisplayName: destination.DisplayName)).ToList();
        if (exits.Count == 0)
            exits.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", exitRow, 5, exitParents, exitDestinationDisplayName: "Poursuivre"));

        return Room.Create(depth, type, theme, boss, [.. opening, .. middle,
            .. (training ? last : depthExtension), .. (training ? depthExtension : last), .. exits]);
    }

    private static NodeId[] CampaignParents(IReadOnlyList<MapNode> previous, int slot) =>
        previous.Where((_, j) => (slot - j % 3 + 3) % 3 < 2)
            .Select(node => node.Id).ToArray();

    private static Room CreateHall(int depth, RoomType type, string theme, RoomTypeGenerationProfile profile, Random stream, CatalogRoomDefinition? destination, bool includeCrackedTray)
    {
        var forkRow = stream.Next(1, 4);
        var restIndex = stream.Next(HallForkLanes.Length);
        // Keep the rest and its combat sibling untouched. When the late fork is
        // at step four, place the encounter on the right-hand route at step three.
        var encounterRow = Math.Min(2, forkRow);
        var encounterIndex = encounterRow == forkRow && restIndex >= HallForkLanes.Length - 2
            ? HallForkLanes.Length - 3 : encounterRow == forkRow ? HallForkLanes.Length - 1 : HallEntrances.Length - 1;
        var all = new List<MapNode>();
        MapNode[] previous = [];
        for (var row = 0; row < HallSteps; row++)
        {
            // Four departures, one split per departure; later ranks merge without
            // creating new routes or using eight choices on the same turn.
            int[] lanes = row == forkRow ? HallForkLanes : row switch
            {
                // Keep the side-door slots 1/7/9 free wherever a branch can end.
                4 => [0, 3, 6, 10],
                5 or 6 or 7 => [3, 6],
                _ => HallEntrances,
            };
            var current = new MapNode[lanes.Length];
            for (var index = 0; index < lanes.Length; index++)
            {
                NodeId[] parents = row switch
                {
                    0 => [],
                    _ when row == forkRow => [previous[index / 2].Id],
                    _ when previous.Length > lanes.Length => previous
                        .Skip(index * (previous.Length / lanes.Length)).Take(previous.Length / lanes.Length)
                        .Select(parent => parent.Id).ToArray(),
                    _ => [previous[index].Id],
                };
                var kind = row == forkRow && index == restIndex ? NodeEventType.Rest : NodeEventType.Combat;
                var generated = CreateEvent(kind, row, lanes[index], parents, profile, stream);
                // Preserve the generator draw stream and the original graph edges.
                current[index] = includeCrackedTray && row == encounterRow && index == encounterIndex
                    ? MapNode.Create(NodeEventType.Memory, 0, HallCrackedTray.NodeKey, row, lanes[index], parents)
                    : generated;
            }
            all.AddRange(current);
            previous = current;
        }

        all.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", HallSteps, Room.HallMainExitLane, previous.Select(node => node.Id).ToArray(),
            exitDestinationRoomKey: destination?.Key ?? Room.HallCatalogKey,
            exitDestinationDisplayName: destination?.DisplayName ?? "Retour au Hall"));

        // The three physical doors are always visible in the client. Only the
        // sampled doors are graph exits; no locked decorative door can be used.
        var sideDoors = new List<(int Lane, string Name)>
        {
            (Room.HallBasementExitLane, "Sous-sol"),
            (Room.HallTurtleExitLane, "Salle de la tortue"),
            (Room.HallEmotionsExitLane, "Salle des émotions"),
        };
        // Each side door branches from an intermediate rank; continuing on the
        // main path is always an option. Prefer its own side of the current rank.
        var branchParents = all.Where(node => node.EventType != NodeEventType.Exit && node.Row >= 3 && node.Row < HallSteps - 1)
            .GroupBy(node => node.Row).Select(row => row.ToArray()).ToArray();
        var usedBranchParents = new HashSet<NodeId>();
        var sideCount = stream.Next(1, sideDoors.Count + 1);
        for (var i = 0; i < sideCount; i++)
        {
            var index = stream.Next(sideDoors.Count);
            var (lane, name) = sideDoors[index];
            sideDoors.RemoveAt(index);
            var candidates = branchParents[stream.Next(branchParents.Length)];
            var parent = candidates.OrderBy(node => usedBranchParents.Contains(node.Id))
                .ThenBy(node => Math.Abs(node.Lane - lane)).First();
            usedBranchParents.Add(parent.Id);
            all.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", parent.Row + 1, lane, [parent.Id],
                exitDestinationRoomKey: Room.HallCatalogKey, exitDestinationDisplayName: name));
        }
        // The scripted guardian belongs to the main exit only.
        return Room.Create(depth, type, theme, null, all);
    }

    private static Room CreatePalier(int depth, RoomType type, string theme, RoomBossProfile? boss,
        RoomTypeGenerationProfile profile, Random stream, IReadOnlyList<CatalogRoomDefinition> destinations)
    {
        const int left = 2, centre = 5, right = 8;
        (int Lane, int Row) restPosition = stream.Next(2) == 0 ? (left, 0) : (right, 2);
        var all = new List<MapNode>();
        var endings = new Dictionary<int, NodeId>();
        foreach (var lane in new[] { left, centre, right })
        {
            NodeId[] parents = [];
            for (var row = 0; row < PalierSteps; row++)
            {
                var kind = (lane, row) switch
                {
                    var position when position == restPosition => NodeEventType.Rest,
                    (centre, _) when row == PalierSteps - 1 && boss is not null => NodeEventType.RoomBoss,
                    _ => NodeEventType.Combat,
                };
                var node = CreateEvent(kind, row, lane, parents, profile, stream);
                all.Add(node);
                parents = [node.Id];
            }
            endings[lane] = parents[0];
        }

        var fallback = new List<NodeId>();
        bool AddDoor(int lane, string key)
        {
            var destination = destinations.FirstOrDefault(candidate => candidate.Key == key);
            if (destination is null)
            {
                fallback.Add(endings[lane]);
                return false;
            }
            all.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", PalierSteps, lane, [endings[lane], endings[centre]],
                exitDestinationRoomKey: destination.Key, exitDestinationDisplayName: destination.DisplayName));
            return true;
        }

        var hasLeftDoor = AddDoor(left, PalierLeftKey);
        var hasRightDoor = AddDoor(right, PalierRightKey);
        // The temporary Hall return keeps unpublished side routes playable
        // without granting access to the opposite physical door.
        if (!hasLeftDoor && !hasRightDoor) fallback.Add(endings[centre]);
        if (!hasLeftDoor || !hasRightDoor)
            all.Add(MapNode.Create(NodeEventType.Exit, 0, "exit", PalierSteps, centre, fallback,
                exitDestinationRoomKey: Room.HallCatalogKey, exitDestinationDisplayName: "Retour au Hall"));
        return Room.Create(depth, type, theme, boss, all);
    }

    private static MapNode CreateEvent(NodeEventType kind, int row, int lane, IReadOnlyCollection<NodeId> parents,
        RoomTypeGenerationProfile profile, Random stream)
    {
        var risk = MapNode.IsCombatFlavored(kind) ? 0 : stream.Next(profile.RiskMin, profile.RiskMax);
        return MapNode.Create(kind, risk, NodeGenerationHeuristics.PickRewardProfile(kind, profile, stream),
            row, lane, parents, isBoss: kind == NodeEventType.RoomBoss);
    }
}
