using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class PalaceCombatMemoryTests
{
    [Fact]
    public void NormalHallLearnsFromRepeatedActionsAndForgetsWhenPartySpreads()
    {
        var run = Hall();
        FinishFight(ref run, grouped: true);
        RunDto.FromDomain(run).PalaceMemory?.Label.Should().Be("Le Palais observe");
        // Persist the campaign state between fights; never rely on the same in-process objects.
        run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        FinishFight(ref run, grouped: true);
        RunDto.FromDomain(run).PalaceMemory?.Label.Should().Be("Formation repérée");
        FinishFight(ref run, grouped: false);
        RunDto.FromDomain(run).PalaceMemory?.Label.Should().Be("Le Palais observe");
        FinishFight(ref run, grouped: false);
        RunDto.FromDomain(run).PalaceMemory?.Label.Should().Be("Le Palais écoute");
        RunDto.FromDomain(Hall()).PalaceMemory?.Label.Should().Be("Le Palais écoute");
    }

    [Fact]
    public void RestoredSentinelUsesLearnedFrontInsteadOfCrowdedMiddleOnlyWhenOccupied()
    {
        var run = Hall();
        RunSeal(run, frontOccupied: true).Should().Equal("middle");
        FinishFight(ref run, grouped: true);
        FinishFight(ref run, grouped: true);
        RunSeal(run, frontOccupied: true).Should().Equal("front");
        RunSeal(run, frontOccupied: false).Should().Equal("middle");
    }

    [Fact]
    public void WorkshopDoesNotLearnOrSurfaceMemory()
    {
        var run = Hall(RunMode.DeveloperCombatTraining);
        FinishFight(ref run, grouped: true);
        RunDto.FromDomain(run).PalaceMemory.Should().BeNull();
    }

    private static Run Hall(RunMode mode = RunMode.Normal)
    {
        var nodes = new List<MapNode>();
        for (var row = 0; row < 6; row++)
            nodes.Add(TestGameEngineFactory.CreateMapNode(row == 5 ? NodeEventType.Exit : NodeEventType.Combat,
                row: row, parentNodeIds: nodes.Count == 0 ? [] : [nodes[^1].Id],
                initialState: NodeState.Available));
        var room = Room.Create(0, RoomType.Threshold, "Threshold",
            null, nodes);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, false));
        return Run.StartNew(Guid.NewGuid(), "memory", Room.InfiniteWayLayout, "matrix", room,
            DateTimeOffset.UnixEpoch, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), mode: mode);
    }

    private static void FinishFight(ref Run run, bool grouped)
    {
        var combat = BuildFight(run, grouped ? SideBattleRank.Front : SideBattleRank.Back, SideBattleRank.Front);
        run.SelectNode(combat.NodeId.Value);
        run.StartTacticalCombat(combat);
        combat.MarkActiveCombatantActed();
        combat.AdvanceToNextCombatant();
        // Restoring the aggregate between turns also restores the samples.
        run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        combat = run.RequireActiveTacticalCombat();
        combat.PalaceFormationActions.Should().Be(run.Mode == RunMode.Normal ? 1 : 0);
        combat.MarkActiveCombatantActed();
        foreach (var enemy in combat.Enemies) enemy.ApplyDamage(enemy.MaxVitality + enemy.Guard);
        combat.CompleteIfAllEnemiesDefeated();
        run.CompleteActiveCombat();
        run.ProgressCurrentRoom();
    }

    private static IReadOnlyCollection<string> RunSeal(Run run, bool frontOccupied)
    {
        var combat = BuildFight(run, SideBattleRank.Middle, frontOccupied ? SideBattleRank.Front : SideBattleRank.Back);
        // Independent rehearsal: project the same run memory through the persisted save, without changing its path.
        var snapshot = RunPersistenceMapper.ToEntity(run);
        var probe = RunPersistenceMapper.ToDomain(snapshot);
        probe.SelectNode(combat.NodeId.Value);
        probe.StartTacticalCombat(combat);
        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(probe))
            .RequireActiveTacticalCombat();
        var sentinelId = restored.Enemies.Single().Id.Value;
        while (restored.ActiveCombatantId != sentinelId) restored.AdvanceToNextCombatant();
        return new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(restored).Events.Single(e => e.SkillKey == TacticalCombat.SentinelSealKey)
            .SentinelSeal!.Ranks;
    }

    private static TacticalCombat BuildFight(Run run, SideBattleRank firstRank, SideBattleRank secondRank) =>
        TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoomId, run.CurrentRoom.AvailableNodes.First().Id,
            [(Hero("A", 22), new(firstRank, 0)), (Hero("B", 21), new(secondRank, 1)),
                (Hero("C", 20), new(firstRank, 2))],
            [(DeveloperSentinelTraining.Create(1, null, "Common"), new(SideBattleRank.Front, 0))],
            DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);

    private static Combatant Hero(string name, int speed) => Combatant.Create(CombatantId.New(), $"hero.{name}", name,
        CombatantSide.Player, "Guard", 600, 600, 0, 0, 25, 0, defense: 8, speed: speed);
}
