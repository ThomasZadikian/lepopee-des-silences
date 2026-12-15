using FluentAssertions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Combats.EncounterComposition;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class HallButlerTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public async Task CampaignComposesExactlyOneRareButlerAndTwoCommonScaledEscortsOnlyOnTheChosenRow(int heroLevel)
    {
        var profiles = new[] { HallButlerProfile.Create(), DeveloperPlateauTraining.CampaignProfile() };
        var definitions = profiles.Select(profile => new CatalogEnemyDefinition(profile.EnemyKey, profile.EnemyKey,
            "", "Support", ["Threshold"], 2, 1, 5, ["hall-campaign"], Keys(profile), 1, AttackPower: 19,
            Registre: "Deni", BoundRoomKeys: [Room.HallCatalogKey])).ToArray();
        var gateway = new Mock<ICatalogContentGateway>();
        gateway.Setup(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(definitions);
        gateway.Setup(g => g.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<string> keys, CancellationToken _) => keys.Select(key =>
                new CatalogSkillDefinition(key, key, "", "Support", "Self", "Guard", 0, 0, 0, [], "Neutral")).ToArray());
        var generator = new CombatEncounterDraftGenerator(gateway.Object, new EncounterCompositionPolicy(),
            new CombatRiskProfileResolver(), new CampaignEnemyProfiles(profiles));
        var input = new CombatEncounterDraftContext(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Threshold",
            0, 0, "Combat", 3, RoomKey: Room.HallCatalogKey, InfiniteWayEncounterSeed: "butler",
            PartyAllies: [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())], HeroLevel: heroLevel);
        var normal = await generator.GenerateAsync(input);
        normal.Enemies.Should().OnlyContain(enemy => enemy.EnemyKey == TacticalCombat.PlateauDefinition);
        var special = await generator.GenerateAsync(input with { IsHallButlerEncounter = true });
        var butler = special.Enemies.First();
        var level = butler.CampaignBuild!.Talents.Progression.Level;
        butler.EnemyKey.Should().Be(TacticalCombat.ButlerKey);
        butler.Rarity.Should().Be("Rare");
        butler.CampaignBuild.StartingEvasion.Should().Be(5);
        level.Should().BeInRange(Math.Max(1, heroLevel - 1), Math.Min(7, heroLevel + 1));
        special.Enemies.Should().HaveCount(3);
        special.Enemies.Skip(1).Should().OnlyContain(enemy => enemy.Rarity == "Common"
            && enemy.EnemyKey == TacticalCombat.PlateauDefinition
            && enemy.CampaignBuild!.Talents.Progression.Level == Math.Max(1, level - 2));
    }

    [Fact]
    public async Task HallPreviewReusesTheActualLineupAndRarityAndDoesNotLoadSkillsPerNode()
    {
        var room = InfiniteWayRoomGraph.Create(0, RoomType.Threshold, "hall", true, null,
            new HardcodedRoomTypeGenerationProfileProvider().GetProfile(RoomType.Threshold), new Random(11), []);
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "hall-preview", Room.InfiniteWayLayout, "test",
            room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var profiles = new[] { HallButlerProfile.Create(), DeveloperPlateauTraining.CampaignProfile(),
            DeveloperSentinelTraining.CampaignProfile() };
        var definitions = profiles.Select(profile => new CatalogEnemyDefinition(profile.EnemyKey, profile.EnemyKey,
            "", "Support", ["Threshold"], 2, 1, 5, ["hall-campaign"], Keys(profile), 1,
            Registre: "Deni", BoundRoomKeys: [Room.HallCatalogKey])).ToArray();
        var gateway = new Mock<ICatalogContentGateway>();
        gateway.Setup(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(definitions);
        gateway.Setup(g => g.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<string> keys, CancellationToken _) => keys.Select(key =>
                new CatalogSkillDefinition(key, key, "", "Support", "Self", "Guard", 0, 0, 0, [], "Neutral")).ToArray());
        var generator = new CombatEncounterDraftGenerator(gateway.Object, new EncounterCompositionPolicy(),
            new CombatRiskProfileResolver(), new CampaignEnemyProfiles(profiles));

        var previews = await generator.GetPreviewsAsync(run, CancellationToken.None);
        gateway.Verify(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()), Times.Once);
        gateway.Verify(g => g.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()), Times.Never);
        previews.Should().NotBeEmpty().And.Contain(preview => preview.EnemyKey == TacticalCombat.ButlerKey && preview.Rarity == "Rare");
        previews.Should().OnlyContain(preview => room.GetNode(new NodeId(preview.NodeId)).EventType == NodeEventType.Combat);

        foreach (var preview in previews)
        {
            var node = room.GetNode(new NodeId(preview.NodeId));
            var context = new CombatEncounterDraftContext(run.Id.Value, room.Id.Value, node.Id.Value, room.RoomType.ToString(),
                room.Depth, 0, "Combat", 1, NodeDepth: node.Row, RoomKey: Room.HallCatalogKey, InfiniteWayEncounterSeed: run.Seed,
                IsHallButlerEncounter: HallEncounterPlacement.IsButlerRow(run, room, node.Row),
                PartyAllies: [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                    IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())]);
            var draft = await generator.GenerateAsync(context);
            var representative = draft.Enemies.MaxBy(e => CampaignRoomRarity.Priority(e.Rarity!))!;
            (preview.EnemyKey, preview.Rarity).Should().Be((representative.EnemyKey, representative.Rarity!));
        }
    }

    [Fact]
    public void FullTreeHasThreeTechniquesAndWelcomeLastsAfterTheButlerFalls()
    {
        var recipe = HallButlerProfile.Create();
        var profiles = new CampaignEnemyProfiles([recipe]);
        var max = profiles.Select(recipe.EnemyKey, Keys(recipe), 0, "test", Guid.NewGuid(), Guid.NewGuid(), 0, fixedLevel: 7);
        max!.SkillKeys.Should().Equal(TacticalCombat.ButlerFearBow, TacticalCombat.ButlerCall, TacticalCombat.ButlerTea);
        max.Talents.FinalUnlocked.Should().BeTrue();
        var (fight, hero, butler, escort, _) = Battle(5, final: true);
        fight.ButlerDamageMultiplier(escort, hero).Should().Be(1.25m);
        fight.ButlerDamageMultiplier(hero, escort).Should().Be(1.15m);
        butler.MarkDefeated();
        fight.OnCombatantDefeated(butler.Id.Value);
        fight.ButlerDamageMultiplier(escort, hero).Should().Be(1.25m);
    }

    [Fact]
    public void EntourageCountsLivingEscortsAndOnlyTheirInspiredDeathsIncreaseAttack()
    {
        var (fight, hero, butler, first, second) = Battle(2);
        var attack = butler.EffectiveAttackPower;
        fight.ButlerDamageMultiplier(hero, butler).Should().Be(.70m);
        fight.InspireButlerCamp(first, butler);
        first.MarkDefeated();
        fight.OnCombatantDefeated(first.Id.Value);
        fight.ButlerDamageMultiplier(hero, butler).Should().Be(.90m);
        butler.EffectiveAttackPower.Should().BeGreaterThan(attack);
        var raised = butler.EffectiveAttackPower;
        second.MarkDefeated();
        fight.OnCombatantDefeated(second.Id.Value);
        fight.OnCombatantDefeated(second.Id.Value);
        fight.ButlerDamageMultiplier(hero, butler).Should().Be(1.10m);
        butler.EffectiveAttackPower.Should().Be(raised);
    }

    [Fact]
    public void LethalPeriodicTickPublishesEntourageOnlyAfterTheEscortDies()
    {
        var (fight, _, butler, escort, _) = Battle(2);
        fight.InspireButlerCamp(escort, butler);
        var turn = CombatTime.TicksPerTurn;
        escort.ApplyStatusEffect(CombatStatusEffect.Create("test.venom", "Venin", StatusEffectKind.DamageOverTime,
            fight.StatusClockFor(escort.Id.Value), turn * 3, magnitude: 1200, tickInterval: turn));
        for (var i = 0; i < 4 && !escort.IsDefeated; i++)
            fight.AdvanceToNextCombatant();
        var events = TacticalImpactRecorder.BuildTickEvents(fight).ToList();
        var defeat = events.FindIndex(evt => evt.ActorId == escort.Id.Value && evt.Impacts.Any(impact => impact.Defeated));
        var consequence = events.FindIndex(evt => evt.ActorId == butler.Id.Value);
        defeat.Should().BeGreaterThanOrEqualTo(0);
        consequence.Should().BeGreaterThan(defeat);
        var stance = events[consequence].Impacts.Should().ContainSingle().Which;
        stance.VitalityDelta.Should().Be(0);
        stance.NonVitalityEffectsBefore.Should().BeEmpty();
        stance.NonVitalityEffectsAfter.Should().Contain(effect => effect.Key == "hall.butler.loss-physical");
    }

    [Fact]
    public void BowHealsAndInspiresTheLivingCampTeaCanHealAndSummonsReuseVacantSlots()
    {
        var (fight, hero, butler, first, second) = Battle(5);
        var resolver = new CombatSkillEffectResolver();
        var startMana = butler.Mana;
        first.ApplyVitalityDamage(50);
        var hp = first.CurrentVitality;
        resolver.Resolve(fight, butler, Skill(TacticalCombat.ButlerBow, "ButlerBow", "Self", 15), [butler]);
        first.CurrentVitality.Should().Be(hp + TacticalCombat.WatcherPercent(first.MaxVitality, 5));
        fight.ButlerOutgoingMultiplier(first).Should().Be(1.15m);
        fight.ButlerOutgoingMultiplier(hero).Should().Be(1m);
        butler.Mana.Should().Be(startMana - 15);
        hp = first.CurrentVitality;
        resolver.Resolve(fight, butler, Skill(TacticalCombat.ButlerTea, "ButlerTea", "AllyOrEnemy", 25), [first]);
        first.CurrentVitality.Should().Be(hp + TacticalCombat.WatcherPercent(first.MaxVitality, 25));
        first.StatusEffects.Should().Contain(effect => effect.Key == "hall.butler.tea-physical" && effect.Magnitude == 10);
        var call = Skill(TacticalCombat.ButlerCall, "ButlerCall", "Self", 0);
        resolver.Resolve(fight, butler, call, [butler]).FollowUpEvents.Should().BeNullOrEmpty();
        fight.ButlerIsRankLocked(butler).Should().BeTrue();
        fight.PullMinaRestorationTarget(butler).Should().BeNull();
        foreach (var escort in new[] { first, second })
        {
            escort.MarkDefeated();
            fight.OnCombatantDefeated(escort.Id.Value);
        }
        fight.ButlerIsRankLocked(butler).Should().BeFalse();
        var summons = resolver.Resolve(fight, butler, call, [butler]).FollowUpEvents!;
        summons.Should().HaveCount(2).And.OnlyContain(eventDto => eventDto.SpawnedId != null);
        fight.Enemies.Count(unit => !unit.IsDefeated).Should().Be(3);
        fight.Enemies.Where(unit => unit != butler && !unit.IsDefeated).Should().OnlyContain(unit =>
            unit.Rarity == "Common" && unit.EnemyTalents!.Progression.Level == 5);
        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value), fight.EmotionalAffinityMatrix);
        restored.Enemies.Count(unit => !unit.IsDefeated).Should().Be(3);
        restored.ButlerIncomingMultiplier(restored.Enemies.Single(TacticalCombat.IsHallButler)).Should().Be(.80m);
    }

    private static string[] Keys(CampaignEnemyProfile profile) =>
        profile.Branches.SelectMany(branch => branch.Ranks.Append(branch.Final)).Prepend(profile.Innate!)
            .SelectMany(talent => talent.Grant ?? []).Distinct().ToArray();

    private static CombatantSkill Skill(string key, string effect, string target, int mana) =>
        CombatantSkill.Create(key, key, "Support", target, effect, mana, 0, 25, category: "Magic",
            emotionalRegister: "Neutral");

    private static (TacticalCombat Fight, Combatant Hero, Combatant Butler, Combatant First, Combatant Second)
        Battle(int rank, bool final = false)
    {
        var run = TestGameEngineFactory.CreateRun();
        var room = run.CurrentRoom;
        var hero = Combatant.Create(CombatantId.New(), "player.self", "Porteur", CombatantSide.Player,
            "Protagonist", 500, 500, 0, 0, 0, 0, attackPower: 40, defense: 8, speed: 20);
        var butler = Combatant.CreateEnemy(TacticalCombat.ButlerKey, "Le Majordome", "Support", 145,
            attackPower: 19, speed: 9, mana: 125, rarity: "Rare",
            talentLoadout: new(5, rank, final, "Service du Palais", SideBattleRank.Back, []));
        var first = DeveloperPlateauTraining.Create(1, null, "Common");
        var second = DeveloperPlateauTraining.Create(1, null, "Common");
        var fight = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, room.Nodes.First().Id,
            [(hero, new(SideBattleRank.Front, 0))],
            [(butler, new(SideBattleRank.Back, 0)), (first, new(SideBattleRank.Middle, 1)), (second, new(SideBattleRank.Middle, 2))],
            DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        return (fight, hero, butler, first, second);
    }
}
