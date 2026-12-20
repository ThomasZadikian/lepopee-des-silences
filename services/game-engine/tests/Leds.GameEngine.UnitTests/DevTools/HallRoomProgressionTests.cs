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
using Leds.GameEngine.Application.Runs.ConfirmRoomExit;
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

    [Fact]
    public async Task Confirming_the_real_Hall_exit_still_works_before_and_after_room_eleven()
    {
        var (run, repository, generator, catalog) = await CreateHallRunAsync();
        var law = new Mock<IAmbientPalaceLawPromulgator>();
        law.Setup(p => p.PromulgateForRoomTransitionAsync(run, It.IsAny<Room>(), It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        HallExitGuardTestSetup.DefeatGuardForTraversal(run);
        var handler = new ConfirmRoomExitCommandHandler(repository, generator, catalog, law.Object);
        run.ApplyVitalityLoss(10);
        var vitality = run.PlayerState.CurrentVitality;
        for (var expected = 2; expected <= 13; expected++)
        {
            while (run.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit || run.CurrentRoom.IsHallSideExit(n)))
            {
                run.SelectNode(run.CurrentRoom.AvailableNodes.First(n => n.EventType != NodeEventType.Exit).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            var exit = run.CurrentRoom.AvailableNodes.Single(n => run.CurrentRoom.IsHallMainExit(n));
            var outcome = await handler.Handle(new ConfirmRoomExitCommand(run.Id.Value, exit.Id.Value), CancellationToken.None);
            outcome.Run.CurrentRoomNumber.Should().Be(expected);
            outcome.Run.EnemyRoomStatBonusPercent.Should().Be((expected - 1) * 2);
            outcome.Run.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);
            run.PlayerState.CurrentVitality.Should().Be(vitality);
            outcome.Run.CurrentRoom.AvailableNodes.Should().NotBeEmpty();
        }
        run.FloorIndex.Should().Be(1);
        law.Verify(p => p.PromulgateForRoomTransitionAsync(run, It.IsAny<Room>(), It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()), Times.Exactly(12));
    }

    [Theory]
    [InlineData(false, HallCrackedTrayEffects.Help, 50)]
    [InlineData(true, HallCrackedTrayEffects.Watch, 25)]
    [InlineData(true, HallCrackedTrayEffects.Report, 0)]
    [InlineData(false, "ask", 0)]
    [InlineData(false, null, 0)]
    public async Task Scripted_defeat_leaves_the_party_at_one_hp_until_the_first_Palier_entry(
        bool savedHall, string? encounterMarker, int expectedCredit)
    {
        const string palierKey = "room.palier";
        var palier = Hall with
        {
            Key = palierKey, DisplayName = "Palier", MinDepth = 1, Theme = "Memory",
            IsWorldEntryRoom = false,
        };
        var catalog = new StubCatalogContentGateway
        {
            RoomDefinitions = [Hall with { ReachableRoomKeys = [palierKey] }, palier],
            WorldDefinitions = [new("palais", "Palais", Hall.Key)],
        };
        var generator = Leds.GameEngine.UnitTests.Common.Factories.TestGeneratorFactory.CreateDeterministicRunGenerator(catalog);
        var initial = savedHall ? BuildRoom(0) : await generator.GenerateInitialRoomForWorldAsync("hall-palier-outro", "palais");
        var run = Run.StartNew(Guid.NewGuid(), "hall-palier-outro", Room.InfiniteWayLayout,
            generator.MarkovMatrixVersion, initial, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var repository = new StubRunRepository();
        await repository.AddAsync(run, CancellationToken.None);
        var law = new Mock<IAmbientPalaceLawPromulgator>();
        law.Setup(p => p.PromulgateForRoomTransitionAsync(run, It.IsAny<Room>(), It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        if (encounterMarker is not null) run.AddMemoryFragment(encounterMarker);
        var outbox = new Mock<IOutboxWriter>();
        var handler = new ConfirmRoomExitCommandHandler(repository, generator, catalog, law.Object, outbox: outbox.Object);

        var members = new[]
        {
            Member("character.player.self", "Le Porteur", run.PlayerState.MaxVitality),
            Member("character.mina", "Mina", 75),
            Member("character.mane", "Mané", 95),
            Member("character.thomas", "Thomas", 110),
        };
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur", members, DateTimeOffset.UtcNow));

        var exit = HallExitGuardTestSetup.WalkToExit(run);
        run.SelectHallExitGuard(exit);
        var allies = members.Select((member, index) =>
        {
            var ally = Combatant.CreateAlly(member.DefinitionKey, member.DisplayName, "Hero",
                member.StatBlock.MaxVitality, characterInstanceId: member.CharacterId);
            ally.GainMana(10 + index);
            return (Combatant: ally, Position: new SideBattlePosition((SideBattleRank)(index % 3), index));
        }).ToArray();
        var boss = Combatant.CreateEnemy(Run.HallExitGuardEnemyKey, "Him’Lit", "Boss", 180);
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoomId, exit, allies,
            [(boss, new SideBattlePosition(SideBattleRank.Front, 0))], DateTime.UtcNow,
            canFlee: false, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        run.StartTacticalCombat(battle);
        for (var index = 0; index < allies.Length; index++)
            battle.AdvanceToNextCombatant();
        battle.ResolveHallHimlit();
        run.SyncProtagonistCombatResources(allies[0].Combatant);
        run.CapturePartyResources(battle.Allies);

        run.CurrentRoomIndex.Should().Be(0);
        run.PlayerState.CurrentVitality.Should().Be(1);
        members.Should().OnlyContain(member => member.CurrentVitality == 1);
        run.HasPendingRewardOffer.Should().BeFalse();
        var wrong = () => handler.Handle(new ConfirmRoomExitCommand(run.Id.Value, exit.Value, Guid.NewGuid()), CancellationToken.None);
        await wrong.Should().ThrowAsync<DomainException>();
        outbox.VerifyNoOtherCalls();
        run.CurrentRoomIndex.Should().Be(0);
        members.Should().OnlyContain(member => member.CurrentVitality == 1);

        var request = new ConfirmRoomExitCommand(run.Id.Value, exit.Value, battle.Id.Value);
        var manaBeforeEntry = new[] { run.PlayerState.Mana }.Concat(members.Skip(1).Select(member => member.CurrentMana)).ToArray();
        var first = await handler.Handle(request, CancellationToken.None);
        first.Run.CurrentRoom.CatalogRoomKey.Should().Be(palierKey);
        first.Run.CurrentRoomNumber.Should().Be(2);
        first.Run.Party!.Members.Should().HaveCount(4)
            .And.OnlyContain(member => member.CurrentVitality == member.MaxVitality && !member.IsDefeated);
        first.Run.Party.Members.Select(member => member.Mana).Should().Equal(manaBeforeEntry);
        members.Should().OnlyContain(member => member.CurrentVitality == member.StatBlock.MaxVitality);
        run.SnapshotData!.CurrentHp.Should().Be(run.PlayerState.MaxVitality);
        battle.Allies.Should().OnlyContain(ally => ally.CurrentVitality == 1);

        run.ApplyVitalityLoss(10);
        var replay = await handler.Handle(request, CancellationToken.None);
        replay.Run.CurrentRoom.Id.Should().Be(first.Run.CurrentRoom.Id);
        run.PlayerState.CurrentVitality.Should().Be(run.PlayerState.MaxVitality - 10);
        run.HasPendingRewardOffer.Should().BeFalse();
        if (expectedCredit == 0) outbox.VerifyNoOtherCalls();
        else outbox.Verify(writer => writer.WriteAsync(
            new ServantPalierPalaceShardsIntegrationEvent(run.Id.Value, run.PlayerId, expectedCredit),
            It.IsAny<CancellationToken>()), Times.Once);
        law.Verify(p => p.PromulgateForRoomTransitionAsync(run, It.IsAny<Room>(), It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()),
            Times.Once());
    }

    [Fact]
    public async Task HallSideDoorReturnsToTheEntranceWithoutConsumingTheDuelAtTheMainDoor()
    {
        var hall = Hall with { ReachableRoomKeys = [Room.PalierCatalogKey] };
        var palier = Hall with { Key = Room.PalierCatalogKey, Theme = "Memory", MinDepth = 1, IsWorldEntryRoom = false };
        var catalog = new StubCatalogContentGateway
        {
            RoomDefinitions = [hall, palier],
            WorldDefinitions = [new("palais", "Palais", hall.Key)],
        };
        var generator = Leds.GameEngine.UnitTests.Common.Factories.TestGeneratorFactory.CreateDeterministicRunGenerator(catalog);
        var first = await generator.GenerateInitialRoomForWorldAsync("hall-side-door", "palais");
        var run = Run.StartNew(Guid.NewGuid(), "hall-side-door", Room.InfiniteWayLayout,
            generator.MarkovMatrixVersion, first, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var repository = new StubRunRepository();
        await repository.AddAsync(run, CancellationToken.None);
        var law = Mock.Of<IAmbientPalaceLawPromulgator>();
        var handler = new ConfirmRoomExitCommandHandler(repository, generator, catalog, law);
        var secondary = first.Nodes.First(n => n.EventType == NodeEventType.Exit && n.Lane != 5);
        var command = new ConfirmRoomExitCommand(run.Id.Value, secondary.Id.Value);
        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(command, CancellationToken.None));

        var route = new Stack<NodeId>();
        var step = secondary;
        while (step.ParentNodeIds.Count > 0)
        {
            var parent = step.ParentNodeIds.First();
            route.Push(parent);
            step = first.GetNode(parent);
        }
        foreach (var node in route)
        {
            run.SelectNode(node.Value);
            run.ResolveCurrentEvent();
            run.ProgressCurrentRoom();
        }
        run.CurrentRoom.AvailableNodes.Should().Contain(secondary);
        run.CurrentRoom.AvailableNodes.Should().NotContain(n => run.CurrentRoom.IsHallMainExit(n));
        run.CurrentRoom.AvailableNodes.Should().Contain(n => n.EventType != NodeEventType.Exit);
        run.CanUseHallExitRest.Should().BeFalse("the fire belongs to the central stairs, not a side door");
        Assert.Throws<DomainException>(() => run.SelectHallExitGuard(secondary.Id));
        var result = await handler.Handle(command, CancellationToken.None);
        result.Run.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);
        result.Run.CurrentRoom.AvailableNodes.Should().OnlyContain(n => n.Row == 0);
        result.Run.CurrentRoom.Id.Should().NotBe(first.Id.Value);
        result.Run.CurrentRoom.HallExitGuard.Should().Be("Waiting");
        run.HasActiveCombat.Should().BeFalse();
        var main = HallExitGuardTestSetup.WalkToExit(run);
        var duel = HallExitGuardTestSetup.StartGuard(run, main);
        run.StartTacticalCombat(duel);
        duel.AdvanceToNextCombatant();
        duel.ResolveHallHimlit();
        var entered = await handler.Handle(new ConfirmRoomExitCommand(run.Id.Value, main.Value, duel.Id.Value), CancellationToken.None);
        entered.Run.CurrentRoom.CatalogRoomKey.Should().Be(Room.PalierCatalogKey);
        run.PlayerState.CurrentVitality.Should().Be(run.PlayerState.MaxVitality);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(false, 10)]
    [InlineData(true, 10)]
    public async Task A_saved_Hall_exit_leads_to_Palier_on_a_return_visit(bool devTools, int hallDepth)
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
        var outbox = new Mock<IOutboxWriter>();
        // Mimic a historical Palier crossing with no settlement marker; a later Hall
        // still may not grant the new reward even if its event was selected.
        run.AddMemoryFragment(HallCrackedTrayEffects.Help);
        var result = devTools
            ? (await new DevToolsRunDebugService(repository, generator, catalog, Mock.Of<ICombatResolutionService>(),
                Mock.Of<IRewardOfferRepository>(), Mock.Of<ISender>(), law).AdvanceRoomAsync(run.Id.Value)).Run
            : (await new ConfirmRoomExitCommandHandler(repository, generator, catalog, law, outbox: outbox.Object)
                .Handle(new ConfirmRoomExitCommand(run.Id.Value, exit.Id.Value), CancellationToken.None)).Run;

        outbox.VerifyNoOtherCalls();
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
