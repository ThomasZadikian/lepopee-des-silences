using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class DeveloperBossTrainingTests
{
    [Fact]
    public void StartsWithOneEpicBossAndTwoEmpoweredFrontlineDummies()
    {
        DeveloperCombatTraining.AcceptsScenario("grand-mannequin").Should().BeTrue();
        var combat = Open().RequireActiveTacticalCombat();
        var boss = combat.Enemies.Single(enemy => enemy.Rarity == "Epic");
        var dto = CombatantRuntimeDto.FromDomain(boss, 0, combat.EmotionalAffinityMatrix);
        (boss.MaxVitality, boss.Guard, boss.Mana, boss.EffectiveFocus, boss.EffectiveSpeed)
            .Should().Be((713, 29, 428, 14, 29));
        (boss.EffectiveAttackPower, boss.EffectiveDefense, boss.EffectiveMagicAttack, boss.EffectiveMagicDefense)
            .Should().Be((71, 71, 100, 100));
        dto.NaturalEmotionalRegister.Should().Be("neutral");
        dto.IncomingAffinities.Should().OnlyContain(a=>a.Outcome=="Neutral");
        dto.RarityStatBonusPercent.Should().Be(125);
        dto.EnemyTalents!.Talents.Should().HaveCount(7);
        (dto.EnemyTalents.Level, dto.EnemyTalents.TalentPoints, dto.EnemyTalents.TalentStatBonusPercent)
            .Should().Be((7, 6, 60));
        var onStage = TacticalCombatRuntimeDto.FromDomain(combat).Enemies.Single(unit => unit.Combatant.Id == boss.Id.Value);
        (onStage.Level, onStage.TalentPoints, onStage.TalentStatBonusPercent).Should().Be((7, 6, 60));
        combat.RankOf(boss).Should().Be(SideBattleRank.Back);
        combat.Enemies.Where(enemy => enemy != boss).Should().HaveCount(2)
            .And.OnlyContain(enemy => combat.RankOf(enemy) == SideBattleRank.Front
                && enemy.StatusEffects.Any(effect => effect.DisplayName == "Aura menaçante"));
        combat.Allies.Should().OnlyContain(ally => ally.StatusEffects.Any(effect => effect.DisplayName == "Terreur"));
    }

    [Fact]
    public void MassiveStrikeUsesScaledAttackDefenseTerrorAndGuardInOrder()
    {
        var battle = Open().RequireActiveTacticalCombat();
        var boss = battle.TrainingBoss!;
        var hero = battle.Protagonist!;
        battle.MoveTrainingBoss(SideBattleRank.Middle);
        boss.ApplyEquipmentCombatModifiers(100, 0, 0); // isolated test: don't miss
        var strike = boss.Skills.Single(skill => skill.DisplayName == "Frappe de bois massive");
        SideBattleTargeting.LegalCenters(battle, boss, strike).Should().Contain(hero);

        hero.GainGuard(11);
        var baseDamage = TestDirectDamage.Neutral(battle, boss, hero, strike);
        baseDamage.Should().Be(66);
        var result = new CombatSkillEffectResolver().Resolve(battle, boss, strike, [hero]);
        var rolledDamage = result.LogEntries.Any(entry => entry.Type == "CriticalHit")
            ? TestDirectDamage.Scale(baseDamage, 1.6) : baseDamage;
        var impact = result.PrimaryImpacts!.Single(hit => hit.CombatantId == hero.Id.Value);
        impact.VitalityDelta.Should().Be(TestDirectDamage.Scale(rolledDamage, 1.04) - 11);
        impact.GuardAbsorbed.Should().Be(11);
    }

    [Fact]
    public void ReinforcementWaitsAtHalfHealthThenUsesOnlyOneVacantFrontSlotAfterReload()
    {
        var run = Open();
        var combat = run.RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        boss.ApplyVitalityDamage(boss.MaxVitality - boss.MaxVitality / 2);
        var resolver = new CombatSkillEffectResolver();
        var skill = combat.Protagonist!.Skills.Single(skill => skill.Key == "skill.basic.guard");
        var waiting = resolver.Resolve(combat, combat.Protagonist, skill, [combat.Protagonist]);
        waiting.FollowUpEvents.Should().BeNull();
        combat.Enemies.Where(enemy => !enemy.IsDefeated).Should().HaveCount(3);

        run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        combat = run.RequireActiveTacticalCombat();
        var defeated = combat.Enemies.First(enemy => enemy != combat.TrainingBoss);
        defeated.ApplyVitalityDamage(defeated.CurrentVitality);
        combat.OnCombatantDefeated(defeated.Id.Value);
        var result = resolver.Resolve(combat, combat.Protagonist!, skill, [combat.Protagonist!]);
        var spawn = result.FollowUpEvents!.Single(evt => evt.SpawnedId.HasValue);
        var reinforcement = combat.Enemies.Single(enemy => enemy.Id.Value == spawn.SpawnedId);
        combat.RankOf(reinforcement).Should().Be(SideBattleRank.Front);
        combat.Enemies.Where(enemy => !enemy.IsDefeated).Should().HaveCount(3);
        combat.InitiativeOrder.Should().NotContain(reinforcement.Id.Value);
        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        restored.Enemies.Where(enemy => !enemy.IsDefeated).Should().HaveCount(3);
        restored.Enemies.Should().Contain(enemy => enemy.Id.Value == reinforcement.Id.Value);
        resolver.Resolve(combat, combat.Protagonist!, skill, [combat.Protagonist!]).FollowUpEvents.Should().BeNull();
    }

    [Fact]
    public void QuarterHealthAnimatesEveryRankAndOneMapWideTremorWithoutRepeating()
    {
        var combat = Open().RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        boss.ApplyVitalityDamage(boss.MaxVitality - boss.MaxVitality / 4);
        var resolver = new CombatSkillEffectResolver();
        var skill = combat.Protagonist!.Skills.Single(skill => skill.Key == "skill.basic.guard");
        var result = resolver.Resolve(combat, combat.Protagonist!, skill, [combat.Protagonist!]);
        result.FollowUpEvents!.Where(evt => evt.Kind == "Move").Select(evt => evt.Rank)
            .Should().Equal("middle", "front", "back");
        var tremor = result.FollowUpEvents!.Single(evt => evt.Visual == "quake");
        tremor.Impacts.Should().HaveCount(6);
        tremor.ThreatenedTargetIds.Should().BeEquivalentTo(tremor.Impacts.Select(hit => hit.CombatantId));
        tremor.Impacts.Single(hit => hit.CombatantId == boss.Id.Value).VitalityDelta.Should().Be(boss.MaxVitality / 50);
        tremor.Impacts.Should().OnlyContain(hit => hit.GuardAbsorbed == 0 && hit.VitalityDelta > 0);
        combat.RankOf(boss).Should().Be(SideBattleRank.Back);
        boss.EffectiveAttackPower.Should().Be(71);
        boss.EffectiveDefense.Should().Be(71);
        resolver.Resolve(combat, combat.Protagonist!, skill, [combat.Protagonist!]).FollowUpEvents.Should().BeNull();
    }

    [Fact]
    public void RotationUsesManaHasThreeImpactsAndSlowsOnlyTheFrontRank()
    {
        var combat = Open().RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);
        combat.ActiveCombatantId.Should().Be(boss.Id.Value);
        var events = driver.PlayWhileEnemyHasInitiative(combat).Events;
        var spin = events.Where(evt => evt.SkillKey == TacticalCombat.TrainingBossRotation).ToArray();
        spin.Select(evt => evt.Visual).Should().Equal("spin", "spin-hit", "spin-last");
        var mina = combat.Allies.Single(ally => ally.DisplayName == "Mina");
        spin.Should().OnlyContain(evt => evt.Impacts.All(hit => hit.CombatantId == mina.Id.Value));
        foreach (var strike in spin)
            strike.ThreatenedTargetIds.Should().Equal(mina.Id.Value);
        boss.Mana.Should().Be(408);
        combat.RankOf(boss).Should().Be(SideBattleRank.Middle);
        combat.RemainingCooldown(boss.Id.Value, TacticalCombat.TrainingBossRotation).Should().Be(4);
        combat.Allies.Where(ally => combat.RankOf(ally) != SideBattleRank.Front)
            .Should().OnlyContain(ally => !ally.StatusEffects.Any(effect => effect.DisplayName == "Ralentissement"));
        events.Should().Contain(evt => evt.SkillName == "Ralentissement"
            && evt.Impacts.Any(hit => hit.CombatantId == combat.Protagonist!.Id.Value));
    }

    [Fact]
    public void ForcedShieldRequiresTheBackAndWeaknessAccumulatesFifteenPercentAtTheFront()
    {
        var combat = Open().RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        var shield = combat.TrainingBossShieldFor(boss);
        shield.Should().NotBeNull().And.NotBe(boss);
        combat.MoveTrainingBoss(SideBattleRank.Front);
        combat.TrainingBossShieldFor(boss).Should().BeNull();
        var threshold = (int)Math.Ceiling(boss.MaxVitality * 0.15m);
        combat.TryWeakenTrainingBoss(boss, 35).Should().BeNull();
        combat.TryWeakenTrainingBoss(boss, threshold - 36).Should().BeNull();
        combat.TryWeakenTrainingBoss(boss, 1).Should().NotBeNull();
        combat.RankOf(boss).Should().Be(SideBattleRank.Back);
        boss.IsStunned.Should().BeTrue();
        combat.CounterGuardDamageMultiplier(boss).Should().Be(1.15m);
        combat.Enemies.Where(enemy => enemy != boss).Should().OnlyContain(enemy =>
            enemy.StatusEffects.Any(effect => effect.Key == TacticalCombat.TrainingBossRally && effect.Magnitude == 5));
        for (var turn = 0; turn < 2; turn++)
        {
            boss.TickStatusEffects(combat.StatusClockFor(boss.Id.Value) + CombatTime.TicksPerTurn * (turn + 1));
            boss.IsStunned.Should().BeTrue();
        }
        boss.TickStatusEffects(combat.StatusClockFor(boss.Id.Value) + CombatTime.TicksPerTurn * 3);
        boss.IsStunned.Should().BeFalse();
    }

    [Fact]
    public void FrontWindowSurvivesReloadButNotLeavingTheFrontRank()
    {
        var run = Open();
        var before = run.RequireActiveTacticalCombat();
        var boss = before.TrainingBoss!;
        before.MoveTrainingBoss(SideBattleRank.Front);
        var threshold = (int)Math.Ceiling(boss.MaxVitality * 0.15m);
        before.TryWeakenTrainingBoss(boss, 40).Should().BeNull();
        var after = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        after.TryWeakenTrainingBoss(after.TrainingBoss!, threshold - 40).Should().NotBeNull();

        before.ReboundTrainingBoss();
        before.TryWeakenTrainingBoss(boss, threshold).Should().BeNull();
        before.MoveTrainingBoss(SideBattleRank.Front);
        before.TryWeakenTrainingBoss(boss, 35).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BossTrainingStartsAndReloadsWithOnlyTheStandardExerciseSkills(bool configured)
    {
        var setup = configured
            ? new DeveloperTrainingSetup([new("boss", 7, "Epic")])
            : null;
        var run = Open(setup: setup);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));

        foreach (var active in new[] { run, reloaded })
        {
            var combat = TacticalCombatRuntimeDto.FromDomain(active.RequireActiveTacticalCombat());
            foreach (var ally in combat.Allies)
            {
                ally.Combatant.Skills.Select(skill => skill.Key).Should().Equal("skill.basic.strike");
                ally.BasicGuard!.Key.Should().Be(TacticalBasicGuard.Key);
                ally.BasicGuard.EffectiveManaCost.Should().Be(0);
            }
        }
    }

    [Fact]
    public void TheBackRankShieldRedirectsARealHitAndExplainsThePreview()
    {
        var battle = Open().RequireActiveTacticalCombat();
        var boss = battle.TrainingBoss!;
        var hero = battle.Protagonist!;
        foreach (var _ in battle.InitiativeOrder.TakeWhile(id => id != hero.Id.Value).ToArray())
            battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(hero.Id.Value);
        hero.ApplyEquipmentCombatModifiers(100, 0, 0);
        var strike = hero.Skills.Single(skill => skill.Key == "skill.basic.strike");
        var shield = battle.TrainingBossShieldFor(boss)!;
        var forecast = TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(unit => unit.Combatant.Id == hero.Id.Value)
            .Combatant.Skills.Single(skill => skill.Key == strike.Key).TargetPreviews!.Single(preview => preview.TargetId == boss.Id.Value);
        forecast.Amount.Should().Be(0);
        forecast.RedirectedToName.Should().Be(shield.DisplayName);

        var result = new CombatSkillEffectResolver().Resolve(battle, hero, strike, [boss]);
        var redirect = result.AllyRedirects!.Single();
        (redirect.ProtectedId, redirect.ProtectorId, redirect.Kind).Should().Be((boss.Id.Value, shield.Id.Value, "BossShield"));
        var actual = result.PrimaryImpacts!.Single(hit => hit.CombatantId == shield.Id.Value);
        actual.VitalityDelta.Should().BeGreaterThan(0);
        boss.CurrentVitality.Should().Be(713);
        boss.Guard.Should().Be(29);
    }

    [Theory]
    [InlineData(0, false, 1, 0, 563)]
    [InlineData(3, false, 4, 30, 638)]
    [InlineData(3, true, 5, 40, 663)]
    public void ShorterBossTreesUseTheSameLevelsAndOnlyTheirUnlockedTalents(
        int rank, bool final, int level, int bonus, int vitality)
    {
        var run = Open(new CombatTalentProgression(3, rank, final));
        var combat = run.RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        var enemy = TacticalCombatRuntimeDto.FromDomain(combat).Enemies.Single(unit => unit.Combatant.Id == boss.Id.Value);
        (enemy.Level, enemy.TalentStatBonusPercent, boss.MaxVitality).Should().Be((level, bonus, vitality));
        enemy.Combatant.EnemyTalents!.Talents.Should().HaveCount(level);
        enemy.Combatant.EnemyTalents.BranchSize.Should().Be(3);
        enemy.Combatant.EnemyTalents.Talents.Should().NotContain(talent => talent.Name == "Bouclier forcé" || talent.Name == "Faiblesse");
        combat.TrainingBossShieldFor(boss).Should().BeNull();
        combat.Protagonist!.StatusEffects.Any(effect => effect.Key == TacticalCombat.TrainingBossTerror).Should().Be(final);
        combat.MoveTrainingBoss(SideBattleRank.Front);
        combat.TryWeakenTrainingBoss(boss, boss.MaxVitality / 2).Should().BeNull();
        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();
        var restoredBoss = restored.TrainingBoss!;
        restoredBoss.MaxVitality.Should().Be(vitality);
        TacticalCombatRuntimeDto.FromDomain(restored).Enemies.Single(unit => unit.Combatant.Id == restoredBoss.Id.Value)
            .TalentStatBonusPercent.Should().Be(bonus);
    }

    private static Run Open(CombatTalentProgression? bossTalents = null, DeveloperTrainingSetup? setup = null) =>
        DeveloperCombatTraining.Create(Guid.NewGuid(), "Compte", new PlayerRunSnapshotCharacter(
            Guid.NewGuid(), "character.player.self", "Porteur",
            new PlayerRunSnapshotCharacterStats(200, 99, 99, 0, 99, 99, 99, 0, 0), []),
            setup is null ? "grand-mannequin" : DeveloperCombatTraining.ConfigurationScenario,
            DateTimeOffset.UnixEpoch, bossTalents, setup);
}
