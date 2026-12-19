using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialHallEncounterTests
{
    [Fact]
    public void Victory_is_bound_and_persisted_without_a_graph_selection()
    {
        var run = CreateRun();
        var site = NodeId.New();
        var combat = CreateCombat(run, site);
        var originalAvailable = run.CurrentRoom.AvailableNodes.Select(node => node.Id).ToArray();
        run.ApplyVitalityLoss(20);
        run.AddRunModifier(RunModifier.Create(RunModifierType.RoomTraversalHpDrain, 1,
            RunModifierDuration.UntilRunEnds, "PalaceLaw", "law-devoration"));
        run.PlayerState.GainGuard(4);

        Assert.Equal(SpatialHallEncounterState.Available, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        run.StartSpatialHallCombat(combat, site);
        Assert.Equal(combat.Id, run.ActiveCombatId);
        Assert.Equal(SpatialHallEncounterState.Active, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        Assert.Throws<DomainException>(() => run.CompleteActiveCombat(combat.Id));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, NodeId.New()), NodeId.New()));
        Assert.Throws<DomainException>(() => run.CompleteActiveCombat());

        run = Roundtrip(run);
        combat = run.RequireActiveTacticalCombat();
        Assert.Equal(SpatialHallEncounterState.Active, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        var enemy = Assert.Single(combat.Enemies);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        combat.OnCombatantDefeated(enemy.Id.Value);
        combat.CompleteIfAllEnemiesDefeated();
        var hpBeforeVictory = run.CurrentHp;
        run.CompleteActiveCombat();

        run = Roundtrip(run);
        Assert.Equal(hpBeforeVictory + 2, run.CurrentHp);
        Assert.Equal(0, run.PlayerState.Guard);
        Assert.False(run.HasActiveCombat);
        Assert.Null(run.CurrentRoom.CurrentNodeId);
        Assert.False(run.CurrentRoom.HallExitGuardDefeated);
        Assert.Equal(originalAvailable, run.CurrentRoom.AvailableNodes.Select(node => node.Id));
        Assert.Equal(SpatialHallEncounterState.Won, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        Assert.Equal(SpatialHallEncounterState.Available, run.GetSpatialHallEncounterState(RoomId.New(), site));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, site), site));
        Assert.Throws<DomainException>(() => run.CompleteActiveCombat());
        Assert.Throws<DomainException>(() => run.ExitMidRoom(DateTimeOffset.UtcNow));

        var anotherSite = NodeId.New();
        run.StartSpatialHallCombat(CreateCombat(run, anotherSite), anotherSite);
        Assert.Equal(SpatialHallEncounterState.Active, run.GetSpatialHallEncounterState(run.CurrentRoomId, anotherSite));
    }

    [Fact]
    public void Flee_consumes_the_site_separately_and_never_awards_victory()
    {
        var run = CreateRun();
        var site = NodeId.New();
        var combat = CreateCombat(run, site, canFlee: true);
        run.ApplyVitalityLoss(20);
        run.AddRunModifier(RunModifier.Create(RunModifierType.RoomTraversalHpDrain, 1,
            RunModifierDuration.UntilRunEnds, "PalaceLaw", "law-devoration"));
        run.PlayerState.GainGuard(4);
        run.StartSpatialHallCombat(combat, site);

        Assert.Throws<DomainException>(() => run.EscapeActiveCombat());
        combat.Flee();
        run.EscapeActiveCombat();
        run = Roundtrip(run);

        Assert.False(run.HasActiveCombat);
        Assert.False(run.HasPendingRewardOffer);
        Assert.Equal(20, run.CurrentHp);
        Assert.Equal(0, run.PlayerState.Guard);
        Assert.Null(run.CurrentRoom.CurrentNodeId);
        Assert.False(run.CurrentRoom.HallExitGuardDefeated);
        Assert.Equal(SpatialHallEncounterState.Fled, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, site), site));
    }

    [Fact]
    public void Defeat_ends_the_run_and_is_not_reported_as_a_victory()
    {
        var run = CreateRun();
        var site = NodeId.New();
        var combat = CreateCombat(run, site);
        run.StartSpatialHallCombat(combat, site);
        var ally = Assert.Single(combat.Allies);
        ally.ApplyVitalityDamage(ally.CurrentVitality);
        combat.OnCombatantDefeated(ally.Id.Value);
        combat.FailIfAllAlliesDefeated();
        run.FailActiveCombat(DateTimeOffset.UtcNow);
        run = Roundtrip(run);

        Assert.Equal(RunStatus.Resolved, run.Status);
        Assert.Equal(RunOutcome.Defeat, run.Outcome);
        Assert.False(run.HasActiveCombat);
        Assert.Null(run.CurrentRoom.CurrentNodeId);
        Assert.Equal(SpatialHallEncounterState.Defeated, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
    }

    [Fact]
    public void Launch_requires_an_authorized_hall_and_exact_ordinary_engagement()
    {
        var site = NodeId.New();
        var run = CreateRun();
        AssertRejected(CreateRun(mode: ExplorationMode.LegacyNode));
        AssertRejected(CreateRun(isHall: false));
        AssertRejected(CreateRun(gameMode: RunMode.DeveloperSandbox));

        Assert.Throws<DomainException>(() => run.StartTacticalCombat(CreateCombat(run, site)));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, NodeId.New()), site));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, site, roomId: RoomId.New()), site));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, site, runId: RunId.New()), site));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, site), default));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(
            CreateCombat(run, site, enemyKey: Run.HallExitGuardEnemyKey), site));
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(
            CreateCombat(run, run.CurrentRoom.AvailableNodes.First().Id), run.CurrentRoom.AvailableNodes.First().Id));

        run.SetPendingRewardOffer(RewardOfferId.New());
        AssertRejected(run);
        run.ClearPendingRewardOffer();
        var activeSite = NodeId.New();
        run.StartSpatialHallCombat(CreateCombat(run, activeSite), activeSite);
        Assert.Throws<DomainException>(() => run.StartSpatialHallCombat(CreateCombat(run, site), site));

        var selected = CreateRun();
        selected.CurrentRoom.SelectNode(selected.CurrentRoom.AvailableNodes.First().Id);
        AssertRejected(selected);

        var visited = CreateRun();
        visited.CurrentRoom.SelectNode(visited.CurrentRoom.AvailableNodes.First().Id);
        visited.ResolveCurrentEvent();
        AssertRejected(visited);

        var closed = CreateRun();
        closed.Abandon(DateTimeOffset.UtcNow);
        AssertRejected(closed);

        void AssertRejected(Run invalid)
        {
            Assert.Throws<DomainException>(() => invalid.StartSpatialHallCombat(CreateCombat(invalid, site), site));
            Assert.False(invalid.HasActiveCombat);
            Assert.Equal(SpatialHallEncounterState.Available, invalid.GetSpatialHallEncounterState(invalid.CurrentRoomId, site));
        }
    }

    private static Run Roundtrip(Run run) => RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));

    private static Run CreateRun(ExplorationMode mode = ExplorationMode.Spatial, bool isHall = true,
        RunMode gameMode = RunMode.Normal)
    {
        var room = TestGameEngineFactory.CreateThresholdRoom(NodeEventType.Combat);
        if (isHall)
            room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        return Run.StartNew(Guid.NewGuid(), "spatial-encounter", Room.InfiniteWayLayout, "matrix", room,
            DateTimeOffset.UtcNow, mode: gameMode, explorationMode: mode,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
    }

    private static TacticalCombat CreateCombat(Run run, NodeId site, bool canFlee = false,
        RunId? runId = null, RoomId? roomId = null, string enemyKey = "enemy.sentinel")
    {
        var ally = Combatant.CreateAlly("player.self", "Hero", "Fighter", 100);
        var enemy = Combatant.CreateEnemy(enemyKey, "Z Foe", "Guard", 80);
        return TacticalCombat.Create(CombatId.New(), runId ?? run.Id, roomId ?? run.CurrentRoomId, site,
            [(ally, new SideBattlePosition(SideBattleRank.Back, 0))],
            [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))], DateTime.UtcNow, canFlee: canFlee,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
    }
}
