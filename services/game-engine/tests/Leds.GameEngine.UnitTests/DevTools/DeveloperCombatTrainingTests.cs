using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Dtos;
using Microsoft.Extensions.Logging.Abstractions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class DeveloperCombatTrainingTests
{
    private static readonly Guid PlayerId = Guid.Parse("a4da7550-5134-4bd1-a605-5a0b7bc72036");
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("canon.enemy.retired-test", true)]
    [InlineData("CANON.ENEMY.RETIRED-TEST", true)]
    [InlineData("boss.tome-ouvert", true)]
    [InlineData("boss.final.himlit", true)]
    [InlineData("intro.salamandre", false)]
    [InlineData("story.mina.dream.eye", false)]
    [InlineData("developer.enemy.training-dummy", false)]
    public void RetiredIdentityGuardSeparatesHistoricalContentFromCurrentCampaign(string key, bool retired)
    {
        var entry = TestGameEngineFactory.CreateThresholdRoomWithTargetInitialNode(NodeEventType.Combat);
        var run = Run.StartNew(PlayerId, "test-guard", "test", "test", entry.Room, Now,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
        DeveloperCombatTraining.ContainsRetiredPalace(run).Should().BeFalse();
        var hero = Combatant.CreateAlly("test.hero", "Hero", "Fighter", 100);
        var enemy = Combatant.CreateEnemy(key, "Test enemy", "Fighter", 100);
        var combat = TestTacticalCombatHelper.Create(run.Id, entry.Room.Id, entry.TargetNode.Id, [hero], [enemy]);
        run.StartTacticalCombat(combat);
        DeveloperCombatTraining.ContainsRetiredPalace(run).Should().Be(retired);
    }

    [Fact]
    public void OldTrainingSeedIsRecognizedOnlyForAnActualTrainingRunWithValidSource()
    {
        var source = Guid.NewGuid();
        Run Make(string seed, RunMode mode) => Run.StartNew(PlayerId, seed, "test", "test",
            TestGameEngineFactory.CreateThresholdRoom(), Now,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create(), mode: mode);
        var seed = "developer-hall-training-v1:" + source.ToString("N");
        DeveloperCombatTraining.ContainsRetiredPalace(Make(seed, RunMode.DeveloperCombatTraining)).Should().BeTrue();
        DeveloperHallTraining.SourceRunId(Make(seed, RunMode.DeveloperCombatTraining)).Should().Be(source);
        DeveloperCombatTraining.ContainsRetiredPalace(Make(seed, RunMode.Normal)).Should().BeFalse();
        DeveloperCombatTraining.ContainsRetiredPalace(Make("developer-hall-training-v1:invalid", RunMode.DeveloperCombatTraining)).Should().BeFalse();
        DeveloperCombatTraining.ContainsRetiredPalace(Make("developer-training:generic", RunMode.DeveloperCombatTraining)).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, "talent-serment-rafale", false)]
    [InlineData(11, "talent-serment-rafale", false)]
    [InlineData(1, null, false)]
    [InlineData(10, "talent-rafale", false)]
    [InlineData(1, "talent-serment-rafale", true)]
    [InlineData(null, null, true)]
    public void WorkshopHeroicRankRequiresAValidHeroicTalentAndRange(int? rank, string? talent, bool allowed)
    {
        var setup = new DeveloperTrainingSetup([new("dummy", 1, "Common")], HeroTalent: talent, HeroicRank: rank);
        (DeveloperCombatTraining.ValidationError(setup) is null).Should().Be(allowed);
    }

    [Theory]
    [InlineData("dummy", 1, "deni", false)]
    [InlineData("dummy", 2, null, false)]
    [InlineData("dummy", 2, "unknown", false)]
    [InlineData("dummy", 2, "deni", true)]
    [InlineData("sentinel", 1, null, false)]
    [InlineData("plateau", 1, null, false)]
    [InlineData("boss", 1, "deni", false)]
    [InlineData("boss", 1, null, true)]
    public void GenericWorkshopRejectsRetiredAndMalformedEnemyRecipes(string kind, int level, string? branch, bool allowed)
    {
        var setup = new DeveloperTrainingSetup([new(kind, level, "Common", branch)]);
        (DeveloperCombatTraining.ValidationError(setup) is null).Should().Be(allowed);
    }

    [Fact]
    public void WorkshopRunsBothHallEnemiesAndPersistsTheirConfiguredLoadouts()
    {
        var setup = new DeveloperTrainingSetup([
            new("plateau", 7, "Rare", "service"),
            new("sentinel", 7, "Epic", "sommation")
        ]);
        DeveloperCombatTraining.ValidationError(setup).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(setup,allowRetiredEnemies:true).Should().BeNull();
        DeveloperCombatTraining.ValidationError(new([new("plateau", 7, "Rare", "bastion")]),allowRetiredEnemies:true).Should().NotBeNull();
        var selected = new PlayerRunSnapshotCharacter(Guid.NewGuid(), "character.player.self", "Porteur",
            new PlayerRunSnapshotCharacterStats(100, 12, 6, 0, 10, 0, 0, 8, 0), []);
        var run = DeveloperCombatTraining.Create(PlayerId, "Test", selected, DeveloperCombatTraining.ConfigurationScenario, Now, setup: setup,allowRetiredEnemies:true);
        var battle = run.RequireActiveTacticalCombat();
        battle.RankOf(battle.Enemies.First()).Should().Be(SideBattleRank.Middle);
        battle.RankOf(battle.Enemies.Last()).Should().Be(SideBattleRank.Front);
        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, run.Id.Value),
            run.EmotionalAffinityMatrix);
        var dto = TacticalCombatRuntimeDto.FromDomain(restored);
        dto.Enemies.Select(enemy => enemy.Combatant.EnemyTalents?.Level).Should().Equal(7, 7);
        dto.Enemies.Select(enemy => enemy.Combatant.Rarity).Should().Equal("Rare", "Epic");
        dto.Enemies.Select(enemy => enemy.Combatant.EnemyTalents?.BranchName).Should().Equal("Service en salle", "Sommation");
        dto.Enemies.Should().OnlyContain(enemy => enemy.Combatant.Skills.Count == 3);
    }

    [Fact]
    public void ConfiguredEncounterResolvesEachBuildAndKeepsItAfterReload()
    {
        var setup = new DeveloperTrainingSetup([
            new("dummy", 4, "Rare", "deni"),
            new("boss", 7, "Epic"),
            new("dummy", 1, "Legendary")
        ], HeroTalent: "talent-rafale");
        var selected = new PlayerRunSnapshotCharacter(Guid.NewGuid(), "character.player.self", "Porteur",
            new PlayerRunSnapshotCharacterStats(100, 12, 6, 0, 10, 0, 0, 8, 0), []);
        var run = DeveloperCombatTraining.Create(PlayerId, "Test", selected, DeveloperCombatTraining.ConfigurationScenario, Now, setup: setup);
        var battle = run.RequireActiveTacticalCombat();
        battle.CounterGuardUpgrades.Should().HaveFlag(CounterGuardTalents.Flurry);
        battle.CounterGuardUpgrades.Should().NotHaveFlag(CounterGuardTalents.Frenzy);
        battle.Protagonist!.MaxVitality.Should().Be(150);
        battle.Allies.Should().HaveCount(3);
        battle.Enemies.Select(enemy => enemy.Rarity).Should().Equal("Rare", "Epic", "Legendary");
        battle.Enemies.Select(enemy => enemy.MaxVitality).Should().Equal(133, 713, 179);
        battle.RankOf(battle.TrainingBoss!).Should().Be(SideBattleRank.Back);

        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        var dto = TacticalCombatRuntimeDto.FromDomain(reloaded);
        dto.Enemies.Select(enemy => (enemy.Level, enemy.Combatant.Rarity))
            .Should().BeEquivalentTo([(4, "Rare"), (7, "Epic"), (1, "Legendary")]);
        dto.Enemies.Single(enemy => enemy.Level == 4).Combatant.EnemyTalents!.BranchName.Should().Be("Déni");
        reloaded.CounterGuardUpgrades.Should().Be(battle.CounterGuardUpgrades);
    }

    [Fact]
    public void WorkshopAcceptsChromaticAndPersistsTheScaledEnemyInCombat()
    {
        var setup = new DeveloperTrainingSetup([new("dummy", 1, "Chromatic")]);
        DeveloperCombatTraining.ValidationError(setup).Should().BeNull();
        var run = DeveloperCombatTraining.Create(PlayerId, "Test", OwnedPorteur(),
            DeveloperCombatTraining.ConfigurationScenario, Now, setup: setup);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        var enemy = reloaded.Enemies.Single();

        enemy.Rarity.Should().Be("Chromatic");
        enemy.RarityStatBonusPercent.Should().Be(225);
        enemy.MaxVitality.Should().Be(211);
    }

    [Fact]
    public void RejectsUnrecognizedOrInconsistentEncounterRecipes()
    {
        DeveloperCombatTraining.ValidationError(new([])).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([null])).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([new("boss", 7, "Epic"), new("boss", 4, "Rare")]))
            .Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([new("dummy", 9, "Epic", "deni")])).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([new("dummy", 1, "Unknown")])).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([new("dummy", 4, "Epic", "inconnue")])).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([new("boss", 1, "Epic", "deni")])).Should().NotBeNull();
        DeveloperCombatTraining.ValidationError(new([new("dummy", 1, "Common")], "talent-free-level"))
            .Should().NotBeNull();
    }

    [Theory]
    [InlineData("melee", 3, true, true, "visual:sword")]
    [InlineData("ranged", 1, true, false, "visual:bow")]
    [InlineData("magic", 1, true, false, "visual:staff")]
    [InlineData("area", 1, false, false, "visual:sword")]
    public void StartsBareOwnedPorteurInAPlayableIsolatedFixture(
        string scenario, int enemyCount, bool intercepts, bool ripostes, string visualTag)
    {
        var selected = OwnedPorteur();
        var run = DeveloperCombatTraining.Create(PlayerId, "Compte d’essai", selected, scenario, Now);

        DeveloperCombatTraining.IsTraining(run).Should().BeTrue();
        run.Mode.Should().Be(RunMode.DeveloperCombatTraining);
        run.PlayerId.Should().Be(PlayerId);
        run.RunItems.Should().BeEmpty();
        run.PendingRewardOfferId.Should().BeNull();
        run.PlayerSnapshot!.Characters.Count.Should().Be(2);
        run.PlayerSnapshot.Characters.First().CharacterId.Should().Be(selected.CharacterId);
        run.PlayerSnapshot.Characters.SelectMany(character => character.EquippedItemKeys).Should().BeEmpty();
        run.PlayerSnapshot.Characters.SelectMany(character => character.EquipmentLoadout).Should().BeEmpty();

        var combat = run.RequireActiveTacticalCombat();
        combat.Enemies.Should().HaveCount(enemyCount);
        combat.Allies.Concat(combat.Enemies).Should().OnlyContain(fighter => fighter.MaxMana == 8 && fighter.Mana == 8);
        foreach (var ally in combat.Allies)
            ally.Skills.Select(skill => skill.Key).Should().BeEquivalentTo(["skill.basic.strike", "skill.basic.guard"]);
        run.PlayerSnapshot.Characters.SelectMany(character => character.Skills)
            .Should().OnlyContain(skill => !skill.SkillDefinitionKey.StartsWith("skill.training.", StringComparison.Ordinal));
        var porteur = combat.CounterGuardPorteur!;
        combat.ActiveCombatantId.Should().Be(porteur.Id.Value);
        var companion = combat.Allies.Single(ally => ally != porteur);
        companion.CurrentVitality.Should().BeLessThan(companion.MaxVitality);
        combat.Enemies.First().Skills.Single().Tags.Should().Contain(visualTag);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        var results = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        results.Events.Should().Contain(eventDto => eventDto.TargetId == companion.Id.Value);
        (results.Events.Any(action => action.AllyRedirects?.Any(redirect => redirect.Kind == "CounterGuard") == true))
            .Should().Be(intercepts);
        results.Events.Any(action => action.SkillKey == TacticalCombat.CounterGuardRiposteKey).Should().Be(ripostes);
    }

    [Theory]
    [InlineData("talent-frenesie-bond", TacticalCombat.RankWideLeapSkillKey,
        CounterGuardTalents.Interposition | CounterGuardTalents.Elan | CounterGuardTalents.LeapingStrike
        | CounterGuardTalents.VigilantLeap | CounterGuardTalents.RankWideLeap)]
    [InlineData("talent-frenesie-rafale", TacticalCombat.FlurrySkillKey,
        CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.DoubleRiposte
        | CounterGuardTalents.CollectiveRearProtection | CounterGuardTalents.Flurry)]
    [InlineData("talent-frenesie-rempart", TacticalCombat.LastBastionSkillKey,
        CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection | CounterGuardTalents.SharedProtection
        | CounterGuardTalents.SteadfastGuard | CounterGuardTalents.LastBastion)]
    public void FrenzyTrialGrantsExactlyOneCompleteBranch(string scenario, string technique, CounterGuardTalents branch)
    {
        var run = DeveloperCombatTraining.Create(PlayerId, "Compte d’essai", OwnedPorteur(), scenario, Now);
        var combat = run.RequireActiveTacticalCombat();

        combat.CounterGuardUpgrades.Should().Be(branch | CounterGuardTalents.Frenzy);
        combat.CounterGuardPorteur!.Skills.Select(skill => skill.Key).Should().BeEquivalentTo(
            ["skill.basic.strike", "skill.basic.guard", technique, TacticalCombat.FrenzySkillKey]);
        combat.CounterGuardUnavailableReason(combat.CounterGuardPorteur.Id.Value).Should().BeNull();
    }

    [Theory]
    [InlineData("melee", 1, 100, 12, 6, 8)]
    [InlineData("talent-interposition", 2, 110, 13, 7, 9)]
    [InlineData("talent-frenesie-rafale", 7, 160, 19, 10, 13)]
    public void OnlyTheHeroWithUnlockedTalentsReceivesTheAdditiveCombatStatBonus(
        string scenario, int level, int vitality, int attack, int defense, int mana)
    {
        var run = DeveloperCombatTraining.Create(PlayerId, "Compte d’essai", OwnedPorteur(), scenario, Now);
        var combat = run.RequireActiveTacticalCombat();
        var porteur = combat.CounterGuardPorteur!;
        var units = TacticalCombatRuntimeDto.FromDomain(combat).Allies;
        var active = units.Single(unit => unit.Combatant.Id == porteur.Id.Value);
        (active.Level, active.TalentPoints, active.TalentStatBonusPercent).Should().Be((level, level - 1, (level - 1) * 10));
        units.Where(unit => unit != active).Should().OnlyContain(unit => unit.Level == 1 && unit.TalentStatBonusPercent == 0);
        (porteur.MaxVitality, porteur.CurrentVitality, porteur.EffectiveAttackPower, porteur.EffectiveDefense, porteur.MaxMana)
            .Should().Be((vitality, vitality, attack, defense, mana));
        porteur.ApplyVitalityDamage(19);
        porteur.SpendMana(3);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat()
            .CounterGuardPorteur!;
        (reloaded.MaxVitality, reloaded.CurrentVitality, reloaded.EffectiveAttackPower, reloaded.MaxMana, reloaded.Mana)
            .Should().Be((vitality, vitality - 19, attack, mana, mana - 3));
    }

    [Theory]
    [InlineData("talent-frenesie")]
    [InlineData("talents-first-row")]
    public void RejectsMixedBranchPresets(string scenario)
    {
        DeveloperCombatTraining.AcceptsScenario(scenario).Should().BeFalse();
    }

    [Theory]
    [InlineData(true, RunOutcome.Success)]
    [InlineData(false, RunOutcome.Defeat)]
    public async Task VerdictDoesNotGrantRewardsOrPublishProgression(bool victory, RunOutcome expectedOutcome)
    {
        var run = DeveloperCombatTraining.Create(PlayerId, "Compte d’essai", OwnedPorteur(), "melee", Now);
        var combat = run.RequireActiveTacticalCombat();
        foreach (var combatant in victory ? combat.Enemies : combat.Allies)
            combatant.ApplyVitalityDamage(combatant.CurrentVitality);
        if (victory)
            combat.CompleteIfAllEnemiesDefeated();
        else
            combat.FailIfAllAlliesDefeated();

        var outbox = new Mock<IOutboxWriter>(MockBehavior.Strict);
        var resolution = new CombatResolutionService(null!, null!, outbox.Object,
            NullLogger<CombatResolutionService>.Instance);

        (await resolution.ApplyOutcomeAsync(run, combat, Now)).Should().BeNull();
        run.Status.Should().Be(RunStatus.Resolved);
        run.Outcome.Should().Be(expectedOutcome);
        run.PendingRewardOfferId.Should().BeNull();
        run.RunItems.Should().BeEmpty();
        run.GroundItems.Should().BeEmpty();
        outbox.VerifyNoOtherCalls();
    }

    private static PlayerRunSnapshotCharacter OwnedPorteur() => new(
        Guid.NewGuid(), "character.player.self", "Porteur d’essai",
        new PlayerRunSnapshotCharacterStats(200, 99, 99, 0, 99, 99, 99, 0, 0), [],
        EquippedItemKeys: ["ignored.legacy.weapon"]);
}
