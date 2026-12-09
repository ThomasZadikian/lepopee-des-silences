using FluentAssertions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Generation;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Generation;

public sealed class DeterministicRunGeneratorTests
{
    [Fact]
    public async Task GenerateInitialRoom_RequiresAnEntryInTheCatalog()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(
            new StubCatalogContentGateway { WorldDefinitions = [] });
        var start = () => generator.GenerateInitialRoomAsync("seed-no-world");
        await start.Should().ThrowAsync<InvalidOperationException>().WithMessage("*palais*");
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldBindTheRealEntryRoom()
    {
        var catalogGateway = new StubCatalogContentGateway
        {
            WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", "room.halldentree")],
            RoomDefinitions =
            [
                new CatalogRoomDefinition(
                    Key: "room.halldentree",
                    DisplayName: "Hall d'entrée",
                    Description: "Le hall d'entrée du Palais.",
                    NarrativeText: "Un tapis rouge et quatre piliers de marbre.",
                    RoomFamily: "Palais intérieur",
                    RoomRarity: "Epic",
                    Theme: "Welcome",
                    MinDepth: 0,
                    MaxDepth: 9,
                    BaseWeight: 1,
                    EnemyPoolKey: null,
                    RewardPoolKey: null,
                    LawPoolKey: null,
                    CursePoolKey: null,
                    BossDefinitionKey: null,
                    IsUnique: false,
                    WorldKey: "palais",
                    IsWorldEntryRoom: true,
                    TriggersStrictChain: false,
                    ReachableRoomKeys: [])
            ]
        };

        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalogGateway);

        var room = await generator.GenerateInitialRoomAsync("seed-with-world");

