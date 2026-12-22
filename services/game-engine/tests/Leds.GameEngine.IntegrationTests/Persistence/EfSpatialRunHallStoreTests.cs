using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfSpatialRunHallStoreTests(GameEnginePostgresFixture fixture)
{
    [Fact]
    public async Task Hall_state_is_separate_from_preview_and_survives_the_Run_graph_rewrite()
    {
        var (initialContext, connectionString) = fixture.CreateContext();
        using var db = initialContext;
        db.Database.HasPendingModelChanges().Should().BeFalse();
        var run = NewRun();
        var runs = new EfRunRepository(db);
        await runs.AddAsync(run, default);

        var scope = Scope(run);
        var scopedStore = new EfSpatialRunHallStore(db);
        (await scopedStore.IsAvailableAsync(scope, default)).Should().BeTrue();
        var store = scopedStore.For(scope);
        (await store.ReadAsync(scope.OwnerId, default)).Should().BeNull();
        var initial = Session(scope);
        (await store.TryCreateAsync(initial, default)).Should().BeTrue();
        var updated = WithMovement(initial, new(5, 6));
        (await store.TrySaveAsync(updated, 0, default)).Should().BeTrue();

        (await db.Runs.AsNoTracking().SingleAsync()).Revision.Should().Be(0);
        (await db.OutboxMessages.CountAsync()).Should().Be(0);
        (await db.SpatialHallPreviewSessions.CountAsync()).Should().Be(0);

        run.AddMemoryFragment("keep-spatial-state");
        await runs.UpdateAsync(run, default);

        using var reload = fixture.CreateContext(connectionString);
        (await reload.Runs.AsNoTracking().SingleAsync()).Revision.Should().Be(1);
        var reopened = await new EfSpatialRunHallStore(reload).For(scope).ReadAsync(scope.OwnerId, default);
        reopened.Should().BeEquivalentTo(updated with
        {
            Patrol = SpatialPatrol.Begin(run.Seed, scope.RoomId, landing: false),
        }, "a legacy snapshot without a patrol is hydrated on read");
    }

    [Fact]
    public async Task Wrong_identity_noncanonical_room_or_unavailable_traversal_cannot_read_or_write()
    {
        var (initialContext, _) = fixture.CreateContext();
        using var db = initialContext;
        var runs = new EfRunRepository(db);
        var spatial = NewRun();
        var legacy = NewRun(ExplorationMode.LegacyNode);
        var otherRoom = NewRun(catalogKey: Room.PalierCatalogKey);
        var training = NewRun(mode: RunMode.DeveloperSandbox);
        var pendingReward = NewRun();
        pendingReward.SetPendingRewardOffer(RewardOfferId.New());
        var inBattle = NewRun();
        StartBattle(inBattle);
        var graphEngaged = NewRun();
        graphEngaged.SelectNode(graphEngaged.CurrentRoom.Nodes.Single().Id.Value);
        graphEngaged.ResolveCurrentEvent();
        graphEngaged.ProgressCurrentRoom();
        graphEngaged.CurrentRoom.State.Should().Be(RoomState.Active);
        graphEngaged.CurrentRoom.CurrentNodeId.Should().NotBeNull();
        foreach (var run in new[] { spatial, legacy, otherRoom, training, pendingReward, inBattle, graphEngaged })
            await runs.AddAsync(run, default);

        var root = new EfSpatialRunHallStore(db);
        var scope = Scope(spatial);
        var store = root.For(scope);
        var initial = Session(scope);
        (await store.TryCreateAsync(initial, default)).Should().BeTrue();
        (await store.ReadAsync(Guid.NewGuid(), default)).Should().BeNull();
        (await store.TrySaveAsync(WithMovement(initial with { OwnerId = Guid.NewGuid() }, new(5, 6)), 0, default))
            .Should().BeFalse();

        foreach (var denied in new[] {
            scope with { OwnerId = Guid.NewGuid() },
            scope with { RoomId = Guid.NewGuid() },
            Scope(legacy), Scope(otherRoom), Scope(training), Scope(pendingReward), Scope(inBattle),
            Scope(graphEngaged),
        })
        {
            (await root.IsAvailableAsync(denied, default)).Should().BeFalse();
            var unavailable = root.For(denied);
            (await unavailable.ReadAsync(denied.OwnerId, default)).Should().BeNull();
            var unauthorized = Session(denied);
            (await unavailable.TryCreateAsync(unauthorized, default)).Should().BeFalse();
            (await unavailable.TrySaveAsync(WithMovement(unauthorized, new(5, 6)), 0, default))
                .Should().BeFalse();
        }
        (await store.ReadAsync(scope.OwnerId, default)).Should().BeEquivalentTo(initial with
        {
            Patrol = SpatialPatrol.Begin(spatial.Seed, scope.RoomId, landing: false),
        });
    }

    [Fact]
    public async Task Concurrent_create_and_save_keep_one_order_per_revision()
    {
        var (initialContext, connectionString) = fixture.CreateContext();
        using var db = initialContext;
        var run = NewRun();
        await new EfRunRepository(db).AddAsync(run, default);
        var scope = Scope(run);

        using var leftContext = fixture.CreateContext(connectionString);
        using var rightContext = fixture.CreateContext(connectionString);
        var left = new EfSpatialRunHallStore(leftContext).For(scope);
        var right = new EfSpatialRunHallStore(rightContext).For(scope);
        var initial = Session(scope) with
        {
            Patrol = SpatialPatrol.Begin(run.Seed, scope.RoomId, landing: false) with { Distance = 12 },
        };
        var initialCompetitor = initial with { StableCell = new(7, 7) };
        var created = await Task.WhenAll(left.TryCreateAsync(initial, default),
            right.TryCreateAsync(initialCompetitor, default));
        created.Should().ContainSingle(result => result);

        var first = WithMovement(initial, new(5, 6));
        var second = WithMovement(initial, new(6, 5));
        var saved = await Task.WhenAll(left.TrySaveAsync(first, 0, default),
            right.TrySaveAsync(second, 0, default));
        saved.Should().ContainSingle(result => result);
        (await left.ReadAsync(scope.OwnerId, default)).Should().BeEquivalentTo(saved[0] ? first : second);
        (await db.Runs.AsNoTracking().SingleAsync()).Revision.Should().Be(0);
    }

    [Fact]
    public async Task A_save_contending_with_abandonment_waits_then_fails_closed()
    {
        var (initialContext, connectionString) = fixture.CreateContext();
        using var db = initialContext;
        var run = NewRun();
        await new EfRunRepository(db).AddAsync(run, default);
        var scope = Scope(run);
        var initial = Session(scope);
        var root = new EfSpatialRunHallStore(db);
        (await root.For(scope).TryCreateAsync(initial, default)).Should().BeTrue();

        using var gate = fixture.CreateContext(connectionString);
        await using var mutation = await gate.Database.BeginTransactionAsync();
        await gate.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE runs SET status = 'Resolved', outcome = 'Abandon' WHERE id = {scope.RunId}
            """);

        using var contender = fixture.CreateContext(connectionString);
        await contender.Database.OpenConnectionAsync();
        var processId = ((NpgsqlConnection)contender.Database.GetDbConnection()).ProcessID;
        var save = new EfSpatialRunHallStore(contender).For(scope)
            .TrySaveAsync(WithMovement(initial, new(6, 5)), 0, default);

        var lockObserved = false;
        for (var attempt = 0; attempt < 160 && !save.IsCompleted; attempt++)
        {
            var waiting = await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value"
                FROM pg_stat_activity WHERE pid = {processId} AND wait_event_type = 'Lock'
                """).SingleAsync();
            if (waiting == 1)
            {
                lockObserved = true;
                break;
            }
            await Task.Delay(25);
        }

        await mutation.CommitAsync();
        (await save).Should().BeFalse();
        lockObserved.Should().BeTrue("the authority check must synchronize with an in-flight transition");
        (await root.IsAvailableAsync(scope, default)).Should().BeFalse();
        (await root.For(scope).ReadAsync(scope.OwnerId, default)).Should().BeNull();
        (await db.SpatialRunHallSessions.AsNoTracking().SingleAsync()).StorageRevision.Should().Be(0);
    }

    private static Run NewRun(ExplorationMode exploration = ExplorationMode.Spatial,
        string catalogKey = Room.HallCatalogKey, RunMode mode = RunMode.Normal)
    {
        var battle = MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, []);
        var room = Room.Create(0, RoomType.Memory, "test", null, [battle]);
        room.AttachCatalogBinding(new(catalogKey, "Salle de test", null, null, null, null, null, true));
        return Run.StartNew(Guid.NewGuid(), "spatial-hall-store", Room.InfiniteWayLayout, "v1", room,
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: Common.TestEmotionalAffinityMatrix.Create(),
            mode: mode, explorationMode: exploration);
    }

    private static void StartBattle(Run run)
    {
        var ally = Combatant.CreateAlly("ally", "A", "Warrior", 100, 0, []);
        var enemy = Combatant.CreateEnemy("enemy", "E", "Scout", 30, []);
        var position = new SideBattlePosition(SideBattleRank.Front, 0);
        var site = NodeId.New();
        run.StartSpatialHallCombat(TacticalCombat.Create(
            CombatId.New(), run.Id, run.CurrentRoom.Id, site, [(ally, position)], [(enemy, position)],
            DateTime.UtcNow, emotionalAffinityMatrix: run.EmotionalAffinityMatrix), site);
    }

    private static SpatialRunScope Scope(Run run) => new(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);

    private static SpatialPreviewSession Session(SpatialRunScope scope) =>
        new(scope.OwnerId, scope.RoomId, "hall.spatial.1", GeometryRevision: 1, StorageRevision: 0,
            MovementRevision: 0, StableCell: new(5, 5), Walk: null, Receipts: []);

    private static SpatialPreviewSession WithMovement(SpatialPreviewSession initial, SpatialCell destination)
    {
        var now = new DateTimeOffset(2026, 12, 19, 17, 0, 0, TimeSpan.Zero);
        var requestId = Guid.NewGuid();
        var walk = new SpatialPreviewWalk(requestId, now, [initial.StableCell, destination]);
        var order = new SpatialPreviewOrder(requestId, initial.RoomInstanceId, 0,
            initial.GeometryRevision, destination, StopMovementId: null);
        var view = new SpatialPreviewView(initial.RoomInstanceId, initial.LayoutKey, initial.GeometryRevision, 1,
            initial.StableCell, initial.StableCell.Column, initial.StableCell.Row, false, now, walk);
        return initial with
        {
            StorageRevision = 1,
            MovementRevision = 1,
            Walk = walk,
            Receipts = [new(order, view)],
        };
    }
}
