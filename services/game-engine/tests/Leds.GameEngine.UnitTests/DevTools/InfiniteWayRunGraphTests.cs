using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Selection;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Xunit;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class InfiniteWayRunGraphTests
{
    [Theory]
    [InlineData(true, 8, 8)]
    [InlineData(false, 8, null)]
    public void CampaignRoutesHaveTheAuthoredLength(bool isHall, int steps, int? routeCount)
    {
        foreach (var seed in Enumerable.Range(0, 60))
        {
            var room = Create(isHall: isHall, seed: seed);
            var routes = new Dictionary<NodeId, (int Min, int Max, int Count)>();
            foreach (var node in room.Nodes.OrderBy(node => node.Row))
            {
                if (node.EventType == NodeEventType.Exit)
                {
                    Assert.NotEmpty(node.ParentNodeIds);
                    var side = isHall && node.Lane != Room.HallMainExitLane;
                    if (side) Assert.InRange(node.Row, 4, 7);
                    var requiredSteps = side ? node.Row : steps;
                    Assert.Equal(requiredSteps, node.ParentNodeIds.Min(parent => routes[parent].Min));
                    Assert.Equal(requiredSteps, node.ParentNodeIds.Max(parent => routes[parent].Max));
                    if (!side && routeCount is { } count)
                        Assert.Equal(count, node.ParentNodeIds.Sum(parent => routes[parent].Count));
                    continue;
                }

                if (node.Row > 0) Assert.NotEmpty(node.ParentNodeIds);
                routes[node.Id] = node.ParentNodeIds.Count == 0 ? (1, 1, 1) :
                    (1 + node.ParentNodeIds.Min(parent => routes[parent].Min),
                     1 + node.ParentNodeIds.Max(parent => routes[parent].Max),
                     node.ParentNodeIds.Sum(parent => routes[parent].Count));
                Assert.Contains(room.Nodes, next => next.ParentNodeIds.Contains(node.Id));
            }
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void CampaignGeneratesAtMostOneRestPerRoom(bool isHall, bool isPalier)
    {
        var restPositions = new HashSet<(int Row, int Lane)>();
        foreach (var seed in Enumerable.Range(0, 100))
        {
            var room = Create(isHall: isHall, isPalier: isPalier, seed: seed);
            var rests = room.Nodes.Where(node => node.EventType == NodeEventType.Rest).ToArray();
            Assert.InRange(rests.Length, 0, 1);
            if (isHall || isPalier)
                Assert.Single(rests);
            foreach (var rest in rests)
                restPositions.Add((rest.Row, rest.Lane));
        }

        Assert.True(restPositions.Count > 1, "The cap must not freeze the placement.");
    }

    [Fact]
    public void HallExitRestRemainsSeparateAfterUsingTheGeneratedRest()
    {
        var room = Create();
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "rest-budget", Room.InfiniteWayLayout,
            "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var rest = Assert.Single(room.Nodes, node => node.EventType == NodeEventType.Rest);
        var route = new Stack<MapNode>();
        route.Push(rest);
        while (route.Peek().ParentNodeIds.Count > 0)
            route.Push(room.GetNode(Assert.Single(route.Peek().ParentNodeIds)));

        Assert.False(run.CanUseHallExitRest);
        while (route.TryPop(out var node))
        {
            run.SelectNode(node.Id.Value);
            if (node.Id == rest.Id)
                run.ResolveCurrentRest();
            else
                run.ResolveCurrentEvent();
            run.ProgressCurrentRoom();
        }

        HallExitGuardTestSetup.DefeatGuardForTraversal(run);
        Assert.True(run.CanUseHallExitRest);
        run.UseHallExitRest();
        Assert.False(run.CanUseHallExitRest);
        Assert.Contains(room.AvailableNodes, room.IsHallMainExit);
    }

    [Fact]
    public void HallPresentsFourOpeningsAndAnOptionalForkWithoutBypassingTheGuardedExit()
    {
        var room = Create(destinations: [Destination(Room.PalierCatalogKey, "Palier")]);
        Assert.Equal(4, room.AvailableNodes.Count);
        Assert.All(room.AvailableNodes, node => Assert.Equal(NodeEventType.Combat, node.EventType));
        var exit = room.Nodes.Single(node => node.EventType == NodeEventType.Exit && node.Lane == Room.HallMainExitLane);
        Assert.Equal(Room.PalierCatalogKey, exit.ExitDestinationRoomKey);
        Assert.Throws<DomainException>(() => room.SelectNode(exit.Id));
        var rest = Assert.Single(room.Nodes, node => node.EventType == NodeEventType.Rest);
        var parent = Assert.Single(rest.ParentNodeIds);
        var fork = room.Nodes.Where(node => node.ParentNodeIds.Contains(parent)).ToArray();
        Assert.Equal(2, fork.Length);
        Assert.Contains(fork, node => node.EventType == NodeEventType.Combat);
        Assert.DoesNotContain(room.Nodes, node => node.IsBoss);
        for (var row = 0; row < 8; row++)
        {
            Assert.All(room.AvailableNodes, node => Assert.Equal(row, node.Row));
            SelectFirst(room);
        }
        Assert.Contains(exit, room.AvailableNodes);
    }

    [Fact]
    public void HallAlwaysOffersTheMainDoorAndAtLeastOneReachableSecondaryDoor()
    {
        var seenCounts = new HashSet<int>();
        var possibleLanes = new Dictionary<int, string> { [1] = "Sous-sol", [7] = "Salle de la tortue", [9] = "Salle des émotions" };
        foreach (var seed in Enumerable.Range(0, 60))
        {
            var room = Create(seed: seed, destinations: [Destination(Room.PalierCatalogKey, "Palier")]);
            var exits = room.Nodes.Where(n => n.EventType == NodeEventType.Exit).ToArray();
            Assert.InRange(exits.Length, 2, 4);
            var main = Assert.Single(exits, n => n.Lane == 5);
            Assert.Equal(Room.PalierCatalogKey, main.ExitDestinationRoomKey);
            Assert.Equal(room.Nodes.Where(n => n.Row == 7 && n.EventType != NodeEventType.Exit).Select(n => n.Id).OrderBy(n => n.Value),
                main.ParentNodeIds.OrderBy(n => n.Value));
            var secondary = exits.Where(n => n.Lane != 5).ToArray();
            Assert.Equal(secondary.Length, secondary.Select(n => n.Lane).Distinct().Count());
            foreach (var door in secondary)
            {
                Assert.Equal(Room.HallCatalogKey, door.ExitDestinationRoomKey);
                Assert.Equal(possibleLanes[door.Lane], door.ExitDestinationDisplayName);
                var arrival = room.GetNode(Assert.Single(door.ParentNodeIds));
                Assert.Equal(door.Row - 1, arrival.Row);
                Assert.InRange(arrival.Row, 3, 6);
                Assert.DoesNotContain(arrival.Id, main.ParentNodeIds);
                Assert.Contains(room.Nodes, choice => choice.EventType != NodeEventType.Exit && choice.ParentNodeIds.Contains(arrival.Id));
            }
            seenCounts.Add(exits.Length);
        }
        Assert.Equal(new[] { 2, 3, 4 }, seenCounts.Order());
    }

    [Theory]
    [InlineData(2, true, true, new[] { "room.couloirs" })]
    [InlineData(5, true, true, new[] { "room.couloirs", "room.meditation" })]
    [InlineData(8, true, true, new[] { "room.meditation" })]
    [InlineData(2, false, true, new[] { Room.HallCatalogKey })]
    [InlineData(5, false, true, new[] { "room.meditation" })]
    [InlineData(8, false, true, new[] { "room.meditation" })]
    [InlineData(2, true, false, new[] { "room.couloirs" })]
    [InlineData(5, true, false, new[] { "room.couloirs" })]
    [InlineData(8, true, false, new[] { Room.HallCatalogKey })]
    [InlineData(2, false, false, new[] { Room.HallCatalogKey })]
    [InlineData(5, false, false, new[] { Room.HallCatalogKey })]
    [InlineData(8, false, false, new[] { Room.HallCatalogKey })]
    public void PalierLocksInTheChosenWayForFiveStepsAndOnlyOpensItsDoors(
        int lane, bool hasLeft, bool hasRight, string[] exitKeys)
    {
        var destinations = new List<CatalogRoomDefinition>();
        if (hasRight) destinations.Add(Destination("room.meditation", "Méditation"));
        if (hasLeft) destinations.Add(Destination("room.couloirs", "Couloirs"));
        var boss = RoomBossProfile.Create("boss.tome-ouvert", "Tome Ouvert", RoomType.Threshold, "High", "tome");
        var room = Create(isHall: false, isPalier: true, destinations: destinations, boss: boss);
        Assert.Equal(new[] { 2, 5, 8 }, room.AvailableNodes.Select(node => node.Lane).Order());
        Assert.Equal(15, room.ContentNodeCount);
        var current = room.AvailableNodes.Single(node => node.Lane == lane);
        for (var row = 0; row < 5; row++)
        {
            Assert.Equal((row, lane), (current.Row, current.Lane));
            Assert.Equal(row == 4 && lane == 5, current.EventType == NodeEventType.RoomBoss);
            Assert.All(room.Nodes.Where(node => node.EventType == NodeEventType.Exit), exit =>
                Assert.Throws<DomainException>(() => room.SelectNode(exit.Id)));
            room.SelectNode(current.Id);
            room.ResolveSelectedNodeEvent();
            room.ReturnToExploration();
            if (row < 4) current = Assert.Single(room.AvailableNodes);
        }

        Assert.All(room.AvailableNodes, node => Assert.Equal(NodeEventType.Exit, node.EventType));
        Assert.Equal(exitKeys.Order(), room.AvailableNodes.Select(node => node.ExitDestinationRoomKey).Order());
        foreach (var wrongExit in room.Nodes.Where(node => node.EventType == NodeEventType.Exit && !exitKeys.Contains(node.ExitDestinationRoomKey)))
            Assert.Throws<DomainException>(() => room.SelectNode(wrongExit.Id));
    }

    [Fact]
    public void PalierWithoutPublishedBossKeepsTheCentralRoutePlayableWithoutAFakeBoss()
    {
        var room = Create(isHall: false, isPalier: true);
        Assert.DoesNotContain(room.Nodes, node => node.EventType == NodeEventType.RoomBoss);
        Assert.Equal(NodeEventType.Combat, room.Nodes.Single(node => node.Row == 4 && node.Lane == 5).EventType);
    }

    [Fact]
    public void RestPositionsVaryBySeedWithoutMakingTheButlerOptional()
    {
        static (int Row, int Lane)[] Positions(Room room) => room.Nodes
            .Where(node => node.EventType == NodeEventType.Rest)
            .Select(node => (node.Row, node.Lane)).OrderBy(node => node.Row).ToArray();

        var seeds = Enumerable.Range(0, 60).ToArray();
        var positions = seeds.Select(seed => Positions(Create(seed: seed))).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, positions.Select(nodes => nodes[0].Row).Distinct().Order());
        Assert.True(positions.Select(nodes => nodes[0].Lane).Distinct().Count() > 1);

        foreach (var seed in seeds)
        {
            var room = Create(seed: seed);
            Assert.Equal(positions[seed], Positions(room));
            var restRows = Positions(room).Select(node => node.Row).ToHashSet();
            room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
            var run = Run.StartNew(Guid.NewGuid(), $"butler-placement-{seed}", Room.InfiniteWayLayout,
                "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            var butlerRow = Assert.Single(Enumerable.Range(1, 3), row => HallEncounterPlacement.IsButlerRow(run, room, row));
            Assert.DoesNotContain(butlerRow, restRows);
        }
    }

    [Fact]
    public void EntranceCounterDoesNotSelectANodeAndCannotBeOpenedAfterLeavingOrTrading()
    {
        var room = Create();
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "counter", Room.InfiniteWayLayout,
            "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var openings = room.AvailableNodes.Select(node => node.Id).ToArray();
        var offer = Leds.GameEngine.Domain.Rewards.RewardOfferId.New();
        Assert.True(run.CanOpenEntranceMerchant);
        run.OpenEntranceMerchant(offer);

        Assert.Equal(offer, run.PendingRewardOfferId);
        Assert.Null(room.CurrentNodeId);
        Assert.Equal(openings, room.AvailableNodes.Select(node => node.Id));
        Assert.False(run.CanOpenEntranceMerchant);
        Assert.Throws<DomainException>(() => run.SelectNode(openings[0].Value));
        run.ClearPendingRewardOffer();

        Assert.True(run.CanOpenEntranceMerchant);
        run.OpenEntranceMerchant(offer);
        run.RecordEntranceMerchantTrade();
        run.ClearPendingRewardOffer();
        Assert.False(run.CanOpenEntranceMerchant);
        Assert.Equal(openings, room.AvailableNodes.Select(node => node.Id));

        var next = Create(1);
        next.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        while (!room.AvailableNodes.Any(room.IsHallMainExit))
            SelectFirst(room);
        HallExitGuardTestSetup.DefeatGuardForTraversal(run, room.AvailableNodes.Single(room.IsHallMainExit).Id);
        run.ConfirmRoomExit(room.AvailableNodes.Single(room.IsHallMainExit).Id, next);
        Assert.True(run.CanOpenEntranceMerchant);
        run.SelectNode(next.AvailableNodes.First().Id.Value);
        Assert.False(run.CanOpenEntranceMerchant);
        Assert.Throws<DomainException>(() => run.OpenEntranceMerchant(offer));
    }

    [Fact]
    public void TheOptionalCounterCannotReplaceTheRequiredButlerEncounter()
    {
        var room = Create();
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        Run? run = null;
        for (var candidate = 0; candidate < 100; candidate++)
        {
            run = Run.StartNew(Guid.NewGuid(), $"butler-counter-{candidate}", Room.InfiniteWayLayout,
                "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            if (DeterministicSampler.NextUnitInterval(run.Seed, run.Id.Value, room.Id.Value, 3100) >= 0.8m)
                break;
            run = null;
        }

        Assert.NotNull(run);
        Assert.False(HallEncounterPlacement.IsButlerRow(run, room, 0));
        Assert.False(HallEncounterPlacement.IsButlerRow(run, room, 4));
        Assert.Single(Enumerable.Range(1, 3), row => HallEncounterPlacement.IsButlerRow(run, room, row));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void GraphSupportsOtherRoomsAndDeveloperIslandBeyondDepthTen(
        bool isHall, bool training)
    {
        var room = Create(14, isHall, training);
        var expectedOpenings = training ? 6 : 4;
        Assert.Equal(14, room.Depth);
        if (isHall)
        {
            Assert.Equal(30, room.ContentNodeCount);
            Assert.InRange(room.Nodes.Count, 32, 34);
        }
        else
        {
            Assert.Equal(training ? 23 : 28, room.Nodes.Count);
        }
        Assert.Equal(expectedOpenings, room.AvailableNodes.Count);
        Assert.Contains(room.Nodes, n => n.EventType == NodeEventType.Combat);
        if (training)
            Assert.Equal(NodeEventType.Combat, room.AvailableNodes.MinBy(node => node.Lane)!.EventType);

        var open = room.AvailableNodes.First();
        room.SelectNode(open.Id);
        room.ResetProgress();
        Assert.Null(room.CurrentNodeId);
        Assert.Equal(expectedOpenings, room.AvailableNodes.Count);
    }

    private static void SelectFirst(Room room)
    {
        room.SelectNode(room.AvailableNodes.First(n => n.EventType != NodeEventType.Exit).Id);
        room.ResolveSelectedNodeEvent();
        room.ReturnToExploration();
    }

    private static Room Create(int depth = 0, bool isHall = true, bool training = false, RoomBossProfile? boss = null,
        IReadOnlyList<CatalogRoomDefinition>? destinations = null, int seed = 11, bool isPalier = false) => InfiniteWayRoomGraph.Create(depth, RoomType.Threshold,
        "seuil", isHall, boss,
        new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Threshold),
        new Random(seed), destinations ?? [], training, isPalier);

    private static CatalogRoomDefinition Destination(string key, string displayName) =>
        new(key, displayName, "", null, "Threshold", "Common", "Threshold",
            1, 10, 1, null, null, null, null, null, false, "palais", false, false, []);
}
