using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialRunHallCombatStartTests
{
    private static readonly SpatialCell Site = new(4, 4);
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Starting_and_replaying_uses_the_same_combat_without_reselecting_a_node()
    {
        var fixture = new Fixture();
        var order = Order();
        var accepted = await fixture.Start(order);
        Assert.Equal(SpatialHallStartStatus.Started, accepted.Status);
        Assert.Equal(SpatialHallEncounterState.Active, accepted.View!.EncounterState);
        Assert.Equal(1, accepted.View.RunRevision);
        Assert.Null(fixture.Run.CurrentRoom.CurrentNodeId);

        fixture.Reload();
        var replay = await fixture.Start(order);
        Assert.Equal(SpatialHallStartStatus.Replayed, replay.Status);
        Assert.Equal(accepted.View.CombatId, replay.View!.CombatId);
        Assert.Equal(1, replay.View.RunRevision);
        Assert.Empty(replay.View.OpeningEvents);

        Assert.Equal(SpatialHallStartStatus.DuplicatePayload,
            (await fixture.Start(order with { ExpectedMovementRevision = 1 })).Status);
        Assert.Equal(SpatialHallStartStatus.StaleRun, (await fixture.Start(Order())).Status);
        Assert.Equal(1, fixture.Prepared);
        fixture.Repository.Verify(repo => repo.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_victory_during_the_opening_settles_and_persists_its_reward_once_before_replay()
    {
        var fixture = new Fixture(completeOpening: true);
        var order = Order();
        var accepted = await fixture.Start(order);
        Assert.Equal(SpatialHallStartStatus.Started, accepted.Status);
        Assert.Equal(SpatialHallEncounterState.Won, accepted.View!.EncounterState);
        Assert.True(fixture.Run.HasPendingRewardOffer);
        Assert.False(fixture.Run.HasActiveCombat);

        fixture.Reload();
        var replay = await fixture.Start(order);
        Assert.Equal(SpatialHallStartStatus.Replayed, replay.Status);
        Assert.Equal(accepted.View.CombatId, replay.View!.CombatId);
        Assert.Equal(SpatialHallEncounterState.Won, replay.View.EncounterState);
        fixture.Repository.Verify(repo => repo.UpdateWithRewardAsync(It.IsAny<Run>(), It.IsAny<RewardOffer>(),
            It.IsAny<CancellationToken>()), Times.Once);
        fixture.Repository.Verify(repo => repo.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Start_refuses_missing_scope_out_of_range_ongoing_walk_and_stale_revisions()
    {
        var order = Order();
        var far = new Fixture(position: new(0, 0));
        Assert.Equal(SpatialHallStartStatus.OutOfRange, (await far.Start(order)).Status);
        Assert.Equal(SpatialHallStartStatus.StaleRun, (await far.Start(order with { ExpectedRunRevision = 1 })).Status);
        Assert.Equal(SpatialHallStartStatus.StaleMovement, (await far.Start(order with { ExpectedMovementRevision = 1 })).Status);
        Assert.Equal(SpatialHallStartStatus.StaleGeometry, (await far.Start(order with { ExpectedGeometryRevision = 2 })).Status);
        Assert.Equal(SpatialHallStartStatus.BadRequest, (await far.Start(order with { RequestId = Guid.Empty })).Status);
        Assert.Equal(SpatialHallStartStatus.NotFound,
            (await far.Service.StartWatcherAsync(far.Scope with { OwnerId = Guid.NewGuid() }, order, default)).Status);

        var wall = new Fixture(position: new(2, 4), blocked: [new(3, 4)]);
        Assert.Equal(SpatialHallStartStatus.Obscured, (await wall.Start(order)).Status);
        var walking = new Fixture(position: new(4, 3), walking: true);
        Assert.Equal(SpatialHallStartStatus.NotArrived, (await walking.Start(order)).Status);
        var absent = new Fixture();
        absent.Snapshot = null;
        Assert.Equal(SpatialHallStartStatus.NotArrived, (await absent.Start(order)).Status);
        Assert.All(new[] { far, wall, walking, absent }, f => Assert.Equal(0, f.Prepared));
    }

    [Fact]
    public async Task An_unpublished_Watcher_never_creates_a_fallback_battle()
    {
        var fixture = new Fixture(published: false);
        var result = await fixture.Start(Order());
        Assert.Equal(SpatialHallStartStatus.EncounterUnavailable, result.Status);
        Assert.Equal(0, fixture.Prepared);
        Assert.False(fixture.Run.HasActiveCombat);
    }

    private static SpatialHallStartOrder Order() => new(Guid.NewGuid(), 0, 0, 1);

    private sealed class Fixture : ISpatialRunCombatTransaction, ISpatialHallPreviewLayout, ISpatialHallWatcherCombatPreparation
    {
        private readonly bool _completeOpening;
        public Run Run { get; private set; }
        public SpatialPreviewLayout Hall { get; }
        public SpatialPreviewSession? Snapshot { get; set; }
        public SpatialRunHallCombatStart Service { get; }
        public SpatialRunScope Scope { get; }
        public int Prepared { get; private set; }
        public Mock<IRunRepository> Repository { get; } = new(MockBehavior.Strict);

        public Fixture(SpatialCell? position = null, SpatialCell[]? blocked = null, bool walking = false,
            bool completeOpening = false, bool published = true)
        {
            _completeOpening = completeOpening;
            var room = TestGameEngineFactory.CreateThresholdRoom(NodeEventType.Combat);
            room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
            Run = Run.StartNew(Guid.NewGuid(), "spatial-start", Room.InfiniteWayLayout, "matrix", room, Now,
                explorationMode: ExplorationMode.Spatial, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            Scope = new(Run.PlayerId, Run.Id.Value, Run.CurrentRoomId.Value);
            var cell = position ?? Site;
            Hall = new("test", 1, .25, cell, new SpatialNavigationGrid(9, 9, blocked ?? []), Watcher: new(Site, 1.25));
            Snapshot = new(Run.PlayerId, room.Id.Value, Hall.Key, 1, 0, 0, cell,
                walking ? new SpatialPreviewWalk(Guid.NewGuid(), Now, [cell, Site]) : null, []);

            Repository.Setup(repo => repo.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()))
                .Callback<Run, CancellationToken>((run, _) => run.AcceptPersistedRevision(run.Revision + 1))
                .Returns(Task.CompletedTask);
            Repository.Setup(repo => repo.UpdateWithRewardAsync(It.IsAny<Run>(), It.IsAny<RewardOffer>(), It.IsAny<CancellationToken>()))
                .Callback<Run, RewardOffer, CancellationToken>((run, _, _) => run.AcceptPersistedRevision(run.Revision + 1))
                .Returns(Task.CompletedTask);
            var resolution = new Mock<ICombatResolutionService>(MockBehavior.Strict);
            resolution.Setup(service => service.ApplyOutcomeAsync(It.IsAny<Run>(), It.IsAny<ICombatContext>(),
                    It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Returns((Run run, ICombatContext _, DateTimeOffset _, CancellationToken _) =>
                {
                    run.CompleteActiveCombat();
                    var offer = RewardOffer.Create(RewardSource.Combat,
                        [RewardChoice.Create(RewardType.Decline, "Quitter", "Sans récompense", "decline")]);
                    run.SetPendingRewardOffer(offer.Id);
                    return Task.FromResult<RewardOffer?>(offer);
                });
            var catalog = new StubCatalogContentGateway
            {
                ActiveEnemyDefinitions = published ? [
                    new CatalogEnemyDefinition(TacticalCombat.WatcherKey, "Le Veilleur", "Gardien du Hall", "Guard",
                        ["Threshold"], 2, 1, 5, ["hall"], ["skill.hall.watcher.attack"], 2,
                        BoundRoomKeys: [Room.HallCatalogKey])
                ] : [],
            };
            Service = new(this, this, new FixedTime(), catalog, this, resolution.Object, Repository.Object);
        }

        public Task<SpatialHallStartResult> Start(SpatialHallStartOrder order) =>
            Service.StartWatcherAsync(Scope, order, default);

        public void Reload() => Run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(Run));

        public async Task<T?> ExecuteAsync<T>(SpatialRunScope scope,
            Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action, CancellationToken ct) where T : class =>
            scope == (Scope with { OrdinaryBattle = true }) ? await action(Run, Snapshot, ct) : null;

        public Task<SpatialHallPreparedBattle> PrepareAsync(Run run, NodeId siteId, CatalogEnemyDefinition? resident, CancellationToken ct)
        {
            Prepared++;
            Assert.Equal(TacticalCombat.WatcherKey, resident!.Key);
            var ally = Combatant.CreateAlly("player.self", "Hero", "Fighter", 100);
            var enemy = Combatant.CreateEnemy(resident!.Key, resident.DisplayName, "Guard", 80);
            var combat = TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoomId, siteId,
                [(ally, new SideBattlePosition(SideBattleRank.Back, 0))], [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))],
                Now.UtcDateTime, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            run.StartSpatialHallCombat(combat, siteId);
            if (_completeOpening)
            {
                enemy.ApplyVitalityDamage(enemy.CurrentVitality);
                combat.OnCombatantDefeated(enemy.Id.Value);
                combat.CompleteIfAllEnemiesDefeated();
            }
            return Task.FromResult(new SpatialHallPreparedBattle(combat, []));
        }
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
