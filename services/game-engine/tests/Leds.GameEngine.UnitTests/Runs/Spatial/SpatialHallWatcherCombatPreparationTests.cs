using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Combats.EncounterComposition;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialHallWatcherCombatPreparationTests
{
    [Fact]
    public async Task Published_watcher_uses_real_campaign_roster_without_a_map_node()
    {
        var run = CreateRun();
        var site = NodeId.New();
        var originalAvailable = run.CurrentRoom.AvailableNodes.Select(node => node.Id).ToArray();
        var prepared = await CreatePreparation(out var catalog).PrepareAsync(run, site, Watcher(), default);

        var enemy = Assert.Single(prepared.Combat.Enemies);
        Assert.Equal(TacticalCombat.WatcherKey, enemy.SourceKey);
        Assert.NotNull(enemy.EnemyTalents);
        Assert.NotEmpty(enemy.Skills);
        Assert.Equal(CampaignRoomRarity.Assign(run.Seed, run.Id.Value, site.Value, 1).Single(), enemy.Rarity);
        Assert.Equal(site, prepared.Combat.NodeId);
        Assert.True(prepared.Combat.FleePermitted);
        Assert.Equal(run.CurrentRoomId, prepared.Combat.RoomId);
        Assert.Equal(run.PlayerSnapshot!.Characters.Single().CharacterId, Assert.Single(prepared.Combat.Allies).CharacterInstanceId);
        Assert.Equal(prepared.Combat.Id, run.ActiveCombatId);
        Assert.Null(run.CurrentRoom.CurrentNodeId);
        Assert.Equal(originalAvailable, run.CurrentRoom.AvailableNodes.Select(node => node.Id));
        Assert.False(run.HasPendingRewardOffer);

        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        Assert.Equal(prepared.Combat.Id, restored.Id);
        Assert.Equal(site, restored.NodeId);
        Assert.Equal(enemy.Skills.Select(skill => skill.Key), Assert.Single(restored.Enemies).Skills.Select(skill => skill.Key));
        catalog.Verify(gateway => gateway.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Enemy_opening_runs_through_the_real_turn_driver_and_returns_control()
    {
        var run = CreateRun();
        var watcher = Watcher() with { Speed = 60 };
        var prepared = await CreatePreparation(out _).PrepareAsync(run, NodeId.New(), watcher, default);

        var enemy = Assert.Single(prepared.Combat.Enemies);
        var ally = Assert.Single(prepared.Combat.Allies);
        Assert.Contains(prepared.OpeningEvents, evt => evt.Kind == TacticalCombatEventDto.TurnKind && evt.ActorId == enemy.Id.Value);
        Assert.Equal(ally.Id.Value, prepared.Combat.ActiveCombatantId);
        Assert.Equal(ally.CurrentVitality, run.PlayerState.CurrentVitality);
        Assert.Equal(ally.Mana, run.PlayerState.Mana);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Missing_publication_or_catalog_skill_fails_without_attaching_a_placeholder(bool unpublished)
    {
        var run = CreateRun();
        var watcher = unpublished ? Watcher() with { Tags = ["hall"] } : Watcher();
        var preparation = CreatePreparation(out _, missingSkills: !unpublished);
        await Assert.ThrowsAsync<InvalidOperationException>(() => preparation.PrepareAsync(run, NodeId.New(), watcher, default));
        Assert.False(run.HasActiveCombat);
        Assert.Null(run.CurrentRoom.CurrentNodeId);
    }

    private static Run CreateRun()
    {
        var room = TestGameEngineFactory.CreateThresholdRoom(NodeEventType.Combat);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "spatial-watcher", Room.InfiniteWayLayout, "test", room,
            DateTimeOffset.UtcNow, maxHp: 100, currentHp: 100, mana: 40, maxMana: 40,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), explorationMode: ExplorationMode.Spatial);
        var stats = RunCharacterStatSnapshot.Create(100, 12, 7, 0, 10, 10, 0, 40, 0);
        var hero = RunCharacterSnapshot.Create(Guid.NewGuid(), "character.player.self", "Porteur",
            stats, [], emotionalRegisterCode: "Neutral");
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur", [hero], DateTimeOffset.UtcNow));
        return run;
    }

    private static CatalogEnemyDefinition Watcher() => new(TacticalCombat.WatcherKey, "Le Veilleur", "Résident du Hall",
        "Guard", ["Threshold"], 2, 1, 5, ["hall", "unique-escort"],
        [TacticalCombat.WatcherAttack, TacticalCombat.WatcherWard, TacticalCombat.WatcherInquisition,
            TacticalCombat.WatcherVigil, TacticalCombat.WatcherSight, TacticalCombat.WatcherLantern],
        2, AttackPower: 12, Defense: 12, Speed: 9, Focus: 4, Mana: 60, MagicAttack: 10, MagicDefense: 16,
        Registre: "Deni", BoundRoomKeys: [Room.HallCatalogKey]);

    private static SpatialHallWatcherCombatPreparation CreatePreparation(out Mock<ICatalogContentGateway> catalog,
        bool missingSkills = false)
    {
        catalog = new();
        catalog.Setup(gateway => gateway.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<string> keys, CancellationToken _) => missingSkills
                ? []
                : keys.Select(key => key == TacticalCombat.WatcherWard
                    ? new CatalogSkillDefinition(key, "Regard protecteur", "Le Veilleur protège un allié.", "Buff",
                        "SingleAlly", "WatcherWard", 15, 0, 0, [], EmotionalRegister: "Deni")
                    : new CatalogSkillDefinition(key, "Frappe du Veilleur", "Le Veilleur frappe.", "Damage",
                        "SingleEnemy", "Damage", 0, 0, 14, [], EmotionalRegister: "Deni")).ToArray());

        var clock = new SystemClock();
        return new(new CombatEncounterDraftGenerator(catalog.Object, new EncounterCompositionPolicy(),
                new CombatRiskProfileResolver(), new CampaignEnemyProfiles([HallWatcherProfile.Create()])),
            new CombatFactory(), new TacticalCombatFactory(),
            new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), clock, []), catalog.Object, clock);
    }
}
