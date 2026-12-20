using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Outbox;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfSpatialRunCombatTransactionTests(GameEnginePostgresFixture fixture)
{
    [Fact]
    public async Task Run_reward_and_outbox_are_invisible_until_commit_and_all_rollback_together()
    {
        var (db, connectionString) = fixture.CreateContext();
        using var owner = db;
        var runs = new EfRunRepository(db);
        var run = NewRun();
        var scope = Scope(run);
        var site = NodeId.New();
        await runs.AddAsync(run, default);
        await SeedPositionAsync(db, scope);
        var transaction = new EfSpatialRunCombatTransaction(db, runs);

        await transaction.ExecuteAsync(scope, async (current, _, ct) =>
        {
            StartBattle(current, site);
            await runs.UpdateAsync(current, ct);
            return new object();
        }, default);
        var wonCombatId = Guid.Empty;
        var awardId = Guid.Empty;
        var attempt = 0;
        var writer = new EfOutboxWriter(db);

        async Task<object> Settle(Run current, SpatialPreviewSession? snapshot, CancellationToken ct)
        {
            Assert.NotNull(snapshot);
            var combat = current.RequireActiveTacticalCombat();
            wonCombatId = combat.Id.Value;
            var enemy = Assert.Single(combat.Enemies);
            enemy.MarkDefeated();
            combat.CompleteIfAllEnemiesDefeated();
            current.CompleteActiveCombat();
            var reward = RewardOffer.Create(RewardSource.Combat,
                [RewardChoice.Create(RewardType.MemoryFragment, "A", "B", "test.atomic")]);
            awardId = reward.Id.Value;
            current.SetPendingRewardOffer(reward.Id);
            await writer.WriteAsync(new CombatVictoryPalaceShardsIntegrationEvent(wonCombatId, scope.RunId,
                scope.OwnerId, 5), ct);
            await runs.UpdateWithRewardAsync(current, reward, ct);
            Assert.Equal(2, current.Revision);
            using var observer = fixture.CreateContext(connectionString);
            Assert.Equal(1, await observer.Runs.Select(entity => entity.Revision).SingleAsync(ct));
            Assert.Empty(await observer.RewardOffers.ToListAsync(ct));
            Assert.Empty(await observer.OutboxMessages.ToListAsync(ct));
            if (++attempt == 1) throw new OperationCanceledException("fail after all saves");
            return new object();
        }

        await Assert.ThrowsAsync<OperationCanceledException>(() => transaction.ExecuteAsync(scope, Settle, default));
        Assert.Null(db.Database.CurrentTransaction);
        Assert.False(db.ChangeTracker.HasChanges());
        var rolledBack = await runs.GetByIdAsync(run.Id, default);
        Assert.NotNull(rolledBack);
        Assert.Equal(1, rolledBack.Revision);
        Assert.Equal(SpatialHallEncounterState.Active, rolledBack.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        Assert.Equal(wonCombatId, rolledBack.ActiveCombatId!.Value.Value);
        Assert.Empty(await db.RewardOffers.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());

        Assert.NotNull(await transaction.ExecuteAsync(scope, Settle, default));
        using var afterCommit = fixture.CreateContext(connectionString);
        var committed = await new EfRunRepository(afterCommit).GetByIdAsync(run.Id, default);
        Assert.NotNull(committed);
        Assert.Equal(2, committed.Revision);
        Assert.Null(committed.ActiveCombatId);
        Assert.Equal(awardId, committed.PendingRewardOfferId!.Value.Value);
        Assert.Equal(SpatialHallEncounterState.Won, committed.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        Assert.Equal(awardId, await afterCommit.RewardOffers.Select(entity => entity.Id).SingleAsync());
        Assert.Equal(wonCombatId, await afterCommit.OutboxMessages.Select(entity => entity.Id).SingleAsync());
    }

    [Fact]
    public async Task Movement_waits_on_the_authority_row_and_cannot_move_after_combat_starts()
    {
        var (owner, connectionString) = fixture.CreateContext();
        using var setup = owner;
        var runs = new EfRunRepository(owner);
        var run = NewRun();
        var scope = Scope(run);
        await runs.AddAsync(run, default);
        var initial = await SeedPositionAsync(owner, scope);
        using var motion = fixture.CreateContext(connectionString);
        await motion.Database.OpenConnectionAsync();
        var movePid = ((NpgsqlConnection)motion.Database.GetDbConnection()).ProcessID;
        Task<bool>? moving = null;
        var transaction = new EfSpatialRunCombatTransaction(owner, runs);

        var result = await transaction.ExecuteAsync(scope, async (latest, snapshot, ct) =>
        {
            Assert.Equivalent(initial, snapshot);
            moving = new EfSpatialRunHallStore(motion).For(scope).TrySaveAsync(initial with
            {
                StableCell = new SpatialCell(6, 5), MovementRevision = 1, StorageRevision = 1,
            }, 0, ct);
            using var observer = fixture.CreateContext(connectionString);
            Assert.True(await WaitForLock(observer, movePid, moving), "a movement order must wait for the engagement lock");
            StartBattle(latest, NodeId.New());
            await runs.UpdateAsync(latest, ct);
            return new object();
        }, default);
        Assert.NotNull(result);
        Assert.NotNull(moving);
        Assert.False(await moving.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(0, await owner.SpatialRunHallSessions.Select(state => state.StorageRevision).SingleAsync());
    }

    [Fact]
    public async Task A_second_engagement_observes_the_committed_run_revision_before_invoking_its_callback()
    {
        var (owner, connectionString) = fixture.CreateContext();
        using var setup = owner;
        var runs = new EfRunRepository(owner);
        var run = NewRun();
        var scope = Scope(run);
        await runs.AddAsync(run, default);
        using var contender = fixture.CreateContext(connectionString);
        await contender.Database.OpenConnectionAsync();
        var contenderPid = ((NpgsqlConnection)contender.Database.GetDbConnection()).ProcessID;
        var competingRuns = new EfRunRepository(contender);
        var competing = new EfSpatialRunCombatTransaction(contender, competingRuns);
        Task<SeenRevision?>? second = null;
        var callbacks = 0;

        await new EfSpatialRunCombatTransaction(owner, runs).ExecuteAsync(scope, async (latest, _, ct) =>
        {
            StartBattle(latest, NodeId.New());
            await runs.UpdateAsync(latest, ct);
            second = competing.ExecuteAsync(scope, (current, _, _) =>
            {
                Interlocked.Increment(ref callbacks);
                Assert.True(current.HasActiveCombat);
                return Task.FromResult(new SeenRevision(current.Revision, Accepted: current.Revision == 0));
            }, ct);
            using var observer = fixture.CreateContext(connectionString);
            Assert.True(await WaitForLock(observer, contenderPid, second), "the second engagement must wait");
            return new object();
        }, default);

        Assert.NotNull(second);
        Assert.Equal(new SeenRevision(1, Accepted: false), await second.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(1, callbacks);
    }

    [Fact]
    public async Task Only_the_owner_of_a_spatial_Hall_can_execute_even_when_the_run_is_terminal()
    {
        var (db, _) = fixture.CreateContext();
        using var owner = db;
        var runs = new EfRunRepository(db);
        var legacy = NewRun(ExplorationMode.LegacyNode);
        var offHall = NewRun(hallKey: Room.PalierCatalogKey);
        var spatial = NewRun();
        var wrongMode = NewRun(mode: RunMode.DeveloperSandbox);
        foreach (var run in new[] { legacy, offHall, spatial, wrongMode })
            await runs.AddAsync(run, default);
        await SeedPositionAsync(db, Scope(spatial));
        spatial.Abandon(DateTimeOffset.UtcNow);
        await runs.UpdateAsync(spatial, default);
        var transaction = new EfSpatialRunCombatTransaction(db, runs);
        var scope = Scope(spatial);
        foreach (var denied in new[] {
            scope with { OwnerId = Guid.NewGuid() }, scope with { RoomId = Guid.NewGuid() },
            scope with { RunId = Guid.NewGuid() }, Scope(legacy), Scope(offHall), Scope(wrongMode),
        })
            Assert.Null(await transaction.ExecuteAsync<object>(denied, (_, _, _) => throw new Exception("unauthorized callback"), default));

        Assert.NotNull(await transaction.ExecuteAsync(scope, (current, position, _) =>
        {
            Assert.Equal(RunStatus.Resolved, current.Status);
            Assert.NotNull(position);
            return Task.FromResult(new object());
        }, default));
    }

    private sealed record SeenRevision(long Revision, bool Accepted);

    private static async Task<bool> WaitForLock(Leds.GameEngine.Infrastructure.Persistence.GameEngineDbContext observer,
        int pid, Task contender)
    {
        for (var attempt = 0; attempt < 160 && !contender.IsCompleted; attempt++)
        {
            var waiting = await observer.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value"
                FROM pg_stat_activity WHERE pid = {pid} AND wait_event_type = 'Lock'
                """).SingleAsync();
            if (waiting == 1) return true;
            await Task.Delay(25);
        }
        return false;
    }

    private static Run NewRun(ExplorationMode exploration = ExplorationMode.Spatial, string hallKey = Room.HallCatalogKey,
        RunMode mode = RunMode.Normal)
    {
        var room = Room.Create(0, RoomType.Memory, "test", null,
            [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
        room.AttachCatalogBinding(new(hallKey, "Salle de test", null, null, null, null, null, true));
        return Run.StartNew(Guid.NewGuid(), "spatial-hall-combat-transaction", Room.InfiniteWayLayout, "v1", room,
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: Common.TestEmotionalAffinityMatrix.Create(),
            explorationMode: exploration, mode: mode);
    }

    private static SpatialRunScope Scope(Run run) => new(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);

    private static async Task<SpatialPreviewSession> SeedPositionAsync(
        Leds.GameEngine.Infrastructure.Persistence.GameEngineDbContext db, SpatialRunScope scope)
    {
        var initial = new SpatialPreviewSession(scope.OwnerId, scope.RoomId, "hall.spatial.1", GeometryRevision: 1,
            StorageRevision: 0, MovementRevision: 0, StableCell: new(5, 5), Walk: null, Receipts: []);
        Assert.True(await new EfSpatialRunHallStore(db).For(scope).TryCreateAsync(initial, default));
        return initial;
    }

    private static void StartBattle(Run run, NodeId site)
    {
        var ally = Combatant.CreateAlly("ally", "A", "Warrior", 100, 0, []);
        var enemy = Combatant.CreateEnemy("enemy", "E", "Scout", 30, []);
        var position = new SideBattlePosition(SideBattleRank.Front, 0);
        run.StartSpatialHallCombat(TacticalCombat.Create(
            CombatId.New(), run.Id, run.CurrentRoomId, site, [(ally, position)], [(enemy, position)],
            DateTime.UtcNow, emotionalAffinityMatrix: run.EmotionalAffinityMatrix), site);
    }
}
