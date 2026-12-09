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
            .Should().Be((250, 10, 150, 5, 10));
        (boss.EffectiveAttackPower, boss.EffectiveDefense, boss.EffectiveMagicAttack, boss.EffectiveMagicDefense)
            .Should().Be((25, 25, 35, 35));
        dto.NaturalEmotionalRegister.Should().Be("effroi");
        dto.EnemyTalents!.Talents.Should().HaveCount(7);
        combat.RankOf(boss).Should().Be(SideBattleRank.Back);
        combat.Enemies.Where(enemy => enemy != boss).Should().HaveCount(2)
            .And.OnlyContain(enemy => combat.RankOf(enemy) == SideBattleRank.Front
                && enemy.StatusEffects.Any(effect => effect.DisplayName == "Aura menaçante"));
        combat.Allies.Should().OnlyContain(ally => ally.StatusEffects.Any(effect => effect.DisplayName == "Terreur"));
    }

    [Fact]
    public void ReinforcementWaitsAtHalfHealthThenUsesOnlyOneVacantFrontSlotAfterReload()
    {
        var run = Open();
        var combat = run.RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        boss.ApplyVitalityDamage(125);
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
        boss.ApplyVitalityDamage(188);
        var resolver = new CombatSkillEffectResolver();
        var skill = combat.Protagonist!.Skills.Single(skill => skill.Key == "skill.basic.guard");
        var result = resolver.Resolve(combat, combat.Protagonist!, skill, [combat.Protagonist!]);
        result.FollowUpEvents!.Where(evt => evt.Kind == "Move").Select(evt => evt.Rank)
            .Should().Equal("middle", "front", "back");
        var tremor = result.FollowUpEvents!.Single(evt => evt.Visual == "quake");
        tremor.Impacts.Should().HaveCount(6);
        tremor.Impacts.Single(hit => hit.CombatantId == boss.Id.Value).VitalityDelta.Should().Be(5);
        tremor.Impacts.Should().OnlyContain(hit => hit.GuardAbsorbed == 0 && hit.VitalityDelta > 0);
        combat.RankOf(boss).Should().Be(SideBattleRank.Back);
        boss.EffectiveAttackPower.Should().Be(25);
        boss.EffectiveDefense.Should().Be(25);
        resolver.Resolve(combat, combat.Protagonist!, skill, [combat.Protagonist!]).FollowUpEvents.Should().BeNull();
    }

    [Fact]
    public void RotationUsesManaHasThreeImpactsAndSlowsOnlyTheFrontRank()
    {
        var combat = Open().RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);
        combat.AdvanceToNextCombatant();
        var events = driver.PlayWhileEnemyHasInitiative(combat).Events;
        var spin = events.Where(evt => evt.SkillKey == TacticalCombat.TrainingBossRotation).ToArray();
        spin.Select(evt => evt.Visual).Should().Equal("spin", "spin-hit", "spin-last");
        var mina = combat.Allies.Single(ally => ally.DisplayName == "Mina");
        spin.Should().OnlyContain(evt => evt.Impacts.All(hit => hit.CombatantId == mina.Id.Value));
        boss.Mana.Should().Be(130);
        combat.RankOf(boss).Should().Be(SideBattleRank.Middle);
        combat.RemainingCooldown(boss.Id.Value, TacticalCombat.TrainingBossRotation).Should().Be(4);
        combat.Allies.Where(ally => combat.RankOf(ally) != SideBattleRank.Front)
            .Should().OnlyContain(ally => !ally.StatusEffects.Any(effect => effect.DisplayName == "Ralentissement"));
        events.Should().Contain(evt => evt.SkillName == "Ralentissement"
            && evt.Impacts.Any(hit => hit.CombatantId == combat.Protagonist!.Id.Value));
    }

    [Fact]
    public void ForcedShieldRequiresTheBackAndWeaknessRequiresMoreThanAQuarterAtTheFront()
    {
        var combat = Open().RequireActiveTacticalCombat();
        var boss = combat.TrainingBoss!;
        var shield = combat.TrainingBossShieldFor(boss);
        shield.Should().NotBeNull().And.NotBe(boss);
        combat.MoveTrainingBoss(SideBattleRank.Front);
        combat.TrainingBossShieldFor(boss).Should().BeNull();
        combat.TryWeakenTrainingBoss(boss, 62).Should().BeNull();
        combat.TryWeakenTrainingBoss(boss, 63).Should().NotBeNull();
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
    public void TheBackRankShieldRedirectsARealHitAndExplainsThePreview()
    {
        var battle = Open().RequireActiveTacticalCombat();
        var boss = battle.TrainingBoss!;
        var hero = battle.Protagonist!;
        hero.ApplyEquipmentCombatModifiers(10, 0, 0);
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
        boss.CurrentVitality.Should().Be(250);
        boss.Guard.Should().Be(10);
    }

    private static Run Open() => DeveloperCombatTraining.Create(Guid.NewGuid(), "Compte", new PlayerRunSnapshotCharacter(
        Guid.NewGuid(), "character.player.self", "Porteur",
        new PlayerRunSnapshotCharacterStats(200, 99, 99, 0, 99, 99, 99, 0, 0), []),
        "grand-mannequin", DateTimeOffset.UnixEpoch);
}
