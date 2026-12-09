using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class DeveloperEnemyTalentTrainingTests
{
    [Theory]
    [InlineData("dummy-1", "Common", 65, 12, 8, 24, 28, 32)]
    [InlineData("dummy-deni-7", "Common", 104, 19, 13, 32, 37, 43)]
    [InlineData("dummy-epic-deni-7", "Epic", 130, 24, 16, 36, 42, 49)]
    public void ReferenceBuildsMatchTheAgreedDamageBands(string scenario, string rarity,
        int hp, int attack, int defense, int low, int middle, int high)
    {
        var battle = Open(scenario).RequireActiveTacticalCombat();
        var dummy = battle.Enemies.Single();
        var hero = battle.Protagonist!;
        (dummy.Rarity, dummy.MaxVitality, dummy.EffectiveAttackPower, dummy.EffectiveDefense)
            .Should().Be((rarity, hp, attack, defense));
        var power = dummy.Skills.Single(skill => skill.Key == "skill.training.dummy.strike").BasePower;
        power.Should().Be(16);
        hero.Skills.Single(skill => skill.Key == "skill.basic.strike").BasePower.Should().Be(14);
        new[] { 0.0, 0.5, 1.0 }.Select(roll => TacticalDamageFormula.CalculateBaseDamage(
            power, dummy.EffectiveAttackPower, hero.EffectiveDefense, roll)).Should().Equal(low, middle, high);
    }

    [Fact]
    public void ReferenceHealingRestoresTwentyOfOneHundredAndCannotBeChainedByTheSameCaster()
    {
        var battle = Open("dummy-1").RequireActiveTacticalCombat();
        var hero = battle.Protagonist!;
        var skill = hero.Skills.Single(candidate => candidate.Key == "skill.training.calibration.heal");
        hero.ApplyVitalityDamage(50);
        new CombatSkillEffectResolver().Resolve(battle, hero, skill, [hero]);
        hero.CurrentVitality.Should().Be(70);
        battle.MarkActiveCombatantActed(skill);
        do battle.AdvanceToNextCombatant(); while (battle.ActiveCombatantId != hero.Id.Value);
        battle.RemainingCooldown(hero.Id.Value, skill.Key).Should().Be(1);
        do battle.AdvanceToNextCombatant(); while (battle.ActiveCombatantId != hero.Id.Value);
        battle.RemainingCooldown(hero.Id.Value, skill.Key).Should().Be(0);
    }

    [Theory]
    [InlineData("dummy-1", 1, null, 0, "skill.training.dummy.strike")]
    [InlineData("dummy-effroi-2", 2, "Effroi", 1, "skill.training.dummy.creak")]
    [InlineData("dummy-rupture-4", 4, "Rupture", 3, "skill.training.dummy.sweep")]
    [InlineData("dummy-deni-6", 6, "Déni", 5, "skill.training.dummy.brace")]
    [InlineData("dummy-effroi-7", 7, "Effroi", 5, "skill.training.dummy.spring")]
    [InlineData("dummy-rupture-7", 7, "Rupture", 5, "skill.training.dummy.spring")]
    [InlineData("dummy-deni-7", 7, "Déni", 5, "skill.training.dummy.spring")]
    public void RuntimeShowsOnlyActiveBuildAndTheEnemyUsesIt(string scenario, int level, string? branch,
        int rank, string expectedAction)
    {
        var combat = Open(scenario).RequireActiveTacticalCombat();
        var dummy = combat.Enemies.Single();
        var dto = CombatantRuntimeDto.FromDomain(dummy, 0, combat.EmotionalAffinityMatrix);
        dto.SourceDefinitionKey.Should().Be("developer.enemy.training-dummy");
        dto.Rarity.Should().Be("Common");
        dto.EnemyTalents!.Level.Should().Be(level);
        dto.EnemyTalents.BranchName.Should().Be(branch);
        dto.EnemyTalents.BranchRank.Should().Be(rank);
        dto.EnemyTalents.Talents.Should().HaveCount(1 + rank + (level == 7 ? 1 : 0));
        dummy.Skills.Should().Contain(skill => skill.Key == "skill.training.dummy.strike");
        dummy.Skills.Any(skill => skill.IsUltimate).Should().Be(level == 7);
        if (level == 7) dummy.Skills.Should().HaveCount(3);

        combat.AdvanceToNextCombatant();
        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);
        result.Events.Should().Contain(evt => evt.SkillKey == expectedAction);
        if (branch == "Déni") dummy.Guard.Should().BeGreaterThan(0);
        if (scenario == "dummy-rupture-4")
            dummy.Skills.Single(skill => skill.Key == expectedAction).TacticalAreaShape.Should().Be(TacticalAreaShape.Cross);
    }

    [Theory]
    [InlineData("dummy-1", 65, 12, 8, 16, 8)]
    [InlineData("dummy-effroi-2", 72, 13, 9, 18, 9)]
    [InlineData("dummy-effroi-7", 104, 19, 13, 26, 13)]
    public void TalentPointsRaiseFreshCombatStatsAndDoNotApplyTwiceOnReload(
        string scenario, int vitality, int attack, int defense, int speed, int mana)
    {
        var run = Open(scenario);
        var combat = run.RequireActiveTacticalCombat();
        var dummy = combat.Enemies.Single();
        (dummy.MaxVitality, dummy.CurrentVitality, dummy.EffectiveAttackPower, dummy.EffectiveDefense,
            dummy.EffectiveSpeed, dummy.MaxMana, dummy.Mana, dummy.EffectiveFocus, dummy.EffectiveMagicDefense)
            .Should().Be((vitality, vitality, attack, defense, speed, mana, mana, 0, 0));
        dummy.ApplyVitalityDamage(17);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        var restored = reloaded.Enemies.Single();
        (restored.MaxVitality, restored.CurrentVitality, restored.EffectiveAttackPower, restored.MaxMana)
            .Should().Be((vitality, vitality - 17, attack, mana));
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("Common", 0)]
    [InlineData("Uncommon", 15)]
    [InlineData("Rare", 25)]
    [InlineData("Epic", 40)]
    [InlineData(" Legendary ", 55)]
    [InlineData("MiniBoss", 0)]
    public void EnemyRarityUsesAnIndependentAdditivePercentageOfBase(string? rarity, int bonus)
    {
        var enemy = Combatant.CreateEnemy("enemy", "Ennemi", "Guard", 100, startingGuard: 20,
            attackPower: 20, defense: 20, speed: 20, focus: 20, magicAttack: 20, mana: 100,
            rarity: rarity, talents: new CombatTalentProgression(5, 3));
        enemy.RarityStatBonusPercent.Should().Be(bonus);
        (enemy.MaxVitality, enemy.CurrentVitality, enemy.Mana).Should().Be((130 + bonus, 130 + bonus, 130 + bonus));
        enemy.Guard.Should().Be(26 + bonus / 5);
        enemy.EffectiveMagicDefense.Should().Be(0);
    }

    [Fact]
    public void UnprotectedDummyShowsBothGuardsWhileStillChoosingItsFinalTalent()
    {
        var combat = Open("dummy-deni-7").RequireActiveTacticalCombat();
        combat.AdvanceToNextCombatant();
        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        var action = result.Events.Single(evt => evt.SkillKey == "skill.training.dummy.spring");
        action.Options.Should().BeEquivalentTo(["Frappe de bois", "Arc-bouté", "Sursaut mécanique"]);
    }

    [Fact]
    public void EnemyMenuCooldownIsMeasuredBeforeEachActionAndTicksOnTheEnemyTurn()
    {
        var combat = Open("dummy-deni-7").RequireActiveTacticalCombat();
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);
        var dummy = combat.Enemies.Single();
        combat.AdvanceToNextCombatant();
        var opening = driver.PlayWhileEnemyHasInitiative(combat).Events
            .Single(evt => evt.SkillKey == "skill.training.dummy.spring");
        opening.OptionCooldowns.Should().BeNull();
        combat.RemainingCooldown(dummy.Id.Value, "skill.training.dummy.spring").Should().Be(3);

        for (var expected = 2; expected >= 1; expected--)
        {
            for (var i = 0; i < combat.Allies.Count; i++) combat.AdvanceToNextCombatant();
            var attack = driver.PlayWhileEnemyHasInitiative(combat).Events
                .Single(evt => evt.SkillKey == "skill.training.dummy.strike");
            attack.OptionCooldowns!["Sursaut mécanique"].Remaining.Should().Be(expected);
            attack.OptionCooldowns!["Sursaut mécanique"].Total.Should().Be(3);
            attack.OptionCooldowns.Should().NotContainKey("Arc-bouté");
        }
    }

    [Fact]
    public void GuardedDummyAttacksInsteadOfRecastingGuard()
    {
        var combat = Open("dummy-deni-7").RequireActiveTacticalCombat();
        var dummy = combat.Enemies.Single();
        dummy.GainGuard(1);
        combat.AdvanceToNextCombatant();

        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        result.Events.Single(evt => evt.SkillKey == "skill.training.dummy.strike")
            .Options.Should().Equal("Frappe de bois");
        result.Events.Should().NotContain(evt => evt.SkillKey == "skill.training.dummy.brace"
            || evt.SkillKey == "skill.training.dummy.spring");
        dummy.Guard.Should().Be(1);
    }

    [Fact]
    public void EffroiPrefersAnUnmarkedTargetOverTheUsualWeakerTarget()
    {
        var combat = Open("dummy-effroi-3").RequireActiveTacticalCombat();
        var dummy = combat.Enemies.Single();
        var marked = combat.Allies.Single(ally => ally.DisplayName == "Mina");
        var fresh = combat.Allies.Single(ally => ally != marked);
        var creak = dummy.Skills.Single(skill => skill.Key == "skill.training.dummy.creak");
        foreach (var spec in creak.StatusEffects)
            marked.ApplyStatusEffect(CombatStatusEffect.Create(spec.Key, spec.DisplayName, spec.Kind,
                combat.StatusClockFor(marked.Id.Value), spec.DurationTicks, spec.Magnitude, stat: spec.Stat));
        TacticalEnemyAi.ChooseTarget(combat, dummy.Id.Value).Should().Be(marked);

        combat.AdvanceToNextCombatant();
        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        result.Events.Should().Contain(evt => evt.SkillKey == creak.Key && evt.TargetId == fresh.Id.Value);
    }

    [Fact]
    public void RuptureSweepsTheLargerRankInsteadOfTheUsualWeakerTarget()
    {
        var fixture = Open("dummy-rupture-4").RequireActiveTacticalCombat();
        var dummy = fixture.Enemies.Single();
        var porteur = fixture.Allies.Single(ally => ally.DisplayName == "Porteur");
        var vulnerable = fixture.Allies.Single(ally => ally.DisplayName == "Mina");
        var other = Combatant.Create(CombatantId.New(), "character.elise", "Élise", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 0, 0, [], attackPower: 5, speed: 5);
        var combat = TacticalCombat.Create(CombatId.New(), fixture.RunId, fixture.RoomId, fixture.NodeId,
            [(porteur, new(SideBattleRank.Front, 0)), (other, new(SideBattleRank.Front, 1)),
                (vulnerable, new(SideBattleRank.Middle, 2))],
            [(dummy, new(SideBattleRank.Front, 0))], DateTime.UnixEpoch, riskTier: RiskTier.Tendu,
            emotionalAffinityMatrix: fixture.EmotionalAffinityMatrix);
        TacticalEnemyAi.ChooseTarget(combat, dummy.Id.Value).Should().Be(vulnerable);
        combat.AdvanceToNextCombatant();

        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        var sweep = result.Events.Single(evt => evt.SkillKey == "skill.training.dummy.sweep");
        sweep.TargetId.Should().NotBe(vulnerable.Id.Value);
        sweep.Impacts.Should().NotContain(impact => impact.CombatantId == vulnerable.Id.Value);
    }

    [Theory]
    [InlineData("talent-elan", 3)]
    [InlineData("talent-rafale", 6)]
    [InlineData("talent-frenesie-rafale", 7)]
    [InlineData("dummy-rupture-7", 1)]
    public void CombatFramesExposeTheAuthoritativeTalentLevel(string scenario, int heroLevel)
    {
        var combat = Open(scenario).RequireActiveTacticalCombat();
        var dto = TacticalCombatRuntimeDto.FromDomain(combat);
        dto.Allies.Single(ally => ally.Combatant.SourceDefinitionKey == "character.player.self").Level.Should().Be(heroLevel);
        dto.Allies.Where(ally => ally.Combatant.SourceDefinitionKey != "character.player.self")
            .Should().OnlyContain(ally => ally.Level == 1);
        if (scenario == "dummy-rupture-7") dto.Enemies.Single().Level.Should().Be(7);
        else dto.Enemies.Should().OnlyContain(enemy => enemy.Level == null);
    }

    [Theory]
    [InlineData("dummy-2")]
    [InlineData("dummy-effroi-1")]
    [InlineData("dummy-deni-8")]
    [InlineData("dummy-rupture-02")]
    [InlineData("dummy-effroi-rupture-7")]
    public void RejectsUnknownAndMixedBuilds(string scenario) =>
        DeveloperCombatTraining.AcceptsScenario(scenario).Should().BeFalse();

    [Theory]
    [InlineData("effroi")]
    [InlineData("rupture")]
    [InlineData("deni")]
    public void UnlocksOneBranchStepAtATimeAndScalesVitalityWithoutChangingRarity(string branch)
    {
        for (var level = 2; level <= 7; level++)
        {
            var combat = Open($"dummy-{branch}-{level}").RequireActiveTacticalCombat();
            var dto = CombatantRuntimeDto.FromDomain(combat.Enemies.Single(), 0, combat.EmotionalAffinityMatrix);

            dto.Rarity.Should().Be("Common");
            dto.MaxVitality.Should().Be((int)Math.Round(65 * (1m + .1m * (level - 1)), MidpointRounding.AwayFromZero));
            dto.EnemyTalents!.Talents.Count(talent => talent.Kind == "Innate").Should().Be(1);
            dto.EnemyTalents.Talents.Count(talent => talent.Kind == "Branch").Should().Be(Math.Min(level - 1, 5));
            dto.EnemyTalents.Talents.Count(talent => talent.Kind == "Final").Should().Be(level == 7 ? 1 : 0);
        }
    }

    [Fact]
    public void ReloadedCombatKeepsTheSameBuildAndItsRealSkills()
    {
        var run = Open("dummy-effroi-7");
        var before = run.RequireActiveTacticalCombat();
        var after = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();

        var original = CombatantRuntimeDto.FromDomain(before.Enemies.Single(), 0, before.EmotionalAffinityMatrix);
        var reloaded = CombatantRuntimeDto.FromDomain(after.Enemies.Single(), 0, after.EmotionalAffinityMatrix);
        reloaded.EnemyTalents.Should().BeEquivalentTo(original.EnemyTalents);
        reloaded.Skills.Should().BeEquivalentTo(original.Skills);
        after.Enemies.Single().Skills.Single(skill => skill.IsUltimate).StatusEffects.Should().ContainSingle();
    }

    private static Run Open(string scenario) =>
        DeveloperCombatTraining.Create(Guid.NewGuid(), "Compte", new PlayerRunSnapshotCharacter(
            Guid.NewGuid(), "character.player.self", "Porteur",
            new PlayerRunSnapshotCharacterStats(200, 99, 99, 0, 99, 99, 99, 0, 0), []), scenario,
            new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
}
