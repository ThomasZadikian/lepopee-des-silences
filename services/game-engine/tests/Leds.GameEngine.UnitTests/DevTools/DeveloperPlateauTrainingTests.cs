using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class DeveloperPlateauTrainingTests
{
    [Theory]
    [InlineData("service", TacticalCombat.PlateauStep)]
    [InlineData("casse", TacticalCombat.PlateauRevers)]
    [InlineData("interrompu", TacticalCombat.PlateauRenverse)]
    public void WorkshopBuildPreservesBiographyAndOneBranchAtMaximumLevel(string branch, string unlockedSkill)
    {
        var beginner = DeveloperPlateauTraining.Create(1, null, "Common");
        beginner.EnemyTalents!.BranchName.Should().BeNull();
        beginner.Skills.Select(skill => skill.Key).Should().Equal(TacticalCombat.PlateauService);
        beginner.MaxVitality.Should().Be(75);

        var plateau = DeveloperPlateauTraining.Create(7, branch, "Epic");
        plateau.MaxVitality.Should().Be(150);
        plateau.EnemyTalents!.Progression.Level.Should().Be(7);
        plateau.EnemyTalents.InitialRank.Should().Be(SideBattleRank.Middle);
        plateau.Skills.Select(skill => skill.Key).Should()
            .Equal(TacticalCombat.PlateauService, unlockedSkill, TacticalCombat.PlateauGrandService);

        var fight = Fight(plateau);
        var resumed = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value),
            fight.EmotionalAffinityMatrix);
        var reloaded = resumed.Enemies.Single();
        reloaded.EnemyTalents.Should().BeEquivalentTo(plateau.EnemyTalents);
        reloaded.SourceDefinitionKey.Should().Be(TacticalCombat.PlateauDefinition);
        reloaded.MaxVitality.Should().Be(plateau.MaxVitality);
    }

    [Fact]
    public void PhysicalRangedServiceAndGrandServiceRespectTheActualChosenRanks()
    {
        var plateau = DeveloperPlateauTraining.Create(7, "service", "Common");
        var fight = Fight(plateau);
        var back = fight.Allies.Single(hero => fight.RankOf(hero) == SideBattleRank.Back);
        var middle = fight.Allies.Single(hero => fight.RankOf(hero) == SideBattleRank.Middle);
        SideBattleTargeting.ResolveTargets(fight, plateau, plateau.Skills.First(), back.Id.Value)
            .Should().Equal(back);
        var final = plateau.Skills.Single(skill => skill.Key == TacticalCombat.PlateauGrandService);
        SideBattleTargeting.ResolveTargets(fight, plateau, final, back.Id.Value)
            .Should().Equal(back, middle);
        TacticalCombat.CanCounterGuardInterceptStrike(final, 2).Should().BeFalse();
    }

    [Fact]
    public void SuccessfulServiceConsumesOldAngleAndCreatesNewOneAfterItsMovement()
    {
        var plateau = DeveloperPlateauTraining.Create(6, "service", "Common");
        var fight = Fight(plateau);
        var back = fight.Allies.Single(hero => fight.RankOf(hero) == SideBattleRank.Back);

        var service = plateau.Skills.First();
        var first = Land(fight, plateau, service, back);
        first.FollowUpEvents.Should().ContainSingle(effect => effect.Kind == "Move" && effect.Rank == "front");
        plateau.Guard.Should().Be(4);
        TacticalCombat.HasPlateauAngle(plateau).Should().BeTrue();

        var second = Land(fight, plateau, service, back);
        second.FollowUpEvents.Should().ContainSingle(effect => effect.Kind == "Move" && effect.Rank == "middle");
        TacticalCombat.HasPlateauAngle(plateau).Should().BeTrue();
        plateau.Guard.Should().Be(4);
    }

    [Fact]
    public void ReversBreaksGuardThenExposesAndPushes()
    {
        var plateau = DeveloperPlateauTraining.Create(6, "casse", "Common");
        var fight = Fight(plateau);
        var hero = fight.Allies.Single(unit => fight.RankOf(unit) == SideBattleRank.Front);
        hero.GainGuard(6);
        var revers = plateau.Skills.Single(skill => skill.Key == TacticalCombat.PlateauRevers);

        var result = Land(fight, plateau, revers, hero);
        hero.Guard.Should().Be(0);
        hero.CurrentVitality.Should().BeLessThan(hero.MaxVitality);
        hero.EffectivePhysicalDamageTakenPercent.Should().Be(10);
        result.FollowUpEvents.Should().ContainSingle(effect => effect.ActorId == hero.Id.Value && effect.Rank == "middle");
    }

    [Fact]
    public void RetardLowersHealingAndRefundsManaOnlyAfterTheFirstApplication()
    {
        var plateau = DeveloperPlateauTraining.Create(4, "interrompu", "Common");
        var fight = Fight(plateau);
        var hero = fight.Allies.Single(unit => fight.RankOf(unit) == SideBattleRank.Front);
        var service = plateau.Skills.First();

        Land(fight, plateau, service, hero);
        hero.EffectiveSpeed.Should().Be(18);
        hero.EffectiveHealingBonusPercent.Should().Be(-15);
        var manaBefore = plateau.Mana;
        var reapplied = Land(fight, plateau, service, hero);
        reapplied.LogEntries.Should().ContainSingle(entry => entry.Type == "ManaRestored");
        (manaBefore - plateau.Mana).Should().Be(4);
        hero.StatusEffects.Should().ContainSingle(effect => effect.Key == TacticalCombat.PlateauDelayKey);
    }

    private static TacticalCombat Fight(Combatant plateau)
    {
        var run = TestGameEngineFactory.CreateRun();
        plateau.ApplyEquipmentCombatModifiers(100, 0, 0);
        return TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoom.Id, run.CurrentRoom.Nodes.First().Id,
            [(Hero("avant"), new(SideBattleRank.Front, 0)),
                (Hero("milieu"), new(SideBattleRank.Middle, 1)), (Hero("arrière"), new(SideBattleRank.Back, 2))],
            [(plateau, new(SideBattleRank.Middle, 0))], DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
    }

    private static Combatant Hero(string label) => Combatant.Create(CombatantId.New(), $"test.hero.{label}", label,
        CombatantSide.Player, "Guard", 600, 600, 0, 0, 25, 0, defense: 8, speed: 20);

    private static CombatSkillEffectResolution Land(TacticalCombat fight, Combatant source, CombatantSkill skill, Combatant target)
    {
        var result = new CombatSkillEffectResolver().Resolve(fight, source, skill, [target]);
        result.LogEntries.Should().NotContain(entry => entry.Type == "AttackMissed");
        return result;
    }
}
