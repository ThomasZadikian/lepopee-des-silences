using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.DependencyInjection;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.DependencyInjection;
using Leds.GameEngine.Infrastructure.Persistence;
using Leds.GameEngine.UnitTests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfSpatialRunHallDepartureTests(GameEnginePostgresFixture fixture)
{
    // Server-authored site established by SpatialRunHallHimlitStart; never supplied to the service by a caller.
    private static readonly NodeId Door = new(Guid.Parse("f9805c2a-a58a-41f2-b41f-572109856804"));

    [Fact]
    public async Task Scripted_exit_commits_canonical_palier_and_real_spatial_arrival_once()
    {
        var (seedDb, connection) = fixture.CreateContext();
        using var seed = seedDb;
        using var services = Services(connection);
        using var scope = services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunRepository>();
        var (run, duel) = RunAtDoor(scripted: true);
        await runs.AddAsync(run, default);
        var source = new SpatialRunScope(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);
        var order = new SpatialHallDepartureOrder(Guid.NewGuid(), duel.Value, run.Revision);
        var departure = scope.ServiceProvider.GetRequiredService<SpatialRunHallDeparture>();
        var beforeCrossing = (await runs.GetByIdAsync(run.Id, default))!;
        Assert.Empty(beforeCrossing.CurrentRoom.Nodes);
        Assert.Equal(CombatStatus.ScriptedDefeat, beforeCrossing.ActiveTacticalCombat!.Status);
        Assert.Equal(1, beforeCrossing.CurrentHp);
        Assert.Equal(17, beforeCrossing.PlayerState.Mana);
        Assert.Equal(SpatialHallDepartureStatus.NotFound,
            (await departure.AcknowledgeAsync(source with { OwnerId = Guid.NewGuid() }, order, default)).Status);
        Assert.Equal(SpatialHallDepartureStatus.DuelNotReady,
            (await departure.AcknowledgeAsync(source, order with { DuelId = Guid.NewGuid() }, default)).Status);

        // Independent connections race with the same acknowledgement.
        using var concurrentScope = services.CreateScope();
        var other = concurrentScope.ServiceProvider.GetRequiredService<SpatialRunHallDeparture>();
        var outcomes = await Task.WhenAll(departure.AcknowledgeAsync(source, order, default),
            other.AcknowledgeAsync(source, order, default));
        Assert.Single(outcomes, result => result.Status == SpatialHallDepartureStatus.Applied);
        Assert.Single(outcomes, result => result.Status == SpatialHallDepartureStatus.Replayed);
        var result = outcomes[0].View!;
        Assert.Equal(result, outcomes[1].View);
        Assert.Equal(source.RoomId, result.SourceRoomId);
        Assert.Equal(1, result.AppliedRunRevision);
        Assert.Equal(SpatialHallDepartureStatus.DuplicatePayload,
            (await departure.AcknowledgeAsync(source, order with { ExpectedRunRevision = 1 }, default)).Status);
        Assert.Equal(SpatialHallDepartureStatus.NotFound,
            (await departure.AcknowledgeAsync(source, order with { RequestId = Guid.NewGuid() }, default)).Status);

        var arrived = (await runs.GetByIdAsync(run.Id, default))!;
        Assert.Equal(run.Id, arrived.Id);
        Assert.Equal(2, arrived.Rooms.Count);
        Assert.Equal(1, arrived.Revision);
        Assert.Equal(ExplorationMode.Spatial, arrived.ExplorationMode);
        Assert.True(arrived.CurrentRoom.IsPalier);
        Assert.Equal(result.DestinationRoomId, arrived.CurrentRoomId.Value);
        Assert.Null(arrived.ActiveCombatId);
        Assert.Null(arrived.CurrentRoom.CurrentNodeId);
        Assert.All(arrived.Rooms, room => Assert.Empty(room.Nodes));
        Assert.Equal(arrived.MaxHp, arrived.CurrentHp);
        Assert.Equal(17, arrived.PlayerState.Mana);
        Assert.Equal(SpatialHallEncounterState.ScriptedDefeat, arrived.GetSpatialHallEncounterState(new(source.RoomId), Door));
        Assert.Empty(await seed.OutboxMessages.ToListAsync());
        Assert.Empty(await seed.RewardOffers.ToListAsync());
        Assert.Single(await seed.SpatialRunHallSessions.ToListAsync());

        var navigation = scope.ServiceProvider.GetRequiredService<SpatialRunHallNavigation>();
        var roomScope = source with { RoomId = arrived.CurrentRoomId.Value };
        var snapshot = await navigation.ReadAsync(roomScope, default);
        Assert.NotNull(snapshot.View);
        Assert.Equal(ISpatialRunPalierArrivalPreparation.LayoutKey, snapshot.View.LayoutKey);
        Assert.Equal(new SpatialCell(48, 72), snapshot.View.LastReachedCell);
        var movement = new SpatialPreviewOrder(
            Guid.NewGuid(), roomScope.RoomId, 0, snapshot.View.GeometryRevision, new(48, 71), null);
        var move = await navigation.MoveAsync(roomScope, movement, default);
        Assert.Equal(SpatialPreviewStatus.Ok, move.Status);
        Assert.Equal(1, move.View!.Revision);

        using var resumedScope = services.CreateScope();
        var resumedNavigation = resumedScope.ServiceProvider.GetRequiredService<SpatialRunHallNavigation>();
        var resumed = await resumedNavigation.OpenAsync(roomScope, default);
        Assert.Equal(SpatialPreviewStatus.Ok, resumed.Status);
        Assert.Equal(1, resumed.View!.Revision);
        Assert.Equal(roomScope.RoomId, resumed.View.RoomInstanceId);
        Assert.Equal(SpatialPreviewStatus.NotFound, (await resumedNavigation.OpenAsync(source, default)).Status);

        var repeatedMove = await resumedNavigation.MoveAsync(roomScope, movement, default);
        Assert.Equal(SpatialPreviewStatus.Ok, repeatedMove.Status);
        Assert.Equal(1, repeatedMove.View!.Revision);
        Assert.Equal(movement.RequestId, repeatedMove.View.Walk!.MovementId);
    }

    [Fact]
    public async Task Rejected_arrival_insert_rolls_back_duel_clearing_recovery_and_receipt()
    {
        var (schema, connection) = fixture.CreateContext();
        using var db = schema;
        using var services = Services(connection);
        using var scope = services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunRepository>();
        var (run, duel) = RunAtDoor(scripted: true);
        await runs.AddAsync(run, default);
        var source = new SpatialRunScope(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);
        var order = new SpatialHallDepartureOrder(Guid.NewGuid(), duel.Value, run.Revision);
        var departure = scope.ServiceProvider.GetRequiredService<SpatialRunHallDeparture>();
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE spatial_run_hall_sessions ADD CONSTRAINT test_reject_arrival CHECK (false) NOT VALID");
        await Assert.ThrowsAsync<DbUpdateException>(() => departure.AcknowledgeAsync(source, order, default));

        var rolledBack = (await runs.GetByIdAsync(run.Id, default))!;
        Assert.Equal(run.CurrentRoomId, rolledBack.CurrentRoomId);
        Assert.Equal(duel, rolledBack.ActiveCombatId);
        Assert.Equal(CombatStatus.ScriptedDefeat, rolledBack.ActiveTacticalCombat!.Status);
        Assert.Equal(1, rolledBack.CurrentHp);
        Assert.Equal(0, rolledBack.Revision);
        Assert.Null(rolledBack.GetSpatialHallDepartureReceipt(run.CurrentRoomId));
        Assert.Empty(await db.SpatialRunHallSessions.ToListAsync());

        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE spatial_run_hall_sessions DROP CONSTRAINT test_reject_arrival");
        Assert.Equal(SpatialHallDepartureStatus.Applied, (await departure.AcknowledgeAsync(source, order, default)).Status);
    }

    [Fact]
    public async Task Resumed_duel_rejects_an_old_tab_and_ids_from_prior_actions_without_consuming_the_exit()
    {
        var (schema, connection) = fixture.CreateContext();
        using var db = schema;
        using var services = Services(connection);
        using var scope = services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunRepository>();
        var turnRequestId = Guid.NewGuid();
        var (run, duel) = RunAtDoor(scripted: true, turnRequestId: turnRequestId);
        // Model a reload after the register, engagement and turn have already been saved.
        run.AcceptPersistedRevision(5);
        await runs.AddAsync(run, default);

        var source = new SpatialRunScope(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);
        var order = new SpatialHallDepartureOrder(Guid.NewGuid(), duel.Value, run.Revision);
        var departure = scope.ServiceProvider.GetRequiredService<SpatialRunHallDeparture>();
        Assert.Equal(SpatialHallDepartureStatus.StaleRun,
            (await departure.AcknowledgeAsync(source, order with { ExpectedRunRevision = 4 }, default)).Status);
        Assert.Equal(SpatialHallDepartureStatus.BadRequest,
            (await departure.AcknowledgeAsync(source, order with { ExpectedRunRevision = long.MaxValue }, default)).Status);

        var usedIds = new[]
        {
            run.GetSpatialHallGateReceipt(SpatialHallGateAction.Present)!.RequestId,
            run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, Door)!.RequestId,
            turnRequestId,
        };
        foreach (var requestId in usedIds)
        {
            Assert.Equal(SpatialHallDepartureStatus.DuplicatePayload,
                (await departure.AcknowledgeAsync(source, order with { RequestId = requestId }, default)).Status);
        }

        var unchanged = (await runs.GetByIdAsync(run.Id, default))!;
        Assert.Single(unchanged.Rooms);
        Assert.Equal(5, unchanged.Revision);
        Assert.Equal(duel, unchanged.ActiveCombatId);
        Assert.Equal(CombatStatus.ScriptedDefeat, unchanged.ActiveTacticalCombat!.Status);
        Assert.Equal(1, unchanged.CurrentHp);
        Assert.Null(unchanged.GetSpatialHallDepartureReceipt(unchanged.CurrentRoomId));
        Assert.Empty(await db.SpatialRunHallSessions.ToListAsync());

        var crossed = await departure.AcknowledgeAsync(source, order, default);
        Assert.Equal(SpatialHallDepartureStatus.Applied, crossed.Status);
        Assert.Equal(6, crossed.View!.AppliedRunRevision);
    }

    [Theory]
    [InlineData(false, true, true, SpatialHallDepartureStatus.DuelNotReady)]
    [InlineData(true, false, true, SpatialHallDepartureStatus.PalierUnavailable)]
    [InlineData(true, true, false, SpatialHallDepartureStatus.PalierUnavailable)]
    public async Task Unready_duel_or_missing_destination_never_moves_the_run(
        bool scripted, bool enableProfile, bool publishPalier, SpatialHallDepartureStatus expected)
    {
        var (seed, connection) = fixture.CreateContext();
        using var seedDb = seed;
        using var services = Services(connection, enableProfile, publishPalier);
        using var scope = services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunRepository>();
        var (run, duel) = RunAtDoor(scripted);
        await runs.AddAsync(run, default);
        var source = new SpatialRunScope(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);
        var outcome = await scope.ServiceProvider.GetRequiredService<SpatialRunHallDeparture>()
            .AcknowledgeAsync(source, new(Guid.NewGuid(), duel.Value, run.Revision), default);
        Assert.Equal(expected, outcome.Status);

        var reloaded = (await runs.GetByIdAsync(run.Id, default))!;
        Assert.Equal(run.CurrentRoomId, reloaded.CurrentRoomId);
        Assert.Equal(duel, reloaded.ActiveCombatId);
        Assert.Equal(0, reloaded.Revision);
        Assert.Null(reloaded.GetSpatialHallDepartureReceipt(run.CurrentRoomId));
        Assert.Empty(await seedDb.SpatialRunHallSessions.ToListAsync());
    }

    private static ServiceProvider Services(string connection, bool enableProfile = true, bool publishPalier = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:GameEngineDb"] = connection, ["Outbox:DispatcherEnabled"] = "false",
        }).Build();
        var services = new ServiceCollection().AddLogging().AddGameEngineApplication().AddGameEngineInfrastructure(config);
        if (!enableProfile) services.AddSingleton<ISpatialRunPalierArrivalPreparation, MissingArrival>();
        var hall = Definition(Room.HallCatalogKey, "Hall", [Room.PalierCatalogKey], 0);
        var palier = Definition(Room.PalierCatalogKey, "Palier", [], 1);
        services.AddSingleton<ICatalogContentGateway>(new StubCatalogContentGateway
        {
            RoomDefinitions = publishPalier ? [hall, palier] : [hall],
        });
        return services.BuildServiceProvider();
    }

    private static CatalogRoomDefinition Definition(string key, string name, string[] reachable, int depth) =>
        new(key, name, "", null, "Palais", "Common", "Threshold", depth, 99, 1, null, null, null,
            null, null, true, "palais", depth == 0, false, reachable);

    private sealed class MissingArrival : ISpatialRunPalierArrivalPreparation
    {
        public SpatialPreviewSession? Prepare(SpatialRunScope arrival) => null;
    }

    private static (Run, CombatId) RunAtDoor(bool scripted, Guid? turnRequestId = null)
    {
        var room = Room.CreateSpatial(0, RoomType.Threshold, "Threshold");
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var matrix = Common.TestEmotionalAffinityMatrix.Create();
        var run = Run.StartNew(Guid.NewGuid(), "spatial-departure", Room.InfiniteWayLayout, "matrix", room,
            DateTimeOffset.UtcNow, maxHp: 100, currentHp: 1, mana: 17, maxMana: 40,
            emotionalAffinityMatrix: matrix, explorationMode: ExplorationMode.Spatial);
        run.RecordSpatialHallGateDecision(new(Guid.NewGuid(), run.Revision, 0, 1, SpatialHallGateAction.Sign));
        run.RecordSpatialHallGateDecision(new(Guid.NewGuid(), run.Revision, 0, 1, SpatialHallGateAction.Present));
        var hero = Combatant.CreateAlly("character.player.self", "Porteur", "Guard", 100);
        var boss = Combatant.CreateEnemy(Run.HallExitGuardEnemyKey, "Him’Lit", "Boss", 9999);
        var duel = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, Door,
            [(hero, new SideBattlePosition(SideBattleRank.Front, 0))], [(boss, new SideBattlePosition(SideBattleRank.Front, 0))],
            DateTime.UtcNow, canFlee: false, emotionalAffinityMatrix: matrix);
        run.StartSpatialHallHimlit(duel, Door);
        run.RecordSpatialHallEngagement(Door, new(Guid.NewGuid(), run.Revision, 0, 1, duel.Id));
        if (turnRequestId is { } recordedTurn)
            run.RecordSpatialHallTurn(Door, duel.Id, recordedTurn, new string('a', 64));
        if (scripted)
        {
            duel.AdvanceToNextCombatant();
            duel.ResolveHallHimlit();
        }
        return (run, duel.Id);
    }
}
