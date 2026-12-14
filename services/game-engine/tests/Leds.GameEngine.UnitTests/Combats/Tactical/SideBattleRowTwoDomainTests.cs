using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void FormationElanAppliesOnRealMovementAndPersistsUntilEndOfNextActivation()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Interposition | CounterGuardTalents.Elan);

        combat.MoveActiveCombatantToRank(SideBattleRank.Middle);
        porteur.EffectiveSpeed.Should().Be(26);
        combat.CounterGuardDamageMultiplier(porteur).Should().Be(.95m);
        combat.CounterGuardDamageMultiplier(ally).Should().Be(1m);

        var restored = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value), combat.EmotionalAffinityMatrix);
        var restoredPorteur = restored.CounterGuardPorteur!;
        restoredPorteur.EffectiveSpeed.Should().Be(26);
        restored.CounterGuardDamageMultiplier(restoredPorteur).Should().Be(.95m);
        restored.AdvanceToNextCombatant();
        restored.AdvanceToNextCombatant();
        restored.AdvanceToNextCombatant();
        restored.ActiveCombatantId.Should().Be(restoredPorteur.Id.Value);
        restoredPorteur.EffectiveSpeed.Should().Be(26);
        restored.CounterGuardDamageMultiplier(restoredPorteur).Should().Be(.95m);
        restored.AdvanceToNextCombatant();
        restoredPorteur.EffectiveSpeed.Should().Be(24);
        restored.CounterGuardDamageMultiplier(restoredPorteur).Should().Be(1m);
    }

    [Fact]
    public void InterpositionAlsoGrantsFormationElanButRepeatingMovementRefreshesWithoutStacking()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Interposition | CounterGuardTalents.Elan);

        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.TryInterceptCounterGuardHit(enemy, ally, Skill("test.weapon", "Physical")).Should().NotBeNull();
        combat.RankOf(porteur).Should().Be(SideBattleRank.Front);
        combat.CompleteCounterGuardInterposition(ally).Should().NotBeNull();
        combat.RankOf(porteur).Should().Be(SideBattleRank.Middle);
        porteur.EffectiveSpeed.Should().Be(26);
        combat.CounterGuardDamageMultiplier(porteur).Should().Be(.95m);
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        combat.MoveActiveCombatantToRank(SideBattleRank.Front);
        combat.AdvanceToNextCombatant();
        porteur.EffectiveSpeed.Should().Be(26);
        porteur.StatusEffects.Should().ContainSingle(effect =>
            effect.Key == TacticalCombat.CounterGuardElanEffectKey && effect.Stacks == 1);
    }

    [Fact]
    public void RearProtectionUsesRelativeRanksAndAlsoReducesPeriodicDamage()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var front = Ally("front", "Mané", "Support", 100, speed: 15);
        var middle = Ally("middle", "Mina", "Support", 100, speed: 12);
        var rear = Ally("rear", "Élise", "Support", 100, speed: 8);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 5);
        var combat = Make([(porteur, SideBattleRank.Middle), (front, SideBattleRank.Front),
                (middle, SideBattleRank.Middle), (rear, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection);

        combat.CounterGuardDamageMultiplier(front).Should().Be(1m);
        combat.CounterGuardDamageMultiplier(middle).Should().Be(1m);
        combat.CounterGuardDamageMultiplier(rear).Should().Be(.9m);
        combat.CounterGuardDamageMultiplier(enemy).Should().Be(1m);
        combat.CounterGuardDamageMultiplier(porteur).Should().Be(1m);

        combat.MoveActiveCombatantToRank(SideBattleRank.Front);
        combat.CounterGuardDamageMultiplier(middle).Should().Be(.9m);
        rear.ApplyStatusEffect(CombatStatusEffect.Create("test.poison", "Poison", StatusEffectKind.DamageOverTime,
            0, 3 * CombatTime.TicksPerTurn, magnitude: 20, tickInterval: CombatTime.TicksPerTurn));
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        rear.CurrentVitality.Should().Be(82);

        porteur.ApplyVitalityDamage(porteur.CurrentVitality);
        combat.OnCombatantDefeated(porteur.Id.Value);
        combat.CounterGuardDamageMultiplier(rear).Should().Be(1m);
    }

    [Fact]
    public void SecondOpeningSurvivesPersistenceButNotThePorteursNextActivation()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte);

        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.TryInterceptCounterGuardHit(enemy, ally, Skill("test.weapon", "Magic")).Should().NotBeNull();
        combat.CompleteCounterGuardInterception(riposted: false).Should().Be(2);

        var restored = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value), combat.EmotionalAffinityMatrix);
        var restoredPorteur = restored.CounterGuardPorteur!;
        restored.CounterGuardDelayedWindows.Should().ContainSingle(window =>
            window.ProtectedId == porteur.Id.Value && window.TriggerRound == 2
            && window.FirstEligibleTick == restored.CurrentTick + 1);
        restored.TryConsumeDelayedCounterGuard(ally.Id.Value, [enemy.Id.Value]).Should().BeNull();
        var restoredAlly = restored.Allies.Single(unit => unit.Id == ally.Id);
        restoredAlly.ApplyStatusEffect(CombatStatusEffect.Create("test.poison", "Poison", StatusEffectKind.DamageOverTime,
            restored.StatusClockFor(ally.Id.Value), 3 * CombatTime.TicksPerTurn,
            magnitude: 20, tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: enemy.Id.Value));

        restored.AdvanceToNextCombatant();

        restoredAlly.CurrentVitality.Should().Be(80);
        restored.ActivationStatusTicks.Should().ContainSingle().Which.SecondOpeningExpired.Should().BeFalse();
        restored.CounterGuardDelayedWindows.Should().ContainSingle();
        restored.CounterGuardResolveMultiplier(restoredPorteur).Should().Be(1m);

        restored.AdvanceToNextCombatant();

        restored.ActiveCombatantId.Should().Be(porteur.Id.Value);
        restored.ActivationStatusTicks.Should().ContainSingle().Which.SecondOpeningExpired.Should().BeTrue();
        restored.CounterGuardDelayedWindows.Should().BeEmpty();
        restored.TryConsumeDelayedCounterGuard(ally.Id.Value, [enemy.Id.Value]).Should().BeNull();
        restored.CounterGuardResolveMultiplier(restoredPorteur).Should().Be(1.05m);
    }
}
