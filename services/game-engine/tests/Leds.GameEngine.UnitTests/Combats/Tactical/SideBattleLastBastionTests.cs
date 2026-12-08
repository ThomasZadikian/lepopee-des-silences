using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public async Task LastBastionActualCommandChangesCurrentAndMaximumHealthWithoutCountingAsHealing()
    {
        var (porteur, _, combat, run) = LastBastionFight();
        porteur.ApplyVitalityDamage(10);
        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());

        var response = await handler.Handle(new(run.Id.Value,
            TacticalCombat.LastBastionSkillKey, porteur.Id.Value, false, porteur.Id.Value), default);

        var cast = response.Events.Should().ContainSingle().Which;
        cast.Visual.Should().Be("guard");
        var impact = cast.Impacts.Should().ContainSingle().Which;
        impact.CombatantId.Should().Be(porteur.Id.Value);
        impact.MaxVitalityBefore.Should().Be(100);
        impact.MaxVitalityAfter.Should().Be(125);
        impact.VitalityDelta.Should().Be(-25);
        impact.VitalityCapacityOnly.Should().BeTrue();
        porteur.CurrentVitality.Should().Be(115);
        porteur.EffectiveDefense.Should().Be(25);
        porteur.EffectiveMagicDefense.Should().Be(20);
        porteur.Charge.Should().Be(0);
        combat.CounterGuardDamageMultiplier(porteur).Should().Be(.80m);
        var status = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().Combatant.StatusEffects
            .Should().ContainSingle(effect => effect.Key == Combatant.LastBastionStatusKey).Which;
        status.Magnitude.Should().Be(20);
    }

    [Fact]
    public void LastBastionSurvivesPersistenceAndRenewalThenExpiresAtTheEndOfFifthOwnTurn()
    {
        var (porteur, enemy, combat, _) = LastBastionFight();
        combat.ApplyLastBastion(porteur);
        porteur.ApplyVitalityDamage(4);
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        combat.ApplyLastBastion(porteur);
        porteur.CurrentVitality.Should().Be(121, "renewal changes the expiry, not the current health");
        porteur.StatusEffects.Should().ContainSingle(effect => effect.Key == Combatant.LastBastionStatusKey);
        var initialClock = combat.StatusClockFor(porteur.Id.Value);

        var serialized = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        var restored = TacticalCombatPersistenceMapper.ToDomain(serialized, combat.EmotionalAffinityMatrix);
        var restoredPorteur = restored.CounterGuardPorteur!;
        restoredPorteur.BaseMaxVitality.Should().Be(100);
        restoredPorteur.MaxVitality.Should().Be(125);
        restoredPorteur.CurrentVitality.Should().Be(121);
        restoredPorteur.RuntimeState.CurrentVitality.Should().Be(121);
        restoredPorteur.EffectiveDefense.Should().Be(25);
        restoredPorteur.EffectiveMagicDefense.Should().Be(20);
        while (restored.StatusClockFor(porteur.Id.Value) < initialClock + 5 * CombatTime.TicksPerTurn)
            restored.AdvanceToNextCombatant();

        restored.ActiveCombatantId.Should().Be(porteur.Id.Value);
        restoredPorteur.HasLastBastion.Should().BeTrue("the fifth subsequent owner activation is still protected");
        restored.AdvanceToNextCombatant();

        restored.ActiveCombatantId.Should().Be(enemy.Id.Value);
        restoredPorteur.HasLastBastion.Should().BeFalse();
        restoredPorteur.CurrentVitality.Should().Be(100);
        restoredPorteur.RuntimeState.CurrentVitality.Should().Be(100);
        restoredPorteur.EffectiveDefense.Should().Be(20);
        restoredPorteur.EffectiveMagicDefense.Should().Be(16);
        restored.CounterGuardDamageMultiplier(restoredPorteur).Should().Be(1m);
        var impact = TacticalImpactRecorder.BuildTickEvents(restored).Single().Impacts.Single();
        impact.MaxVitalityBefore.Should().Be(125);
        impact.MaxVitalityAfter.Should().Be(100);
        impact.VitalityDelta.Should().Be(21);
        impact.VitalityCapacityOnly.Should().BeTrue();
    }

    [Fact]
    public void LastBastionMitigatesPeriodicDamageAndDoesNotSurviveDefeat()
    {
        var (porteur, enemy, combat, _) = LastBastionFight();
        combat.ApplyLastBastion(porteur);
        porteur.ApplyStatusEffect(CombatStatusEffect.Create("test.bastion.poison", "Venin",
            StatusEffectKind.DamageOverTime, combat.StatusClockFor(porteur.Id.Value),
            durationTicks: 10 * CombatTime.TicksPerTurn, magnitude: 30,
            tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: enemy.Id.Value));
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        porteur.CurrentVitality.Should().Be(101, "the periodic impact receives 20% reduction");
        porteur.ApplyVitalityDamage(porteur.CurrentVitality);
        combat.OnCombatantDefeated(porteur.Id.Value);
        porteur.HasLastBastion.Should().BeFalse();
        porteur.MaxVitality.Should().Be(100);
    }

    private static (Combatant Porteur, Combatant Enemy, TacticalCombat Combat, Run Run) LastBastionFight()
    {
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur",
            CombatantSide.Player, "Protagonist", 100, 100, 0, 0, 0, 0,
            [TacticalCombat.CreateLastBastionSkill()], speed: 20, defense: 20, magicDefense: 16);
        var enemy = Combatant.CreateEnemy("e", "Ennemi", "Guard", 100, speed: 10);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)],
            run: run, talents: CounterGuardTalents.LastBastion);
        return (porteur, enemy, combat, run);
    }
}
