using FluentAssertions;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Selection;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs;

/// <summary>
/// <see cref="AmbientPalaceLawPromulgator"/> — the ambient promulgation trigger wired into
/// room transitions (<see cref="Application.Runs.ConfirmRoomExit.ConfirmRoomExitCommandHandler"/>),
/// replacing the retired player-chosen "Loi" map node.
/// </summary>
public sealed class AmbientPalaceLawPromulgatorTests
{
    private static PalaceLawDefinitionSnapshot CreateLaw(
        string key,
        bool isMajeure = false,
        string? roomKey = null,
        int baseWeight = 1,
        string polarity = "Neutre",
        int? minDepth = null,
        int? maxDepth = null) => new(
        Key: key,
        Name: $"Loi {key}",
        Description: "desc",
        Version: "1.0.0",
        Status: "Active",
        Visibility: "Public",
        Priority: 0,
        ImpactDomains: ["Narrative"],
        BaseWeight: baseWeight,
        MinDepth: minDepth,
        MaxDepth: maxDepth,
        Rarity: "Commun",
        Polarity: polarity,
        IsMajeure: isMajeure,
        RoomKey: roomKey,
        IsCumulExempt: roomKey is not null);

    private static Mock<ICatalogContentGateway> CreateGateway(params PalaceLawDefinitionSnapshot[] laws)
    {
        var gateway = new Mock<ICatalogContentGateway>();
        gateway
            .Setup(g => g.ListActivePalaceLawDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<PalaceLawDefinitionSnapshot>)laws);
        return gateway;
    }

    private static AmbientPalaceLawPromulgator CreateSut(params PalaceLawDefinitionSnapshot[] laws)
        => new(CreateGateway(laws).Object, new DeterministicWeightedSelector());

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldPromulgateALaw_OnTheGuaranteedFirstFloorDraw()
    {
        var run = TestGameEngineFactory.CreateRun();
        var sut = CreateSut(CreateLaw("law-a"));

        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().ContainSingle(law => law.Key == "law-a");
        run.LastPromulgationFloorIndex.Should().Be(run.FloorIndex);
    }

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldNeverDrawARoomLinkedLaw()
    {
        var run = TestGameEngineFactory.CreateRun();
        var sut = CreateSut(CreateLaw("law-room-bound", roomKey: "room08"));

        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().BeEmpty(
            because: "the only candidate is room-linked (Chapitre IX) and must never enter the ambient pool.");
    }

    [Fact]
    public async Task RoomBoundLawActivatesOnlyAtItsDestinationWithoutSpendingFloorDraw()
    {
        var run = TestGameEngineFactory.CreateRun();
        var expectedRoomKey = "room.hopital";
        var bound = CreateLaw("law.visites-terminees", roomKey: expectedRoomKey) with
        {
            Effects = [new("EnableHealingBlocked", "Run", 1, "Flat", "UntilRoomEnds", "Additive",
                null, 0, null, null, null)],
        };
        var sut = CreateSut(bound);

        await sut.PromulgateForRoomTransitionAsync(run, run.CurrentRoom);
        run.ActivePalaceLaws.Should().BeEmpty();

        run.CurrentRoom.AttachCatalogBinding(new CatalogRoomBinding(
            expectedRoomKey, "Hôpital", null, null, null, null, null, IsUnique: false));
        await sut.PromulgateForRoomTransitionAsync(run, run.CurrentRoom);
        await sut.PromulgateForRoomTransitionAsync(run, run.CurrentRoom);

        run.ActivePalaceLaws.Should().ContainSingle(law => law.Key == bound.Key);
        run.GetActiveModifiers(RunModifierType.HealingBlocked).Should().ContainSingle();
        run.LastPromulgationFloorIndex.Should().BeNull();

        AdvanceToNextRoom(run);
        run.ActivePalaceLaws.Should().BeEmpty();
        run.GetActiveModifiers(RunModifierType.HealingBlocked).Should().BeEmpty();
    }

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldNotPromulgate_WhenNoCatalogLawsExist()
    {
        var run = TestGameEngineFactory.CreateRun();
        var sut = CreateSut();

        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().BeEmpty();
    }

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldRetryAndConverge_WhenACandidateConflicts()
    {
        var run = TestGameEngineFactory.CreateRun();

        // Pre-activate a majeure law so any other majeure candidate is rejected by the
        // exclusivity rule, forcing the promulgator to drop it and retry against the pool.
        run.PromulgateLaw(PalaceLaw.Create(
            "law-majeure-active", "Loi majeure active", "1.0.0",
            domains: [PalaceLawDomain.Combat], isMajeure: true));

        // Run.PromulgateLaw is the single entry point for ALL promulgations (ambient or
        // direct), and unconditionally marks this floor's guaranteed draw as used. Without
        // crossing into a new floor, the promulgator call below would fall through to the
        // 20%-per-room random roll (keyed off nextRoom's randomly generated Id) instead of
        // the guaranteed path this test means to exercise — advance a full floor so the
        // guaranteed draw is available again for the SUT's own call.
        AdvanceRooms(run, 10);

        var sut = CreateSut(
            CreateLaw("law-majeure-b", isMajeure: true),
            CreateLaw("law-ordinary"));

        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().Contain(law => law.Key == "law-ordinary");
        run.ActivePalaceLaws.Should().NotContain(law => law.Key == "law-majeure-b");
    }

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldExcludeAlreadyActiveLaws()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.PromulgateLaw(PalaceLaw.Create(
            "law-a", "Loi A", "1.0.0", domains: [PalaceLawDomain.Combat]));

        var sut = CreateSut(CreateLaw("law-a"));

        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().ContainSingle(
            because: "law-a is already active — the only catalog candidate must be excluded from the pool.");
    }

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldExcludeALaw_BelowItsMinDepth()
    {
        var run = TestGameEngineFactory.CreateRun();
        var sut = CreateSut(CreateLaw("law-deep", minDepth: 3));

        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().BeEmpty(
            because: "the only candidate requires depth >=3 and the run is still at depth 0.");
    }

    [Fact]
    public async Task PromulgateForRoomTransitionAsync_ShouldIncludeALaw_OnceItsMinDepthIsReached()
    {
        var run = TestGameEngineFactory.CreateRun();
        var sut = CreateSut(CreateLaw("law-deep", minDepth: 3));

        AdvanceRooms(run, 3);
        var nextRoom = TestGameEngineFactory.CreateThresholdRoom(depth: run.CurrentDepth + 1);
        await sut.PromulgateForRoomTransitionAsync(run, nextRoom);

        run.ActivePalaceLaws.Should().ContainSingle(law => law.Key == "law-deep");
    }

    [Fact]
    public async Task MeditationNoLongerBlocksPromulgationAndRetiredLawsAreNotDrawn()
    {
        var run = TestGameEngineFactory.CreateRun();
        var sut = CreateSut(CreateLaw("law.sanctuaire"), CreateLaw("law-a"));
        var room = TestGameEngineFactory.CreateThresholdRoom(depth: 1);
        room.AttachCatalogBinding(new CatalogRoomBinding(
            "room.meditation", "Salle de méditation", null, null, null, null, null, IsUnique: false));

        await sut.PromulgateForRoomTransitionAsync(run, room);

        run.ActivePalaceLaws.Should().ContainSingle(law => law.Key == "law-a");
        run.LastPromulgationFloorIndex.Should().Be(run.FloorIndex);
    }

    [Theory]
    [InlineData(RunMode.DeveloperSandbox)]
    [InlineData(RunMode.DeveloperCombatTraining)]
    public async Task CampaignLawsAreNotDrawnInDeveloperModes(RunMode mode)
    {
        var run = TestGameEngineFactory.CreateRun(mode: mode);
        var gateway = CreateGateway(CreateLaw("law.duel"));
        var sut = new AmbientPalaceLawPromulgator(gateway.Object, new DeterministicWeightedSelector());

        await sut.PromulgateForRoomTransitionAsync(run, run.CurrentRoom);

        run.ActivePalaceLaws.Should().BeEmpty();
        gateway.Verify(g => g.ListActivePalaceLawDefinitionsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void RoomLawExpiresAtTheExitAndCanBeAppliedAgain()
    {
        var run = TestGameEngineFactory.CreateRun();
        var duel = PalaceLaw.Create("law.duel", "Loi du Duel", "1", [PalaceLawDomain.Combat],
            [PalaceLawEffect.Create(RunModifierType.DuelDamageAsymmetry, 1, RunModifierDuration.UntilRoomEnds)]);
        var lasting = PalaceLaw.Create("law.lasting", "Loi durable", "1", [PalaceLawDomain.Combat],
            [PalaceLawEffect.Create(RunModifierType.DefenseBonus, 1, RunModifierDuration.UntilRunEnds)]);
        AdvanceRooms(run, 2);
        var originalRoom = run.CurrentRoom.Id.Value;
        run.PromulgateLaw(duel).Should().BeTrue();
        run.PromulgateLaw(lasting).Should().BeTrue();

        run.ActivePalaceLaws.Single(law => law.Key == duel.Key).ExpiresAtRoomId.Should().Be(originalRoom);

        AdvanceToNextRoom(run);

        run.ActivePalaceLaws.Should().ContainSingle(law => law.Key == lasting.Key);
        run.GetActiveModifiers(RunModifierType.DuelDamageAsymmetry).Should().BeEmpty();
        run.GetActiveModifiers(RunModifierType.DefenseBonus).Should().ContainSingle();

        run.PromulgateLaw(duel).Should().BeTrue();
        run.GetActiveModifiers(RunModifierType.DuelDamageAsymmetry).Should()
            .ContainSingle(modifier => modifier.ExpiresAtRoomId == run.CurrentRoom.Id.Value);
    }

    [Fact]
    public void RewindingAPersistedRoomKeepsItsEntryLawAndMechanicalModifier()
    {
        var run = TestGameEngineFactory.CreateRun();
        var duel = PalaceLaw.Create("law.duel", "Loi du Duel", "1", [PalaceLawDomain.Combat],
            [PalaceLawEffect.Create(RunModifierType.DuelDamageAsymmetry, 1, RunModifierDuration.UntilRoomEnds)],
            description: "Puissance des techniques monocibles augmentée.");
        run.PromulgateLaw(duel);
        run.CaptureRoomEntryState();

        run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        run.ExitMidRoom(DateTimeOffset.UtcNow);
        run.Resume();

        var law = run.ActivePalaceLaws.Should().ContainSingle().Subject;
        law.Key.Should().Be(duel.Key);
        law.Description.Should().Be(duel.Description);
        law.ExpiresAtRoomId.Should().Be(run.CurrentRoom.Id.Value);
        run.GetActiveModifiers(RunModifierType.DuelDamageAsymmetry).Should().ContainSingle();
    }

    private static void AdvanceRooms(Run run, int count)
    {
        for (var i = 0; i < count; i++)
        {
            AdvanceToNextRoom(run);
        }
    }

    private static void AdvanceToNextRoom(Run run)
    {
        TestGameEngineFactory.ConfirmExitToNextRoom(run);
    }
}
