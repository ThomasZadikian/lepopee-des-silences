using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialHallHimlitCombatPreparationTests
{
    [Fact]
    public async Task Scripted_door_has_real_duel_cues_and_persists_without_resolving_a_graph_exit()
    {
        var run = CreateRun();
        var site = NodeId.New();
        var nodes = run.CurrentRoom.AvailableNodes.Select(node => node.Id).ToArray();
        PresentPass(run);
        var (preparation, enemyTurns) = CreatePreparation();

        var prepared = await preparation.PrepareAsync(run, site, default);
        var duel = prepared.Combat;
        var boss = Assert.Single(duel.Enemies);
        Assert.Equal(Run.HallExitGuardEnemyKey, boss.SourceDefinitionKey);
        Assert.Equal("Legendary", boss.Rarity);
        Assert.Empty(boss.Skills);
        Assert.False(duel.FleePermitted);
        Assert.Equal(site, duel.NodeId);
        Assert.Equal(run.ActiveCombatId, duel.Id);
        Assert.Equal(SpatialHallEncounterState.Active, run.GetSpatialHallEncounterState(run.CurrentRoomId, site));
        Assert.False(run.CurrentRoom.HallExitGuardDefeated);
        Assert.Null(run.CurrentRoom.CurrentNodeId);

        var startingMana = duel.Allies.ToDictionary(ally => ally.Id, ally => ally.Mana);
        for (var index = 0; index < duel.Allies.Count; index++)
        {
            Assert.Contains(duel.Allies, ally => ally.Id.Value == duel.ActiveCombatantId);
            duel.AdvanceToNextCombatant();
        }
        var rewrite = enemyTurns.PlayWhileEnemyHasInitiative(duel);
        Assert.Contains(rewrite.Events, evt => evt.Kind == "HimlitRewriteComplete");
        Assert.All(duel.Allies, ally =>
        {
            Assert.Equal(1, ally.CurrentVitality);
            Assert.Equal(startingMana[ally.Id], ally.Mana);
        });
        Assert.False(run.HasPendingRewardOffer);

        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var stored = Assert.IsType<TacticalCombat>(restored.ActiveTacticalCombat);
        Assert.Equal(CombatStatus.ScriptedDefeat, stored.Status);
        Assert.Null(stored.ActiveCombatantId);
        Assert.Equal(duel.Id, restored.ActiveCombatId);
        Assert.Equal(nodes, restored.CurrentRoom.AvailableNodes.Select(node => node.Id));
        Assert.Null(restored.CurrentRoom.CurrentNodeId);
        Assert.False(restored.CurrentRoom.HallExitGuardDefeated);
        Assert.Throws<DomainException>(() => restored.RequireActiveTacticalCombat());
    }

    [Fact]
    public async Task Signed_but_unpresented_pass_or_real_graph_id_cannot_start_duel()
    {
        var run = CreateRun();
        var (preparation, _) = CreatePreparation();
        var site = NodeId.New();
        await Assert.ThrowsAsync<DomainException>(() => preparation.PrepareAsync(run, site, default));
        run.RecordSpatialHallGateDecision(new(Guid.NewGuid(), run.Revision, 0, 1, SpatialHallGateAction.Sign));
        await Assert.ThrowsAsync<DomainException>(() => preparation.PrepareAsync(run, site, default));
        run.RecordSpatialHallGateDecision(new(Guid.NewGuid(), run.Revision, 0, 1, SpatialHallGateAction.Present));
        await Assert.ThrowsAsync<DomainException>(() => preparation.PrepareAsync(run, run.CurrentRoom.AvailableNodes.First().Id, default));
        Assert.False(run.HasActiveCombat);
        Assert.Null(run.CurrentRoom.CurrentNodeId);
    }

    private static void PresentPass(Run run)
    {
        run.RecordSpatialHallGateDecision(new(Guid.NewGuid(), run.Revision, 0, 1, SpatialHallGateAction.Sign));
        run.RecordSpatialHallGateDecision(new(Guid.NewGuid(), run.Revision, 0, 1, SpatialHallGateAction.Present));
    }

    private static Run CreateRun()
    {
        var room = TestGameEngineFactory.CreateThresholdRoom(NodeEventType.Combat);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "spatial-himlit", Room.InfiniteWayLayout, "matrix", room, DateTimeOffset.UtcNow,
            maxHp: 100, currentHp: 100, mana: 40, maxMana: 40,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), explorationMode: ExplorationMode.Spatial);
        var stats = RunCharacterStatSnapshot.Create(100, 12, 7, 0, 10, 10, 0, 40, 0);
        var keys = new[] { "character.player.self", "character.mina", "character.mane", "character.thomas" };
        var party = keys.Select(key => RunCharacterSnapshot.Create(Guid.NewGuid(), key, key, stats, [], emotionalRegisterCode: "Neutral"))
            .ToArray();
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur", party, DateTimeOffset.UtcNow));
        return run;
    }

    private static (SpatialHallHimlitCombatPreparation, TacticalEnemyTurnDriver) CreatePreparation()
    {
        var clock = new SystemClock();
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), clock, []);
        return (new(new CombatFactory(), new StubCatalogContentGateway(), new TacticalCombatFactory(), driver, clock), driver);
    }
}
