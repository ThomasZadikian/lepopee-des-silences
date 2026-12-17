using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData("Physical", "SingleEnemy")]
    [InlineData("Magic", "SingleEnemy")]
    [InlineData("Magic", "AllyOrEnemy")]
    public void FirmGuardUsesItsTalentWithoutRequiringATargetAndInterceptsOnlyOnce(string category, string targeting)
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 30);
        var first = Ally("first", "Mina", "Support", 100, speed: 10);
        var second = Ally("second", "Élise", "Support", 100, speed: 8);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 20);
        var combat = Make([(porteur, SideBattleRank.Front), (first, SideBattleRank.Middle), (second, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Designation);

        var obsoleteTargetedArm = () => combat.ArmCounterGuard(porteur.Id.Value, first.Id.Value);
        obsoleteTargetedArm.Should().Throw<DomainException>();
        combat.TurnStateOf(porteur.Id.Value).HasActed.Should().BeFalse();
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();

        var attack = CombatantSkill.Create("test.weapon", "Attaque", "Damage", targeting, "Damage", 0, 0, 5,
            category: category, emotionalRegister: "Neutral");
        combat.TryInterceptCounterGuardHit(enemy, porteur, attack).Should().BeNull();
        combat.TryInterceptCounterGuardHit(enemy, enemy, attack).Should().BeNull();
        var redirected = combat.TryInterceptCounterGuardHit(enemy, second, attack);
        redirected.Should().NotBeNull();
        redirected!.Protector.Should().BeSameAs(porteur);
        redirected.Focused.Should().BeTrue();
        redirected.DamageCancelled.Should().BeFalse();
        combat.CounterGuardProtectedId.Should().BeNull();
        combat.TryInterceptCounterGuardHit(enemy, first, Skill("test.weapon", category)).Should().BeNull();
    }

    [Fact]
    public void UnusedGuardAndUnansweredInterceptionsBuildPermanentAdditiveResolveUntilItIsSpent()
    {
        var (combat, porteur, first, _, enemy) = CounterGuardResolveFight();
        combat.ArmCounterGuard(porteur.Id.Value);

        for (var turn = 0; turn < 4; turn++) combat.AdvanceToNextCombatant();

        combat.ActiveCombatantId.Should().Be(porteur.Id.Value);
        combat.ActivationStatusTicks.Should().ContainSingle().Which.CounterGuardExpired.Should().BeTrue();
        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1.05m);
        var oldAttack = porteur.EffectiveAttackPower;
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.TryInterceptCounterGuardHit(enemy, first, Skill("test.magic", "Magic")).Should().NotBeNull();
        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1.05m);

        combat.CompleteCounterGuardInterception(riposted: false).Should().BeNull();
        combat.CompleteCounterGuardInterception(riposted: false).Should().BeNull();

        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1.10m);
        porteur.EffectiveAttackPower.Should().Be(oldAttack);
        combat.CounterGuardResolveMultiplier(first).Should().Be(1m);
        porteur.StatusEffects.Should().ContainSingle(effect =>
            effect.Key == TacticalCombat.CounterGuardResolveEffectKey && effect.IsPermanent && effect.Magnitude == 10);
        var restored = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value), combat.EmotionalAffinityMatrix);
        var restoredPorteur = restored.CounterGuardPorteur!;

        for (var turn = 0; turn < 10; turn++) restored.AdvanceToNextCombatant();

        restored.CounterGuardResolveMultiplier(restoredPorteur).Should().Be(1.10m);
        restored.ConsumeCounterGuardResolve(restoredPorteur);
        restored.CounterGuardResolveMultiplier(restoredPorteur).Should().Be(1m);
        restoredPorteur.StatusEffects.Should().NotContain(effect => effect.Key == TacticalCombat.CounterGuardResolveEffectKey);
    }

    [Fact]
    public void SecondOpeningAcceptsADifferentAllyButOnlyOnTheNextActivationAndOnlyOnce()
    {
        var (combat, porteur, first, second, enemy) = CounterGuardResolveFight(CounterGuardTalents.DelayedRiposte);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.TryInterceptCounterGuardHit(enemy, first, Skill("test.magic", "Magic")).Should().NotBeNull();
        combat.CompleteCounterGuardInterception(riposted: false).Should().Be(2);
        combat.CompleteCounterGuardInterception(riposted: false).Should().BeNull();
        combat.TryConsumeDelayedCounterGuard(second.Id.Value, [enemy.Id.Value]).Should().BeNull();
        combat.AdvanceToNextCombatant();
        combat.TryConsumeDelayedCounterGuard(porteur.Id.Value, [enemy.Id.Value]).Should().BeNull();
        combat.TryConsumeDelayedCounterGuard(enemy.Id.Value, [enemy.Id.Value]).Should().BeNull();
        combat.TryConsumeDelayedCounterGuard(second.Id.Value, [first.Id.Value]).Should().BeNull();
        porteur.ApplyStatusEffect(CombatStatusEffect.Create("test.root", "Entravé", StatusEffectKind.StatModifier,
            combat.StatusClockFor(porteur.Id.Value), 2 * CombatTime.TicksPerTurn, magnitude: -100,
            stat: CombatStat.Movement, isMagnitudePercentOfBaseStat: true));
        combat.TryConsumeDelayedCounterGuard(second.Id.Value, [enemy.Id.Value]).Should().BeNull();
        combat.CounterGuardDelayedWindows.Should().ContainSingle();
        porteur.DispelOneStatusStack(effect => effect.Key == "test.root").Should().BeTrue();

        combat.TryConsumeDelayedCounterGuard(second.Id.Value, [enemy.Id.Value]).Should().BeSameAs(enemy);
        combat.TryConsumeDelayedCounterGuard(first.Id.Value, [enemy.Id.Value]).Should().BeNull();
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
    }

    [Fact]
    public void AResolvedImmediateRiposteDoesNotArmSecondOpeningOrGrantResolve()
    {
        var (combat, porteur, first, _, enemy) = CounterGuardResolveFight(CounterGuardTalents.DelayedRiposte);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.TryInterceptCounterGuardHit(enemy, first, Skill("test.weapon", "Physical")).Should().NotBeNull();

        combat.CompleteCounterGuardInterception(riposted: true).Should().BeNull();

        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Physical", true)]
    [InlineData("Magic", false)]
    public void FrenzyCancelsOnlyPhysicalCounterGuardDamage(string category, bool cancelled)
    {
        var (combat, porteur, first, _, enemy) = CounterGuardResolveFight(CounterGuardTalents.Frenzy);
        combat.ApplyFrenzy(porteur);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();

        var reaction = combat.TryInterceptCounterGuardHit(enemy, first, Skill("test.strike", category));
        reaction.Should().NotBeNull();
        reaction!.DamageCancelled.Should().Be(cancelled);
    }

    [Theory]
    [InlineData("Physical", true)]
    [InlineData("Magic", false)]
    public void OnlyThePhysicalTaggedSweepCanBeInterceptedDespiteHavingMultipleTargets(string category, bool allowed)
    {
        var sweep = CombatantSkill.Create("test.sweep", "Balayage", "Damage", "SingleEnemy", "Damage",
            0, 0, 5, tags: [TacticalCombat.CounterGuardSweepTag], category: category,
            tacticalAreaShape: TacticalAreaShape.Cross, emotionalRegister: "Neutral");
        TacticalCombat.CanCounterGuardInterceptStrike(sweep, 3).Should().Be(allowed);
        TacticalCombat.CanCounterGuardInterceptStrike(Skill("test.zone", category, TacticalAreaShape.Cross), 1)
            .Should().BeFalse();
    }

    [Fact]
    public void ADefeatedPorteurLosesResolveAndCannotEarnAChargeFromTheFatalInterception()
    {
        var (combat, porteur, first, _, enemy) = CounterGuardResolveFight();
        combat.ArmCounterGuard(porteur.Id.Value);
        for (var turn = 0; turn < 4; turn++) combat.AdvanceToNextCombatant();
        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1.05m);

        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.TryInterceptCounterGuardHit(enemy, first, Skill("test.magic", "Magic")).Should().NotBeNull();
        porteur.ApplyVitalityDamage(porteur.CurrentVitality);
        combat.OnCombatantDefeated(porteur.Id.Value);
        combat.CompleteCounterGuardInterception(riposted: false).Should().BeNull();

        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
        porteur.StatusEffects.Should().NotContain(effect => effect.Key == TacticalCombat.CounterGuardResolveEffectKey);
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
    }

    private static (TacticalCombat Combat, Combatant Porteur, Combatant First, Combatant Second, Combatant Enemy)
        CounterGuardResolveFight(CounterGuardTalents talents = CounterGuardTalents.None)
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 30);
        var first = Ally("first", "Mina", "Support", 100, speed: 10);
        var second = Ally("second", "Élise", "Support", 100, speed: 8);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 20);
        var combat = Make([(porteur, SideBattleRank.Front), (first, SideBattleRank.Middle), (second, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], talents: talents);
        return (combat, porteur, first, second, enemy);
    }
}
