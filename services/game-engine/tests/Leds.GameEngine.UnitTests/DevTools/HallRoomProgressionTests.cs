using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Leds.GameEngine.UnitTests.Common;
using MediatR;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class HallRoomProgressionTests
{
    private static readonly CatalogRoomDefinition Hall = new(
        Room.HallCatalogKey, "Hall", "", null, "Palais intérieur", "Common", "Welcome",
        0, int.MaxValue, 1, null, null, null, null, null, false, "palais", true, false, []);

    [Fact]
    public async Task DevTools_can_cross_room_eleven_and_continue_beyond_the_floor_boundary()
    {
        var (run, repository, generator, catalog) = await CreateHallRunAsync();
        var law = new Mock<IAmbientPalaceLawPromulgator>();
        law.Setup(p => p.PromulgateForRoomTransitionAsync(run, It.IsAny<Room>(), It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = new DevToolsRunDebugService(repository, generator, catalog,
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<ISender>(), law.Object);

        var stopped = await service.AdvanceRoomsAsync(run.Id.Value, 10);
        stopped.Run.CurrentRoomNumber.Should().Be(1);
        stopped.Run.CurrentRoom.HallExitGuard.Should().Be("Waiting");
        stopped.Run.CurrentRoom.AvailableNodes.Should().ContainSingle(n => n.Type == "Exit" && n.Lane == Room.HallMainExitLane);
        HallExitGuardTestSetup.DefeatGuardForTraversal(run);

        var eleven = await service.AdvanceRoomsAsync(run.Id.Value, 10);
        eleven.Run.CurrentRoomNumber.Should().Be(11);
        eleven.Run.EnemyRoomStatBonusPercent.Should().Be(20);

        var twelve = await service.AdvanceRoomAsync(run.Id.Value);
        twelve.Run.CurrentRoomNumber.Should().Be(12);
        twelve.Run.EnemyRoomStatBonusPercent.Should().Be(22);
        twelve.Run.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);

        var later = await service.AdvanceRoomsAsync(run.Id.Value, 10);
        later.Run.CurrentRoomNumber.Should().Be(22);
        later.Run.CurrentRoom.AvailableNodes.Should().NotBeEmpty();
        law.Verify(p => p.PromulgateForRoomTransitionAsync(run, It.IsAny<Room>(), It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()), Times.Exactly(21));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    public async Task A_saved_Hall_exit_leads_to_Palier_on_a_return_visit(int hallDepth)
    {
        var hall = Hall with { ReachableRoomKeys = [Room.PalierCatalogKey] };
        var palier = Hall with
        {
            Key = Room.PalierCatalogKey, DisplayName = "Palier", MinDepth = 1, Theme = "Memory",
            IsWorldEntryRoom = false, ReachableRoomKeys = ["room.couloirs"],
        };
        var couloirs = Hall with
        {
            Key = "room.couloirs", DisplayName = "Couloirs", MinDepth = 1, IsWorldEntryRoom = false,
            ReachableRoomKeys = [Room.HallCatalogKey],
        };
        var catalog = new StubCatalogContentGateway
        {
            RoomDefinitions = [hall, palier, couloirs],
            WorldDefinitions = [new("palais", "Palais", hall.Key)],
        };
        var generator = Leds.GameEngine.UnitTests.Common.Factories.TestGeneratorFactory.CreateDeterministicRunGenerator(catalog);
        var run = Run.StartNew(Guid.NewGuid(), "hall-retour", Room.InfiniteWayLayout,
            generator.MarkovMatrixVersion, BuildRoom(0), DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var firstExit = HallExitGuardTestSetup.WalkToExit(run);
        HallExitGuardTestSetup.DefeatGuardForTraversal(run, firstExit);
        run.ConfirmRoomExit(firstExit, await generator.GenerateSpecificRoomAsync(run, palier));
        MapNode Exit()
        {
            while (run.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit || run.CurrentRoom.IsHallSideExit(n)))
            {
                run.SelectNode(run.CurrentRoom.AvailableNodes.First(n => n.EventType != NodeEventType.Exit).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            return run.CurrentRoom.AvailableNodes.Single(n => n.EventType == NodeEventType.Exit && !run.CurrentRoom.IsHallSideExit(n));
        }
        // Reach a later Hall with an exit persisted by the previous generator.
        while (run.CurrentDepth < hallDepth)
        {
            var next = run.CurrentDepth + 1 == hallDepth ? BuildRoom(hallDepth)
                : await generator.GenerateSpecificRoomAsync(run, run.CurrentRoom.IsPalier ? couloirs : palier);
            run.ConfirmRoomExit(Exit().Id, next);
        }
        run.CurrentRoom.IsEntranceHall.Should().BeTrue();
        run.MustDefeatHallExitGuard.Should().BeFalse();
        run.ApplyVitalityLoss(10);
        var hp = run.PlayerState.CurrentVitality;
        var exit = Exit();
        exit.ExitDestinationRoomKey.Should().Be(Room.HallCatalogKey);
        var repository = new StubRunRepository();
        await repository.AddAsync(run, CancellationToken.None);
        var law = Mock.Of<IAmbientPalaceLawPromulgator>();
        // Mimic a historical Palier crossing with no settlement marker; a later Hall
        // still may not grant the new reward even if its event was selected.
        run.AddMemoryFragment(HallCrackedTrayEffects.Help);
        var result = (await new DevToolsRunDebugService(repository, generator, catalog, Mock.Of<ICombatResolutionService>(),
                Mock.Of<IRewardOfferRepository>(), Mock.Of<ISender>(), law).AdvanceRoomAsync(run.Id.Value)).Run;
        result.CurrentRoom.CatalogRoomKey.Should().Be(Room.PalierCatalogKey);
        result.CurrentRoomNumber.Should().Be(hallDepth + 2);
        run.PlayerState.CurrentVitality.Should().Be(hp, "revisiting the Palier must not replay the first arrival heal");
    }

    [Fact]
    public async Task Hall_guard_requires_its_own_tactical_victory_and_a_settled_event()
    {
        var (run, _, _, _) = await CreateHallRunAsync();
        var exit = HallExitGuardTestSetup.WalkToExit(run);

        Assert.Throws<DomainException>(() => run.ConfirmRoomExit(exit, BuildRoom(1)));
        var battle = HallExitGuardTestSetup.StartGuard(run, exit, "canon.enemy.himlit");
        Assert.Throws<DomainException>(() => run.StartTacticalCombat(battle));
        Assert.Throws<DomainException>(run.ResolveCurrentEvent);
        run.HasActiveCombat.Should().BeFalse();
    }

    [Fact]
    public async Task Hall_guard_cannot_be_fled_and_its_scripted_defeat_keeps_the_exit_locked()
    {
        var (fleeableRun, _, _, _) = await CreateHallRunAsync();
        var invalid = HallExitGuardTestSetup.StartGuard(fleeableRun,
            HallExitGuardTestSetup.WalkToExit(fleeableRun), allowFlee: true);
        Assert.Throws<DomainException>(() => fleeableRun.StartTacticalCombat(invalid));

        var (run, _, _, _) = await CreateHallRunAsync();
        var battle = HallExitGuardTestSetup.StartGuard(run, HallExitGuardTestSetup.WalkToExit(run));
        run.StartTacticalCombat(battle);
        Assert.Throws<DomainException>(run.EscapeActiveCombat);
        Assert.Throws<DomainException>(() => run.CompleteActiveCombat(battle.Id));
        var hero = battle.Allies.Single();
        var boss = battle.Enemies.Single();
        battle.ActiveCombatantId.Should().Be(hero.Id.Value);
        boss.ApplyDamage(int.MaxValue);
        boss.CurrentVitality.Should().Be(1);
        battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(boss.Id.Value);
        var script = battle.ResolveHallHimlit();
        script.Steps.Should().HaveCount(9);
        script.Steps.Should().OnlyContain(step => step.Impacts.Single().VitalityDelta == 10);
        script.Steps.Should().OnlyContain(step => step.Moves.Single().Previous != step.Moves.Single().Rank);
        script.Wave.Single().VitalityDelta.Should().Be(9);
        hero.CurrentVitality.Should().Be(1);
        battle.Status.Should().Be(CombatStatus.ScriptedDefeat);
        battle.ActiveCombatantId.Should().BeNull();
        run.HasActiveCombat.Should().BeTrue();
        run.CurrentRoom.HallExitGuardDefeated.Should().BeFalse();
        Assert.Throws<DomainException>(() => run.CompleteActiveCombat());
        Assert.Throws<DomainException>(() => run.FailActiveCombat(DateTimeOffset.UtcNow));
        run.CurrentRoomIndex.Should().Be(0);
    }

    private static async Task<(Run, StubRunRepository, IRunGenerator, ICatalogContentGateway)> CreateHallRunAsync()
    {
        var run = Run.StartNew(Guid.NewGuid(), "hall-room-11", Room.InfiniteWayLayout,
            "test", BuildRoom(0), DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var repository = new StubRunRepository();
        await repository.AddAsync(run, CancellationToken.None);
        var generator = new Mock<IRunGenerator>();
        generator.Setup(g => g.GenerateSpecificRoomAsync(run, Hall, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => BuildRoom(run.CurrentDepth + 1));
        var catalog = new StubCatalogContentGateway { RoomDefinitions = [Hall] };
        return (run, repository, generator.Object, catalog);
    }

    private static RunCharacterSnapshot Member(string key, string name, int vitality) =>
        RunCharacterSnapshot.Create(Guid.NewGuid(), key, name,
            RunCharacterStatSnapshot.Create(vitality, 12, 7, 0, 10, 10, 0, 50, 0), [], emotionalRegisterCode: "Neutral");

    private static Room BuildRoom(int depth)
    {
        var room = InfiniteWayRoomGraph.Create(depth, RoomType.Memory,
            Hall.Theme, true, null, new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Memory),
            new Random(11), []);
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        return room;
    }
}