        room.CatalogBinding.Should().NotBeNull();
        room.CatalogBinding!.Key.Should().Be("room.halldentree");
        room.CatalogBinding!.DisplayName.Should().Be("Hall d'entrée");
        room.CatalogBinding!.NarrativeText.Should().Be("Un tapis rouge et quatre piliers de marbre.");
        room.AvailableNodes.Should().HaveCount(6);
        room.TotalNodeCount.Should().Be(23);
        room.MaxNodeDepth.Should().Be(5);
    }

    [Fact]
    public async Task HallDoorOpensANewInstanceOfTheSameRoomAndAdvancesOnlyOnce()
    {
        var catalog = GatewayWithPalaisAndDeveloperIsland();
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalog);
        var first = await generator.GenerateInitialRoomAsync("hall-loop");
        var run = Run.StartNew(Guid.NewGuid(), "hall-loop", Room.InfiniteWayLayout, generator.MarkovMatrixVersion,
            first, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

        for (var depth = 1; depth <= 3; depth++)
        {
            var old = run.CurrentRoom;
            while (old.AvailableNodes.All(n => n.EventType != NodeEventType.Exit))
            {
                var node = old.AvailableNodes.First();
                node.EventType.Should().Be(NodeEventType.Combat);
                old.SelectNode(node.Id);
                old.ResolveSelectedNodeEvent();
                old.ReturnToExploration();
            }
            var exit = old.AvailableNodes.Single();
            exit.ExitDestinationRoomKey.Should().Be(Room.HallCatalogKey);
            var definition = catalog.RoomDefinitions.Single(r => r.Key == exit.ExitDestinationRoomKey);
            var next = await generator.GenerateSpecificRoomAsync(run, definition);
            run.ConfirmRoomExit(exit.Id, next);
            run.CurrentRoomIndex.Should().Be(depth);
            run.CurrentRoom.Id.Should().NotBe(old.Id);
            run.CurrentRoom.CatalogBinding!.Key.Should().Be(Room.HallCatalogKey);
            run.Status.Should().Be(RunStatus.Active);
        }
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldAlwaysUsePalais_WhenDeveloperIslandAlsoExists()
    {
        var catalogGateway = GatewayWithPalaisAndDeveloperIsland();
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalogGateway);

        var room = await generator.GenerateInitialRoomAsync("seed-default-world");

        room.CatalogBinding!.Key.Should().Be("room.halldentree");
    }

    [Fact]
    public async Task GenerateInitialRoomForWorld_ShouldUseRequestedWorldEntryRoom()
    {
        var catalogGateway = GatewayWithPalaisAndDeveloperIsland();
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalogGateway);

        var room = await generator.GenerateInitialRoomForWorldAsync(
            "seed-developer-island",
            "developer-island");

        room.AvailableNodes.Should().Contain(node => node.EventType == NodeEventType.Combat);
        room.CatalogBinding!.Key.Should().Be("room.developer-island.hub");
        room.CatalogBinding.DisplayName.Should().Be("Île des développeurs");
        room.Nodes.Should().Contain(node =>
            node.EventType == NodeEventType.Combat && node.State == NodeState.Available,
            because: "the developer island must always expose a scenario-launchable combat node");
    }

    [Fact]
    public async Task DeveloperIsland_ShouldOfferSixDepthsAndAPlayablePeacefulCircuit()
    {
        const string entry = "room.developer-island.hub";
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(GatewayWithPalaisAndDeveloperIsland());
        var island = await generator.GenerateInitialRoomForWorldAsync("seed-developer-island", "developer-island");

        island.Nodes.GroupBy(node => node.Row).OrderBy(row => row.Key)
            .Select(row => row.Count()).Should().Equal(6, 5, 3, 4, 4, 1);
        island.AvailableNodes.OrderBy(node => node.Lane).Select(node => node.EventType)
            .Should().Equal(NodeEventType.Combat, NodeEventType.Npc, NodeEventType.Item,
                NodeEventType.Rest, NodeEventType.Merchant, NodeEventType.Memory);
        island.Nodes.Should().NotContain(node => node.EventType == NodeEventType.Elite || node.EventType == NodeEventType.Rare);
        var exit = island.Nodes.Single(node => node.EventType == NodeEventType.Exit);
        exit.ExitDestinationRoomKey.Should().Be(entry);

        var route = new[] { NodeEventType.Rest, NodeEventType.Item, NodeEventType.Memory,
            NodeEventType.Rest, NodeEventType.Memory, NodeEventType.Exit };
        MapNode? previous = null;
        for (var row = 0; row < route.Length; row++)
        {
            var next = island.Nodes.Single(node => node.Row == row && node.EventType == route[row]);
            if (previous is not null)
                next.ParentNodeIds.Should().Contain(previous.Id);
            previous = next;
        }
    }

    [Fact]
    public async Task GenerateInitialRoomForWorld_ShouldRejectBlankWorldKey()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var act = () => generator.GenerateInitialRoomForWorldAsync("seed", "   ");

        await act.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("worldKey");
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldUseInfiniteWayForCatalogRooms()
    {
        var catalogGateway = new StubCatalogContentGateway
        {
            WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", "room.jardin")],
            RoomDefinitions =
            [
                new CatalogRoomDefinition(
                    Key: "room.jardin",
                    DisplayName: "Le jardin",
                    Description: "Un jardin clos.",
                    NarrativeText: "Des fourrés et une terrasse plantée.",
                    RoomFamily: "Palais intérieur",
                    RoomRarity: "Common",
                    Theme: "Forest",
                    MinDepth: 0,
                    MaxDepth: 9,
                    BaseWeight: 1,
                    EnemyPoolKey: null,
                    RewardPoolKey: null,
                    LawPoolKey: null,
                    CursePoolKey: null,
                    BossDefinitionKey: null,
                    IsUnique: false,
                    WorldKey: "palais",
                    IsWorldEntryRoom: true,
                    TriggersStrictChain: false,
                    ReachableRoomKeys: [])
            ]
        };

        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalogGateway);

        var room = await generator.GenerateInitialRoomAsync("seed-jardin-entry");

        room.CatalogBinding!.Key.Should().Be("room.jardin");
        room.AvailableNodes.Should().OnlyContain(node => node.Row == 0 && node.ParentNodeIds.Count == 0);
    }

    private static StubCatalogContentGateway GatewayWithPalaisAndDeveloperIsland() => new()
    {
        WorldDefinitions =
        [
            new CatalogWorldDefinition("developer-island", "Île des développeurs", "room.developer-island.hub"),
            new CatalogWorldDefinition("palais", "Palais", "room.halldentree")
        ],
        RoomDefinitions =
        [
            EntryRoom("room.developer-island.hub", "Île des développeurs", "developer-island", "Peace"),
            EntryRoom("room.halldentree", "Hall d'entrée", "palais", "Welcome")
        ]
    };

    private static CatalogRoomDefinition EntryRoom(
        string key,
        string displayName,
        string worldKey,
        string theme) => new(
            Key: key,
            DisplayName: displayName,
            Description: displayName,
            NarrativeText: displayName,
            RoomFamily: worldKey,
            RoomRarity: "Epic",
            Theme: theme,
            MinDepth: 0,
            MaxDepth: 0,
            BaseWeight: 1,
            EnemyPoolKey: null,
            RewardPoolKey: null,
            LawPoolKey: null,
            CursePoolKey: null,
            BossDefinitionKey: null,
            IsUnique: true,
            WorldKey: worldKey,
            IsWorldEntryRoom: true,
            TriggersStrictChain: false,
            ReachableRoomKeys: []);

    [Fact]
    public async Task GenerateInitialRoom_ShouldCreateVisibleRoomPlan()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var room = await generator.GenerateInitialRoomAsync("seed-test-001");

        room.Depth.Should().Be(0);
        room.RoomType.Should().Be(RoomType.Threshold);
        room.Theme.Should().Be("Threshold");
        room.State.Should().Be(RoomState.Active);

        room.TotalNodeCount.Should().Be(13);
        room.AvailableNodes.Should().HaveCount(4);
        room.Nodes.Should().HaveCount(room.TotalNodeCount);
        room.Nodes.Should().NotContain(node => node.IsBoss);
        room.Nodes.Should().OnlyContain(node => node.State == NodeState.Available);
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldNotInventBossWithoutCatalogDeclaration()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var room = await generator.GenerateInitialRoomAsync("seed-test-001");

        room.BossProfile.Should().BeNull();
        room.Nodes.Should().NotContain(node => node.IsBoss);
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldBeDeterministic()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var firstRoom = await generator.GenerateInitialRoomAsync("seed-test-001");
        var secondRoom = await generator.GenerateInitialRoomAsync("seed-test-001");

        var firstSnapshot = CreateRoomPlanSnapshot(firstRoom);
        var secondSnapshot = CreateRoomPlanSnapshot(secondRoom);

        secondSnapshot.Should().BeEquivalentTo(
            firstSnapshot,
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldGenerateDifferentPlans_ForDifferentSeeds()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var firstRoom = await generator.GenerateInitialRoomAsync("seed-test-001");
        var secondRoom = await generator.GenerateInitialRoomAsync("seed-test-002");

        var firstSnapshot = CreateRoomPlanSnapshot(firstRoom);
        var secondSnapshot = CreateRoomPlanSnapshot(secondRoom);

        secondSnapshot.Should().NotBeEquivalentTo(firstSnapshot);
    }

    private static object[] CreateRoomPlanSnapshot(Room room)
    {
        return room.Nodes
            .OrderBy(node => node.Row)
            .ThenBy(node => node.Lane)
            .ThenBy(node => node.RiskLevel)
            .Select(node => new
            {
                node.Row,
                node.Lane,
                node.IsBoss,
                node.RiskLevel,
                node.RewardProfile,
                EventType = node.EventType.ToString(),
                InitialState = node.State.ToString()
            })
            .Cast<object>()
            .ToArray();
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldGiveEveryNodeADistinctGraphPosition()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var room = await generator.GenerateInitialRoomAsync("seed-test-001");

        room.Nodes.Select(node => (node.Lane, node.Row)).Distinct().Should().HaveCount(room.Nodes.Count);
        room.Nodes.Should().OnlyContain(node => node.Lane >= 0 && node.Row >= 0);
    }

    [Fact]
    public async Task GenerateInitialRoom_ShouldHaveNeutralPalaceState()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        var room = await generator.GenerateInitialRoomAsync("seed-palace-test");

        room.PalaceState.Should().Be(PalaceRoomState.Neutral,
            because: "The initial Threshold room at depth 0 always has Neutral state.");
    }

    [Fact]
    public async Task GenerateNextRoom_ShouldContinueOnInfiniteWay()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();
        var initialRoom = await generator.GenerateInitialRoomAsync("seed-next");
        var run = Run.StartNew(
            Guid.NewGuid(),
            "seed-next",
            generator.GeneratorVersion,
            generator.MarkovMatrixVersion,
            initialRoom,
            DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        var nextRoom = await generator.GenerateNextRoomAsync(run);

        nextRoom.Depth.Should().Be(1);
        nextRoom.AvailableNodes.Should().NotBeEmpty().And.OnlyContain(node => node.Row == 0);
        nextRoom.Nodes.Should().Contain(node => node.EventType == NodeEventType.Exit && node.ParentNodeIds.Count > 0);
    }

    [Fact]
    public async Task GenerateNextRoom_ShouldResolvePalaceState()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();
        var initialRoom = await generator.GenerateInitialRoomAsync("seed-palace-next");
        var run = Run.StartNew(
            Guid.NewGuid(),
            "seed-palace-next",
            generator.GeneratorVersion,
            generator.MarkovMatrixVersion,
            initialRoom,
            DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        var nextRoom = await generator.GenerateNextRoomAsync(run);

        nextRoom.PalaceState.Should().NotBe(PalaceRoomState.Enraged,
            because: "Enraged is defined but not yet a candidate state.");
        nextRoom.PalaceState.Should().NotBe(PalaceRoomState.Violent,
            because: "Violent is defined but not yet a candidate state.");
        nextRoom.PalaceState.Should().BeOneOf(
            PalaceRoomState.Neutral,
            PalaceRoomState.Silent,
            PalaceRoomState.Painful);
    }

    [Fact]
    public async Task GenerateNextRoom_ShouldBeDeterministic_ForPalaceState()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();
        var initialRoom = await generator.GenerateInitialRoomAsync("seed-palace-det");
        var run = Run.StartNew(
            Guid.NewGuid(),
            "seed-palace-det",
            generator.GeneratorVersion,
            generator.MarkovMatrixVersion,
            initialRoom,
            DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        var nextRoomA = await generator.GenerateNextRoomAsync(run);
        var nextRoomB = await generator.GenerateNextRoomAsync(run);

        nextRoomA.PalaceState.Should().Be(nextRoomB.PalaceState,
            because: "Same run seed and context must produce the same PalaceState deterministically.");
    }

    [Fact]
    public void GenerateNextRoom_ShouldUseMarkovMatrixVersion()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();

        generator.MarkovMatrixVersion.Should().Be("markov-room-type-0.1.0");
    }

    private static StubCatalogContentGateway CreateWorldGraphGateway()
    {
        // A single-branch chain (each room has exactly one reachable room, so
        // RoomReachabilitySelector's eligible.Length==1 shortcut applies — no RNG tie-break
        // to replicate). "room.c" is a dead end, which loops back to the World's entry room
        // per SFD § 5.4 (ResolveWorldEntryRoom) — exercising the loop is part of the point.
        CatalogRoomDefinition Room(string key, string[] reachable) => new(
            Key: key,
            DisplayName: $"Salle {key}",
            Description: "desc",
            NarrativeText: "narrative",
            RoomFamily: "Palais intérieur",
            RoomRarity: "Common",
            Theme: "Welcome",
            MinDepth: 0,
            MaxDepth: 9,
            BaseWeight: 1,
            EnemyPoolKey: null,
            RewardPoolKey: null,
            LawPoolKey: null,
            CursePoolKey: null,
            BossDefinitionKey: null,
            IsUnique: false,
            WorldKey: "palais",
            IsWorldEntryRoom: key == "room.halldentree",
            TriggersStrictChain: false,
            ReachableRoomKeys: reachable);

        return new StubCatalogContentGateway
        {
            WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", "room.halldentree")],
            RoomDefinitions =
            [
                Room("room.halldentree", ["room.a"]),
                Room("room.a", ["room.b"]),
                Room("room.b", ["room.c"]),
                Room("room.c", []),
            ]
        };
    }

    /// <summary>
    /// Rebuilds a Run sitting right after <paramref name="rooms"/>' last room, entirely via
    /// <see cref="Run.Rehydrate"/> — bypassing the node/combat/Interlude state machine, which
    /// the preview logic itself never touches (it only reads room identity/history). This
    /// mirrors exactly the information <see cref="DeterministicRunGenerator.GenerateNextRoomAsync"/>
    /// and <see cref="DeterministicRunGenerator.PreviewUpcomingRoomNamesAsync"/> read.
    /// </summary>
    private static Run RehydrateRunAt(string seed, string generatorVersion, string markovMatrixVersion, IReadOnlyList<Room> rooms)
    {
        var lastRoom = rooms[^1];

        return Run.Rehydrate(
            id: RunId.New(),
            playerId: Guid.NewGuid(),
            seed: seed,
            generatorVersion: generatorVersion,
            markovMatrixVersion: markovMatrixVersion,
            status: RunStatus.Active,
            currentRoomId: lastRoom.Id,
            activeCombatId: null,
            pendingRewardOfferId: null,
            maxHp: 100,
            currentHp: 100,
            attack: 10,
            defense: 10,
            speed: 10,
            focus: 10,
            startedAt: DateTimeOffset.UtcNow,
            endedAt: null,
            savedAt: null,
            currentRoomIndex: rooms.Count - 1,
            rooms: rooms,
            memoryFragments: [],
            activePalaceLaws: [],
            preSuspendStatus: null,
            snapshot: null,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
    }

    [Fact]
    public async Task PreviewUpcomingRoomNames_ShouldMatchActualSequentialGeneration()
    {
        var catalogGateway = CreateWorldGraphGateway();
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalogGateway);

        var initialRoom = await generator.GenerateInitialRoomAsync("seed-preview");
        var run = Run.StartNew(
            Guid.NewGuid(),
            "seed-preview",
            generator.GeneratorVersion,
            generator.MarkovMatrixVersion,
            initialRoom,
            DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        var preview = await generator.PreviewUpcomingRoomNamesAsync(run);

        // 9 rooms remain in the floor (10 rooms/floor, already sitting on room 0).
        preview.Should().HaveCount(9);

        var rooms = new List<Room> { initialRoom };
        var actualKeys = new List<string?>();

        for (var i = 0; i < 9; i++)
        {
            var runAtDepth = RehydrateRunAt("seed-preview", generator.GeneratorVersion, generator.MarkovMatrixVersion, rooms);
            var nextRoom = await generator.GenerateNextRoomAsync(runAtDepth);

            actualKeys.Add(nextRoom.CatalogBinding?.Key);
            rooms.Add(nextRoom);
        }

        preview.Select(p => p.Key).Should().BeEquivalentTo(actualKeys, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task PreviewUpcomingRoomNames_ShouldReturnDisplayNamesMatchingTheCatalog()
    {
        var catalogGateway = CreateWorldGraphGateway();
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator(catalogGateway);

        var initialRoom = await generator.GenerateInitialRoomAsync("seed-preview-names");
        var run = Run.StartNew(
            Guid.NewGuid(),
            "seed-preview-names",
            generator.GeneratorVersion,
            generator.MarkovMatrixVersion,
            initialRoom,
            DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        var preview = await generator.PreviewUpcomingRoomNamesAsync(run);

        preview.Select(p => p.Key).Should().Equal(
            "room.a", "room.b", "room.c", "room.halldentree", "room.a", "room.b", "room.c", "room.halldentree", "room.a");
        preview.First().DisplayName.Should().Be("Salle room.a");
    }

    [Fact]
    public async Task PreviewUpcomingRoomNames_ShouldReturnEmpty_WhenAlreadyOnTheLastRoomOfTheFloor()
    {
        var generator = TestGeneratorFactory.CreateDeterministicRunGenerator();
        var initialRoom = await generator.GenerateInitialRoomAsync("seed-preview-last");

        var rooms = new List<Room> { initialRoom };

        for (var i = 0; i < 9; i++)
        {
            var runAtDepth = RehydrateRunAt("seed-preview-last", generator.GeneratorVersion, generator.MarkovMatrixVersion, rooms);
            var nextRoom = await generator.GenerateNextRoomAsync(runAtDepth);
            rooms.Add(nextRoom);
        }

        var run = RehydrateRunAt("seed-preview-last", generator.GeneratorVersion, generator.MarkovMatrixVersion, rooms);
        run.CurrentRoomIndex.Should().Be(9, because: "the floor is 10 rooms long (0..9).");

        var preview = await generator.PreviewUpcomingRoomNamesAsync(run);

        preview.Should().BeEmpty();
    }
}
