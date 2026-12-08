using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    private const CounterGuardTalents RankWideLeapBranch = CounterGuardTalents.Interposition | CounterGuardTalents.Elan
        | CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap | CounterGuardTalents.RankWideLeap;

    [Theory]
    [InlineData(SideBattleRank.Front)]
    [InlineData(SideBattleRank.Middle)]
    [InlineData(SideBattleRank.Back)]
    public void DedicatedBondCanCenterOnAnyEnemyButBasicAttackUsesOrdinaryReach(SideBattleRank sourceRank)
    {
        var strike = BasicForLeap();
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, [strike], speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, [strike], speed: 5);
        var front = Combatant.CreateEnemy("e1", "Avant", "Guard", 100, speed: 10);
        var middle = Combatant.CreateEnemy("e2", "Milieu", "Guard", 100, speed: 8);
        var back = Combatant.CreateEnemy("e3", "Arrière", "Guard", 100, speed: 6);
        var combat = Make([(porteur, sourceRank), (ally, SideBattleRank.Front)],
            [(front, SideBattleRank.Front), (middle, SideBattleRank.Middle), (back, SideBattleRank.Back)],
            talents: RankWideLeapBranch);
        var bond = porteur.Skills.Single(skill => skill.Key == TacticalCombat.RankWideLeapSkillKey);

        SideBattleTargeting.LegalCenters(combat, porteur, bond).Should().BeEquivalentTo([front, middle, back]);
        SideBattleTargeting.LegalCenters(combat, ally, bond).Should().BeEmpty();
        SideBattleTargeting.LegalCenters(combat, front, bond).Should().BeEmpty();
        SideBattleTargeting.LegalCenters(combat, porteur, strike)
            .Should().BeEquivalentTo(new[] { front, middle, back }
                .Where(enemy => SideBattleRanks.CanReachPhysically(sourceRank, combat.RankOf(enemy))));
        var skills = TacticalCombatRuntimeDto.FromDomain(combat).Allies
            .Single(unit => unit.Combatant.Id == porteur.Id.Value).Combatant.Skills;
        skills.Single(skill => skill.Key == bond.Key).TargetPreviews!.Should().OnlyContain(preview => preview.IsLeapingStrike);
        skills.Single(skill => skill.Key == strike.Key).TargetPreviews!.Should().OnlyContain(preview => !preview.IsLeapingStrike);
    }

    [Fact]
    public async Task DedicatedBondEndpointHitsOnlyTheChosenLivingRowAtReducedPowerAndExposesOnce()
    {
        var strike = BasicForLeap();
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, [strike], speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var near = Combatant.CreateEnemy("near", "Avant", "Guard", 100, speed: 10);
        var backA = Combatant.CreateEnemy("back-a", "Arrière A", "Guard", 100, speed: 8);
        var backB = Combatant.CreateEnemy("back-b", "Arrière B", "Guard", 100, speed: 7);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(porteur, SideBattleRank.Back)],
            [(near, SideBattleRank.Front), (backA, SideBattleRank.Back), (backB, SideBattleRank.Back)],
            run: run, talents: RankWideLeapBranch);
        var bond = porteur.Skills.Single(skill => skill.Key == TacticalCombat.RankWideLeapSkillKey);

        var snapshot = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        // Same actor, targets, round, registered attack key and deterministic rolls.
        // Remove the talent flag to obtain a 100% reference through the low-level resolver.
        snapshot.TacticalUsedOnceSkillKeysCsv = null;
        var baseline = TacticalCombatPersistenceMapper.ToDomain(snapshot, combat.EmotionalAffinityMatrix);
        var resolver = new CombatSkillEffectResolver();
        var baselineTargets = baseline.Enemies.Where(enemy => enemy.Id == backA.Id || enemy.Id == backB.Id).ToArray();
        resolver.Resolve(baseline, baseline.CounterGuardPorteur!, bond, baselineTargets);
        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), resolver,
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());

        var response = await handler.Handle(new(run.Id.Value, bond.Key, backA.Id.Value, false, porteur.Id.Value), default);

        var action = response.Events.Should().ContainSingle().Which;
        action.Visual.Should().Be("leap");
        action.SkillKey.Should().Be(bond.Key);
        action.TargetId.Should().Be(backA.Id.Value);
        action.Impacts.Select(impact => impact.CombatantId).Should().BeEquivalentTo(
            new[] { porteur.Id.Value, backA.Id.Value, backB.Id.Value });
        foreach (var target in new[] { backA, backB })
        {
            var reference = baselineTargets.Single(enemy => enemy.Id == target.Id);
            var unscaledDamage = reference.MaxVitality - reference.CurrentVitality;
            (target.MaxVitality - target.CurrentVitality).Should().Be((int)Math.Round(unscaledDamage * .75m,
                MidpointRounding.AwayFromZero));
        }
        near.CurrentVitality.Should().Be(near.MaxVitality);
        combat.RankOf(porteur).Should().Be(SideBattleRank.Back);
        porteur.StatusEffects.Should().ContainSingle(effect =>
            effect.Key == TacticalCombat.LeapingStrikeExposureKey && effect.Stacks == 1);
        porteur.StatusEffects.Should().ContainSingle(effect =>
            effect.Key == TacticalCombat.LeapingStrikeVigilanceKey && effect.Stacks == 1);
    }
}
