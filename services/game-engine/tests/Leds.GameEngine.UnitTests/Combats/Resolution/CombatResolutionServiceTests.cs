using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.SharedBuildingBlocks.Results;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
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
        NodeEventType eventType, bool journalEnabled = false, Combatant? enemy = null, Combatant? secondEnemy = null)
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
        enemy ??= Combatant.CreateEnemy("enemy.sentinel", "Sentinel", "Guard", 80, []);
        var enemies = secondEnemy is null ? new[] { enemy } : new[] { enemy, secondEnemy };
        var combat = TestTacticalCombatHelper.Create(run.Id, RoomId.New(), NodeId.New(), [ally], enemies);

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
        var outbox = new Mock<IOutboxWriter>();
        var service = new CombatResolutionService(CreateRewardOfferFactory(), CreateGroundLootBuilder(),
            outbox.Object, Mock.Of<ILogger<CombatResolutionService>>());

        var offer = await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        offer!.CombatScaling!.DifficultyMultiplier.Should().Be(1.0);
        offer.CombatScaling.LootMultiplier.Should().Be(1.0);
        var next = offer.Choices.Should().ContainSingle().Which;
        next.RewardType.Should().Be(RewardType.Decline);
        next.PayloadKey.Should().Be("combat:continue");
        run.PendingRewardOfferId.Should().Be(offer.Id);
        run.RunItems.Should().BeEmpty();
        run.GroundItems.Should().BeEmpty();
        offer.PalaceShardsAwarded.Should().BeInRange(2, 5);
        outbox.Verify(w => w.WriteAsync(It.Is<CombatVictoryPalaceShardsIntegrationEvent>(
            e => e.CombatId == combat.Id.Value && e.RunId == run.Id.Value && e.PlayerId == run.PlayerId
                && e.Amount == offer.PalaceShardsAwarded), It.IsAny<CancellationToken>()), Times.Once);

        var stored = RunPersistenceMapper.ToRewardOfferEntity(offer, run.Id.Value);
        RewardOfferDto.FromDomain(RunPersistenceMapper.ToRewardOfferDomain(stored))
            .PalaceShardsAwarded.Should().Be(offer.PalaceShardsAwarded);

        (await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow)).Should().BeNull();
        outbox.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task CampaignVictoryUsesOnlyActuallyRolledEnemyLoot(int dropPercent)
    {
        var (run, combat) = CreateCompletedCombat(NodeEventType.Combat);
        var enemy = combat.Enemies.Single();
        const string itemKey = "item.hall.authored-test";
        var item = new CatalogItemDefinitionSnapshot(itemKey, "v1",
            "Butin prévu", "Un objet défini pour cet ennemi.", null, "Consumable", "", "Common", "Both", "RuntimeRunOnly",
            "Additive", 10, true, true, EffectValue: 15, EffectRunType: "Heal");
        var catalog = new Mock<ICatalogContentGateway>();
        catalog.Setup(gateway => gateway.GetEnemyLootTableByKeyAsync(enemy.SourceKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CatalogEnemyLootTable("loot.hall", enemy.SourceKey, "", "", "v1", [new(itemKey, dropPercent)]));
        catalog.Setup(gateway => gateway.GetActiveGenericLootPoolAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CatalogGenericLootPool("loot.generic.fallback", "", "", "v1", [new(itemKey, 100)]));
        catalog.Setup(gateway => gateway.GetItemDefinitionByKeyAsync(itemKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<CatalogItemDefinitionSnapshot>.Success(item));
        var service = new CombatResolutionService(
            new RewardOfferFactory(new CombatRiskProfileResolver(), catalog.Object, new EnemyLootRewardBuilder(catalog.Object)),
            new GroundLootBuilder(catalog.Object), Mock.Of<IOutboxWriter>(),
            Mock.Of<ILogger<CombatResolutionService>>());

        var offer = (await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow))!;

        var choice = offer.Choices.Should().ContainSingle().Which;
        if (dropPercent == 100)
        {
            choice.PayloadKey.Should().StartWith($"item:{itemKey}:");
            choice.SourceEnemyKey.Should().Be(enemy.SourceKey);
        }
        else
        {
            choice.PayloadKey.Should().Be("combat:continue");
        }
        catalog.Verify(gateway => gateway.GetActiveGenericLootPoolAsync(It.IsAny<CancellationToken>()), Times.Never);
        run.RunItems.Should().BeEmpty();
        run.GroundItems.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(99, 1, 1)]
    [InlineData(100, 0, 2)]
    public async Task MajordomeVictoryNotifiesItsGuaranteedLootWithoutCreatingExtraGrants(
        int shardsAlreadyHeld, int shardBonusInBag, int shardBonusOnGround)
    {
        var butler = Combatant.CreateEnemy(TacticalCombat.ButlerKey, "Le Majordome", "Support", 145,
            rarity: "Rare", talentLoadout: new(5, 0, false, null, SideBattleRank.Back, []));
        var (run, combat) = CreateReadyCombat(NodeEventType.Combat, enemy: butler);
        var shard = new CatalogItemDefinitionSnapshot(RunItem.PalaceForgeShardKey, "v1",
            "Éclat de forge du Palais", "", null, "Consumable", "HallUpgrade", "Common",
            "NotUsable", "RuntimeRunOnly", "Additive", 100, false, false);
        var tea = new CatalogItemDefinitionSnapshot(TacticalCombat.ButlerTeaItem, "v1",
            "Reste de thé", "", null, "Consumable", "", "Rare", "Both", "RuntimeRunOnly",
            "Additive", 20, true, true, EffectValue: 35, EffectRunType: "HealAndManaRestorePercent",
            TacticalRange: 4, TacticalAreaShape: "Map");
        if (shardsAlreadyHeld > 0) run.AddRunItem(CatalogRunItemMapper.Create(shard, shardsAlreadyHeld));
        var catalog = new Mock<ICatalogContentGateway>();
        foreach (var item in new[] { shard, tea })
            catalog.Setup(gateway => gateway.GetItemDefinitionByKeyAsync(item.Key, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Result<CatalogItemDefinitionSnapshot>.Success(item));

        butler.ApplyVitalityDamage(butler.CurrentVitality);
        combat.CompleteIfAllEnemiesDefeated();
        var service = new CombatResolutionService(CreateRewardOfferFactory(), CreateGroundLootBuilder(),
            Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>(),
            catalog.Object);

        var offer = (await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow))!;
        var stored = RunPersistenceMapper.ToRewardOfferEntity(offer, run.Id.Value);
        var dto = RewardOfferDto.FromDomain(RunPersistenceMapper.ToRewardOfferDomain(stored));

        dto.BonusLoot.Should().BeEquivalentTo(new BonusLootEntryDto[]
        {
            new(shard.Key, shard.DisplayName, shard.Rarity, shardBonusInBag, shardBonusOnGround, "Le Majordome"),
            new(tea.Key, tea.DisplayName, tea.Rarity, 1, 0, "Le Majordome"),
        });
        run.RunItems.Single(item => item.DefinitionKey == shard.Key).Quantity.Should().Be(shardsAlreadyHeld + shardBonusInBag);
        run.GroundItems.Where(item => item.DefinitionKey == shard.Key).Sum(item => item.Quantity).Should().Be(shardBonusOnGround);
        run.RunItems.Single(item => item.DefinitionKey == tea.Key).Quantity.Should().Be(1);
        run.RunItems.Single(item => item.DefinitionKey == tea.Key).Origin!.ActorName.Should().Be("Le Majordome");
        offer.Choices.Should().ContainSingle().Which.PayloadKey.Should().Be("combat:continue");
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(19, 1, 1)]
    public async Task CampaignVictoryGrantsOneChromaticShardPerDefeatedInstanceWithoutDuplication(
        int shardsAlreadyHeld, int shardBonusInBag, int shardBonusOnGround)
    {
        const string shardKey = "item.palace-chromatic-shard";
        var first = Combatant.CreateEnemy("enemy.sentinel", "Sentinelle", "Guard", 80, rarity: "Chromatic");
        var second = Combatant.CreateEnemy("enemy.sentinel", "Sentinelle", "Guard", 80, rarity: "Chromatic");
        var (run, combat) = CreateReadyCombat(NodeEventType.Combat, enemy: first, secondEnemy: second);
        var shard = new CatalogItemDefinitionSnapshot(shardKey, "v1",
            "Éclat chromatique", "", null, "Consumable", "HallUpgrade", "Chromatic",
            "NotUsable", "RuntimeRunOnly", "Additive", 20, false, false);
        if (shardsAlreadyHeld > 0)
        {
            run.AddRunItem(CatalogRunItemMapper.Create(shard, shardsAlreadyHeld));
            // No spare Besace slot for a second shard stack.
            for (var index = 1; index < run.RunItemCapacity; index++)
                run.AddRunItem(RunItem.Create($"item.test-{index}", "Objet d’essai", "", RunItemType.Passive,
                    RunItemRarity.Common, 1, RunItemEffectType.None, 0));
        }
        var catalog = new Mock<ICatalogContentGateway>();
        catalog.Setup(gateway => gateway.GetItemDefinitionByKeyAsync(shardKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<CatalogItemDefinitionSnapshot>.Success(shard));
        var service = new CombatResolutionService(CreateRewardOfferFactory(), CreateGroundLootBuilder(),
            Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>(), catalog.Object);

        foreach (var enemy in combat.Enemies) enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        combat.CompleteIfAllEnemiesDefeated();
        var offer = (await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow))!;
        var stored = RunPersistenceMapper.ToRewardOfferEntity(offer, run.Id.Value);
        var dto = RewardOfferDto.FromDomain(RunPersistenceMapper.ToRewardOfferDomain(stored));

        dto.BonusLoot.Should().ContainSingle().Which.Should().Be(
            new BonusLootEntryDto(shardKey, shard.DisplayName, shard.Rarity, shardBonusInBag, shardBonusOnGround, "Sentinelle"));
        run.RunItems.Where(item => item.DefinitionKey == shardKey).Sum(item => item.Quantity)
            .Should().Be(shardsAlreadyHeld + shardBonusInBag);
        run.GroundItems.Where(item => item.DefinitionKey == shardKey).Sum(item => item.Quantity).Should().Be(shardBonusOnGround);
        offer.PalaceShardsAwarded.Should().Be(60);
        offer.Choices.Should().ContainSingle().Which.PayloadKey.Should().Be("combat:continue");
        (await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow)).Should().BeNull();
        catalog.Verify(gateway => gateway.GetItemDefinitionByKeyAsync(shardKey, It.IsAny<CancellationToken>()), Times.Once);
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
        var enemy = Combatant.CreateEnemy("enemy.sentinel", "Sentinel", "Guard", 80, [], rarity: "Chromatic");
        var combat = TestTacticalCombatHelper.Create(run.Id, RoomId.New(), NodeId.New(), [ally], [enemy]);
        run.StartTacticalCombat(combat);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        combat.CompleteIfAllEnemiesDefeated();

        var outbox = new Mock<IOutboxWriter>();
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(), CreateGroundLootBuilder(),
            outbox.Object, Mock.Of<ILogger<CombatResolutionService>>());

        var offer = await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        offer!.PalaceShardsAwarded.Should().Be(0);
        outbox.VerifyNoOtherCalls();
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
            CreateRewardOfferFactory(), CreateGroundLootBuilder(), Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        run.JournalEntries.Should().ContainSingle(entry => entry.Text.Contains("Sentinel") && entry.Text.Contains("vaincu"));
    }

    [Fact]
    public async Task ApplyOutcomeAsync_ShouldAppendJournalEntry_OnDefeat_WhenJournalEnabled()
    {
        var (run, combat) = CreateFailedCombat(NodeEventType.Combat, journalEnabled: true);
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(), CreateGroundLootBuilder(), Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        run.JournalEntries.Should().ContainSingle(entry => entry.Text.Contains("Sentinel") && entry.Text.Contains("survécu"));
    }

    [Fact]
    public async Task ApplyOutcomeAsync_ShouldNotAppendJournalEntry_WhenJournalDisabled()
    {
        var (run, combat) = CreateCompletedCombat(NodeEventType.Combat, journalEnabled: false);
        var service = new CombatResolutionService(
            CreateRewardOfferFactory(), CreateGroundLootBuilder(), Mock.Of<IOutboxWriter>(), Mock.Of<ILogger<CombatResolutionService>>());

        await service.ApplyOutcomeAsync(run, combat, DateTimeOffset.UtcNow);

        run.JournalEntries.Should().BeEmpty();
    }
}
