using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Microsoft.Extensions.Logging;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Resolution;

public sealed class CombatResolutionServiceTests
{
    private static RewardOfferFactory CreateRewardOfferFactory()
    {
        return new RewardOfferFactory(
            new CombatRiskProfileResolver(),
            Mock.Of<ICatalogContentGateway>(),
            new EnemyLootRewardBuilder(Mock.Of<ICatalogContentGateway>()));
    }

    private static GroundLootBuilder CreateGroundLootBuilder()
    {
        return new GroundLootBuilder(Mock.Of<ICatalogContentGateway>());
    }

    private static (Run Run, TacticalCombat Combat) CreateReadyCombat(
        NodeEventType eventType, bool journalEnabled = false)
    {
        Run run;
        if (journalEnabled)
        {
            var roomWithTargetNode = TestGameEngineFactory.CreateThresholdRoomWithTargetInitialNode(eventType);
            run = Run.StartNew(
                playerId: Guid.NewGuid(),
                seed: "seed-unit-test-journal",
                generatorVersion: "gen-test",
                markovMatrixVersion: "markov-test",
                initialRoom: roomWithTargetNode.Room,
                startedAt: DateTimeOffset.UtcNow,
                journalEnabled: true,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
            TestGameEngineFactory.EnterNode(run, roomWithTargetNode.TargetNode);
        }
        else
        {
            run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(eventType).Run;
        }

        var ally = Combatant.CreateAlly("player.self", "Hero", "Fighter", 100, 0, []);
        var enemy = Combatant.CreateEnemy("enemy.sentinel", "Sentinel", "Guard", 80, []);
        var combat = TestTacticalCombatHelper.Create(run.Id, RoomId.New(), NodeId.New(), [ally], [enemy]);

        run.StartTacticalCombat(combat);

        return (run, combat);
    }

    private static (Run Run, TacticalCombat Combat) CreateCompletedCombat(
        NodeEventType eventType, bool journalEnabled = false)
    {
        var (run, combat) = CreateReadyCombat(eventType, journalEnabled);
        var enemy = combat.Enemies.Single();
        enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        combat.CompleteIfAllEnemiesDefeated();
        return (run, combat);
    }

    private static (Run Run, TacticalCombat Combat) CreateFailedCombat(
        NodeEventType eventType, bool journalEnabled = false)
    {
        var (run, combat) = CreateReadyCombat(eventType, journalEnabled);
        var ally = combat.Allies.Single();
        ally.ApplyVitalityDamage(ally.CurrentVitality);
        combat.FailIfAllAlliesDefeated();
        return (run, combat);
    }

    [Theory]
    [InlineData(RiskTier.Calme)]
    [InlineData(RiskTier.Perilleux)]
    [InlineData(RiskTier.Fatal)]
    public async Task CampaignVictoryIgnoresPersistedDangerTier(RiskTier oldTier)
    {
        var (run, combat) = CreateCompletedCombatWithRiskTier(oldTier);
        var gateway = new Mock<IPlayerProfileGateway>();
        var service = new CombatResolutionService(CreateRewardOfferFactory(), CreateGroundLootBuilder(), gateway.Object,
            Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        var offer = await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        offer!.CombatScaling!.DifficultyMultiplier.Should().Be(1.0);
        offer.CombatScaling.LootMultiplier.Should().Be(1.0);
        offer.CombatScaling.ReputationMultiplier.Should().Be(1.0);
        offer.Choices.First().Description.Should().Contain("10 PV");
        gateway.Verify(g => g.AwardCurrencyAsync(run.PlayerId, It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        gateway.Verify(g => g.AwardHimLitCurrencyAsync(run.PlayerId, It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ReopeningClassicRunIgnoresPersistedTacticalDanger()
    {
        var (run, _) = CreateReadyCombatWithRiskTier(RiskTier.Fatal);
        var stored = RunPersistenceMapper.ToEntity(run);
        stored.ActiveCombat!.TacticalRiskTier = nameof(RiskTier.Fatal);

        var reloaded = RunPersistenceMapper.ToDomain(stored);

        reloaded.RequireActiveTacticalCombat().RiskTier.Should().Be(RiskTier.Unrated);
        stored.ActiveCombat.TacticalRiskTier.Should().Be(nameof(RiskTier.Fatal));
    }

    [Fact]
    public async Task ApplyOutcomeAsync_ShouldNotAwardPermanentCurrencies_ForDeveloperSandboxVictory()
    {
        var roomWithTargetNode = TestGameEngineFactory.CreateThresholdRoomWithTargetInitialNode(
            NodeEventType.Combat,
            targetCombatRiskTier: RiskTier.Fatal);
        var run = Run.StartNew(
            playerId: Guid.NewGuid(),
            seed: "seed-developer-sandbox-combat",
            generatorVersion: "gen-test",
            markovMatrixVersion: "markov-test",
            initialRoom: roomWithTargetNode.Room,
            startedAt: DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create(),
            mode: RunMode.DeveloperSandbox);
        TestGameEngineFactory.EnterNode(run, roomWithTargetNode.TargetNode);

        var ally = Combatant.CreateAlly("player.self", "Hero", "Fighter", 100, 0, []);
        var enemy = Combatant.CreateEnemy("enemy.sentinel", "Sentinel", "Guard", 80, []);
        var combat = TestTacticalCombatHelper.Create(run.Id, RoomId.New(), NodeId.New(), [ally], [enemy]);
        run.StartTacticalCombat(combat);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        combat.CompleteIfAllEnemiesDefeated();

        var gateway = new Mock<IPlayerProfileGateway>();
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(),
            CreateGroundLootBuilder(),
            gateway.Object,
            Mock.Of<IOutboxWriter>(),
            Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        gateway.Verify(
            g => g.AwardCurrencyAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
        gateway.Verify(
            g => g.AwardHimLitCurrencyAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>
    /// Builds a ready-to-resolve combat whose triggering node has an explicit
    /// <see cref="RiskTier"/>, as legacy campaign snapshots may still contain.
    /// </summary>
    private static (Run Run, TacticalCombat Combat) CreateReadyCombatWithRiskTier(RiskTier riskTier, int enemyCount = 1)
    {
        var roomWithTargetNode = TestGameEngineFactory.CreateThresholdRoomWithTargetInitialNode(
            NodeEventType.Combat, targetCombatRiskTier: riskTier);

        var run = Run.StartNew(
            playerId: Guid.NewGuid(),
            seed: "seed-legacy-danger",
            generatorVersion: "gen-test",
            markovMatrixVersion: "markov-test",
            initialRoom: roomWithTargetNode.Room,
            startedAt: DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        TestGameEngineFactory.EnterNode(run, roomWithTargetNode.TargetNode);

        var ally = Combatant.CreateAlly("player.self", "Hero", "Fighter", 100, 0, []);
        var enemies = Enumerable.Range(0, enemyCount)
            .Select(i => Combatant.CreateEnemy($"enemy.sentinel.{i}", "Sentinel", "Guard", 80, []))
            .ToArray();
        var combat = TestTacticalCombatHelper.Create(run.Id, RoomId.New(), NodeId.New(), [ally], enemies);

        run.StartTacticalCombat(combat);

        return (run, combat);
    }

    private static (Run Run, TacticalCombat Combat) CreateCompletedCombatWithRiskTier(RiskTier riskTier, int enemyCount = 1)
    {
        var (run, combat) = CreateReadyCombatWithRiskTier(riskTier, enemyCount);
        foreach (var enemy in combat.Enemies)
        {
            enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        }
        combat.CompleteIfAllEnemiesDefeated();
        return (run, combat);
    }

    [Fact]
    public async Task ApplyOutcomeAsync_ShouldAppendJournalEntry_OnVictory_WhenJournalEnabled()
    {
        var (run, combat) = CreateCompletedCombat(NodeEventType.Combat, journalEnabled: true);
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(), CreateGroundLootBuilder(), Mock.Of<IPlayerProfileGateway>(), Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        run.JournalEntries.Should().ContainSingle(entry => entry.Text.Contains("Sentinel") && entry.Text.Contains("vaincu"));
    }

    [Fact]
    public async Task ApplyOutcomeAsync_ShouldAppendJournalEntry_OnDefeat_WhenJournalEnabled()
    {
        var (run, combat) = CreateFailedCombat(NodeEventType.Combat, journalEnabled: true);
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(), CreateGroundLootBuilder(), Mock.Of<IPlayerProfileGateway>(), Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        run.JournalEntries.Should().ContainSingle(entry => entry.Text.Contains("Sentinel") && entry.Text.Contains("survécu"));
    }

    [Fact]
    public async Task ApplyOutcomeAsync_ShouldNotAppendJournalEntry_WhenJournalDisabled()
    {
        var (run, combat) = CreateCompletedCombat(NodeEventType.Combat, journalEnabled: false);
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(), CreateGroundLootBuilder(), Mock.Of<IPlayerProfileGateway>(), Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        run.JournalEntries.Should().BeEmpty();
    }
}
