using FluentAssertions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats.EncounterComposition;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;
using Leds.GameEngine.Infrastructure.Combats.EncounterComposition;
using Moq;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.EncounterDrafts;

public sealed class CampaignEnemyTalentTests
{
    [Theory]
    [InlineData("room.halldentree", "Combat", 1, 100, 20)]
    [InlineData("room.halldentree", "Combat", 2, 75, 18)]
    [InlineData("room.halldentree", "Combat", 3, 60, 17)]
    [InlineData("room.halldentree", "RoomBoss", 3, 100, 20)]
    [InlineData("room.palier", "Combat", 3, 100, 20)]
    public void HallPacksShareDurabilityAndOffenseWithoutChangingInitiative(
        string room, string type, int count, int hp, int attack)
    {
        var build = new CampaignEnemyBuild(100, 0, ["skill.fixture.strike"],
            new EnemyTalentLoadout(0, 0, false, null, SideBattleRank.Front, []));
        var enemy = new CombatEncounterDraftEnemy("enemy.fixture", "Fixture", "", "Guard", 1, 1, 5,
            [], build.SkillKeys, [Skill("strike", 16)], "Neutral", AttackPower: 20, Defense: 10,
            Speed: 15, MagicAttack: 20, Rarity: "Common", CampaignBuild: build);
        var draft = new CombatEncounterDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Threshold",
            0, 0, type, Enumerable.Repeat(enemy, count).ToArray(),
            [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())], RoomKey: room);
        var roster = new CombatFactory().BuildRoster(CombatId.New(), draft);
        foreach (var unit in roster.Enemies)
        {
            unit.MaxVitality.Should().Be(hp);
            unit.EffectiveAttackPower.Should().Be(attack);
            unit.EffectiveMagicAttack.Should().Be(attack);
            unit.EffectiveSpeed.Should().Be(15);
            unit.EffectiveDefense.Should().Be(10);
        }
    }

    [Theory]
    [InlineData(1, 114, "skill.fixture.strike", 1)]
    [InlineData(3, 127, "skill.fixture.upgrade", 2)]
    [InlineData(7, 153, "skill.fixture.upgrade", 3)]
    public void NormalEncounterUsesSelectedTierAndPersistsTheActualBuild(
        int level, int expectedHp, string firstSkill, int skillCount)
    {
        var run = TestGameEngineFactory.CreateRun();
        var room = run.CurrentRoom;
        var node = room.Nodes.First(n => n.EventType == NodeEventType.Combat);
        var profile = new CampaignEnemyProfile
        {
            EnemyKey = "enemy.fixture", MaxVitality = 65, StartingGuard = 8, InitialRank = SideBattleRank.Back,
            Innate = new("Strike", "Base strike", ["skill.fixture.strike"]),
            Branches = [new("Reach", [
                new("Reach", "Adds a technique", ["skill.fixture.reach"]),
                new("Edge", "Replaces the base technique", ["skill.fixture.upgrade"], ["skill.fixture.strike"]),
                new("Third", "A passive"), new("Fourth", "A passive"), new("Fifth", "A passive"),
            ], new("Final", "Adds ultimate", ["skill.fixture.final"]))],
            Bands = [new(0, 5, level, level)],
        };
        var all = new[] { Skill("strike", 16), Skill("upgrade", 20), Skill("reach", 9),
            Skill("final", 25) with { SkillType = "Guard", TargetingType = "Self", EffectType = "Guard" } };
        var build = new CampaignEnemyProfiles([profile]).Select(
            "enemy.fixture", all.Select(s => s.Key).ToArray(), 3, "campaign-seed", run.Id.Value, node.Id.Value, 0)!;
        var enemy = new CombatEncounterDraftEnemy(
            "enemy.fixture", "Fixture", "", "Guard", 4, 1, 5, [],
            build.SkillKeys, all.Where(s => build.SkillKeys.Contains(s.Key)).ToArray(), "Neutral",
            AttackPower: 12, Defense: 8, Mana: 20, Rarity: "Rare", CampaignBuild: build);
        var draft = new CombatEncounterDraft(run.Id.Value, room.Id.Value, node.Id.Value, room.RoomType.ToString(), 0, 3,
            "Elite", [enemy], [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())], DifficultyMultiplier: 1.8);
        var combatId = CombatId.New();
        var effect = new SkillStatusEffectSpec("fixture.wards", "Ward", StatusEffectKind.StatModifier, 4,
            2 * CombatTime.TicksPerTurn, Stat: CombatStat.Defense);
        var roster = new CombatFactory().BuildRoster(combatId, draft, skillEffects:
            new Dictionary<string, IReadOnlyList<SkillStatusEffectSpec>> { ["skill.fixture.final"] = [effect] });
        var combat = new TacticalCombatFactory().CreateFromRoster(combatId, roster, room, node.Id, run, DateTime.UtcNow);
        var fighter = combat.Enemies.Single();
        fighter.MaxVitality.Should().Be(expectedHp);
        fighter.SourceKey.Should().Be("enemy.fixture");
        fighter.Skills.Should().HaveCount(skillCount);
        fighter.Skills.Should().Contain(s => s.Key == firstSkill && s.BasePower == (level == 1 ? 16 : 20));
        combat.RankOf(fighter).Should().Be(SideBattleRank.Back);
        combat.CounterGuardPorteur.Should().NotBeNull();

        fighter.ApplyVitalityDamage(7);
        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(combat, run.Id.Value), run.EmotionalAffinityMatrix);
        var reloaded = restored.Enemies.Single();
        reloaded.CurrentVitality.Should().Be(expectedHp - 7);
        reloaded.MaxVitality.Should().Be(expectedHp);
        var tree = CombatantRuntimeDto.FromDomain(reloaded, restored.CurrentTick, restored.EmotionalAffinityMatrix).EnemyTalents!;
        tree.Level.Should().Be(level);
        tree.BranchName.Should().Be(level == 1 ? null : "Reach");
        tree.TalentPoints.Should().Be(level - 1);
        tree.Talents.Should().HaveCount(level);
        if (level == 7)
        {
            var final = reloaded.Skills.Single(skill => skill.Key == "skill.fixture.final");
            var before = TacticalImpactRecorder.Capture([reloaded], includeStateEffects: true, combat: restored);
            var result = new CombatSkillEffectResolver().Resolve(restored, reloaded, final, [reloaded]);
            result.LogEntries.Should().Contain(entry => entry.Type == "StatusApplied" && entry.TargetIds.Contains(reloaded.Id.Value));
            TacticalImpactRecorder.Diff(before, [reloaded], result.LogEntries, restored).Should().ContainSingle();
            reloaded.StatusEffects.Should().ContainSingle(status => status.Key == "fixture.wards");
        }
    }

    [Fact]
    public async Task CampaignGeneratorSelectsRoomResidentsAndNeverAddsTrainingContent()
    {
        const string hall = "room.halldentree", strike = "skill.fixture.strike", variant = "skill.fixture.variant";
        var resident = new CatalogEnemyDefinition("enemy.hall.fixture", "Fixture", "", "Guard", ["Any"],
            1, 0, 5, [], [strike, variant, "skill.fixture.extra", "skill.fixture.final"], 1, AttackPower: 12, Speed: 11, Registre: "Neutral", BoundRoomKeys: [hall]);
        var profile = new CampaignEnemyProfile
        {
            EnemyKey = resident.Key, MaxVitality = 65, Innate = new("Strike", "First", [strike]),
            Branches = [new("Reach", [
                new("Reach", "Variant", [variant], [strike]), new("Second", "Second"), new("Third", "Third"),
                new("Fourth", "Fourth"), new("Fifth", "Fifth", ["skill.fixture.extra"])], new("Final", "Final", ["skill.fixture.final"]))],
            Bands = [new(2, 5, 2, 2)],
        };
        var training = resident with { Key = "developer.enemy.training-dummy", BoundRoomKeys = [] };
        var otherRoom = resident with { Key = "enemy.other.fixture", BoundRoomKeys = ["room.other"] };
        var gateway = new Mock<ICatalogContentGateway>();
        gateway.Setup(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([training, otherRoom, resident]);
        gateway.Setup(g => g.ListSkillDefinitionsByKeysAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new(strike, "Strike", "", "Damage", "SingleEnemy", "Damage", 0, 0, 16, [], "Neutral"),
                new(variant, "Variant", "", "Damage", "SingleEnemy", "Damage", 0, 0, 20, [], "Neutral"),
                new("skill.fixture.extra", "Extra", "", "Damage", "SingleEnemy", "Damage", 0, 0, 20, [], "Neutral"),
                new("skill.fixture.final", "Final", "", "Damage", "SingleEnemy", "Damage", 0, 0, 25, [], "Neutral")]);
        var generator = new CombatEncounterDraftGenerator(gateway.Object, new EncounterCompositionPolicy(),
            new CombatRiskProfileResolver(), new CampaignEnemyProfiles([profile]));
        var context = new CombatEncounterDraftContext(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Threshold",
            0, 3, "Elite", 3, PartyAllies: [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())], RoomKey: hall, InfiniteWayEncounterSeed: "campaign");
        var draft = await generator.GenerateAsync(context);
        var replay = await generator.GenerateAsync(context with { EncounterType = "Rare", RiskLevel = 5 });
        draft.EncounterType.Should().Be("Combat");
        draft.RiskLevel.Should().Be(0);
        draft.DifficultyMultiplier.Should().Be(1);
        draft.Enemies.Count.Should().BeInRange(1, 3);
        draft.Enemies.Should().OnlyContain(enemy => enemy.EnemyKey == resident.Key && enemy.AttackPower == 12);
        foreach (var enemy in draft.Enemies)
        {
            enemy.CampaignBuild!.Talents.Progression.Level.Should().BeInRange(1, 2);
            enemy.Rarity.Should().BeOneOf("Common", "Uncommon", "Rare", "Epic", "Legendary");
            enemy.Skills.Should().ContainSingle().Which.Key.Should()
                .Be(enemy.CampaignBuild.Talents.Progression.Level == 1 ? strike : variant);
        }
        replay.Should().BeEquivalentTo(draft);
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(4, 3, 5)]
    [InlineData(7, 6, 7)]
    public async Task RebuiltHallUsesTheThreeCampaignKitsAndKeepsTheWatcherAccompanied(
        int heroLevel, int minimumEnemyLevel, int maximumEnemyLevel)
    {
        const string hall = "room.halldentree";
        var plateau = DeveloperPlateauTraining.CampaignProfile();
        var sentinel = DeveloperSentinelTraining.CampaignProfile();
        var watcher = HallWatcherProfile.Create();
        var recipes = new[] { plateau, sentinel, watcher };
        CatalogEnemyDefinition Resident(CampaignEnemyProfile recipe) => new(recipe.EnemyKey, recipe.EnemyKey,
            "", "Guard", ["Threshold"], 2, 1, 5, recipe == watcher ? ["unique-escort"] : ["hall-campaign"],
            recipe.Branches.SelectMany(b => b.Ranks.Append(b.Final)).Prepend(recipe.Innate!)
                .SelectMany(t => t.Grant ?? []).Distinct().ToArray(),
            1, AttackPower: 12, Speed: 11, Registre: "Neutral", BoundRoomKeys: [hall]);

        var residents = recipes.Select(Resident).ToArray();
        var stale = residents[0] with { Key = "canon.enemy.obsolete", Tags = [], SkillKeys = ["skill.obsolete"] };
        var gateway = new Mock<ICatalogContentGateway>();
        gateway.Setup(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([stale, .. residents]);
        gateway.Setup(g => g.ListSkillDefinitionsByKeysAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<string> keys, CancellationToken _) => keys.Select(k =>
                new CatalogSkillDefinition(k, k, "", "Damage", "SingleEnemy", "Damage", 0, 0, 16, [], "Neutral")).ToArray());

        var generator = new CombatEncounterDraftGenerator(gateway.Object, new EncounterCompositionPolicy(),
            new CombatRiskProfileResolver(), new CampaignEnemyProfiles(recipes));
        var seen = new HashSet<string>();
        var sizes = new HashSet<int>();
        var levels = new HashSet<int>();
        for (var index = 1; index <= 64; index++)
        {
            var node = new Guid(index, 0, 0, new byte[8]);
            var context = new CombatEncounterDraftContext(Guid.Parse("10000000-0000-0000-0000-000000000001"),
                Guid.Parse("10000000-0000-0000-0000-000000000002"), node, "Threshold", 1, 1, "Combat", 1,
                PartyAllies: [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                    IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())],
                RoomKey: hall, InfiniteWayEncounterSeed: "hall-campaign", HeroLevel: heroLevel, CompletedRooms: 1);
            var draft = await generator.GenerateAsync(context);
            draft.CompletedRooms.Should().Be(1);
            draft.Enemies.Count.Should().BeInRange(1, 3);
            sizes.Add(draft.Enemies.Count);
            draft.Enemies.Select(enemy => enemy.EnemyKey).Should().OnlyHaveUniqueItems();
            if (draft.Enemies.Any(enemy => enemy.EnemyKey == watcher.EnemyKey))
                draft.Enemies.Count.Should().BeGreaterThan(1);

            foreach (var enemy in draft.Enemies)
            {
                seen.Add(enemy.EnemyKey);
                var recipe = recipes.Single(r => r.EnemyKey == enemy.EnemyKey);
                var build = enemy.CampaignBuild!;
                build.MaxVitality.Should().Be(recipe.MaxVitality);
                build.StartingGuard.Should().Be(recipe.StartingGuard);
                build.Talents.InitialRank.Should().Be(recipe.InitialRank);
                var progression = build.Talents.Progression;
                progression.Level.Should().BeInRange(minimumEnemyLevel, maximumEnemyLevel);
                progression.StatBonusPercent.Should().Be(10 * (progression.Level - 1));
                levels.Add(progression.Level);
            }

            var untrained = await generator.GenerateAsync(context with { HeroLevel = 1 });
            draft.Enemies.Select(enemy => (enemy.EnemyKey, enemy.Rarity)).Should()
                .Equal(untrained.Enemies.Select(enemy => (enemy.EnemyKey, enemy.Rarity)));
        }
        levels.Should().BeEquivalentTo(Enumerable.Range(minimumEnemyLevel, maximumEnemyLevel - minimumEnemyLevel + 1));
        seen.Should().BeEquivalentTo(recipes.Select(recipe => recipe.EnemyKey));
        sizes.Should().BeEquivalentTo(new[] { 1, 2, 3 });
    }

    [Fact]
    public void MissingCatalogVariantIsRejectedEvenWhenItWouldBeLocked()
    {
        var profile = new CampaignEnemyProfile
        {
            EnemyKey = "enemy.fixture", MaxVitality = 65, Innate = new("Strike", "First", ["skill.fixture.strike"]),
            Branches = [new("Reach", [
                new("Reach", "Variant", ["skill.fixture.missing"]), new("Second", "Second"), new("Third", "Third"),
                new("Fourth", "Fourth"), new("Fifth", "Fifth")], new("Final", "Final", ["skill.fixture.final"]))],
        };
        var profiles = new CampaignEnemyProfiles([profile]);
        var resolve = () => profiles.Select("enemy.fixture", ["skill.fixture.strike", "skill.fixture.final"], 0, "seed", Guid.Empty, Guid.Empty, 0);
        resolve.Should().Throw<InvalidOperationException>().WithMessage("*skill.fixture.missing*");
    }

    private static CombatEncounterDraftSkill Skill(string suffix, int power) =>
        new($"skill.fixture.{suffix}", suffix, "", "Damage", "SingleEnemy", "Damage", 0, 0, power, [], "Neutral");
}
