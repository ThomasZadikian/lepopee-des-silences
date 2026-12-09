using Leds.GameEngine.UnitTests.Common.Factories;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void DelayedCounterGuardTriggersThroughBothFightersGuardWithoutSpendingTheirAction()
    {
        var (combat, porteur, mina, archer, mage, arrow, magic) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        combat.AdvanceToNextCombatant();
        mina.GainGuard(250);
        porteur.GainGuard(250);
        var startingVitality = mina.CurrentVitality;
        var hit = resolver.Resolve(combat, mage, magic, [mina]);

        mina.CurrentVitality.Should().Be(startingVitality);
        hit.PrimaryImpacts.Should().ContainSingle(impact => impact.CombatantId == mina.Id.Value
            && impact.GuardAbsorbed > 0 && impact.VitalityDelta == 0);
        hit.FollowUpEvents.Should().ContainSingle(evt => evt.ActorId == porteur.Id.Value && evt.TargetId == mage.Id.Value);
        porteur.Guard.Should().Be(250);
        combat.ActiveCombatantId.Should().Be(mage.Id.Value);
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
    }

    [Theory]
    [InlineData(StatusEffectKind.Stun)]
    [InlineData(StatusEffectKind.Silence)]
    [InlineData(StatusEffectKind.StatModifier)]
    public void DelayedCounterGuardWaitsIfPorteurHasAnActionBlockingStatus(StatusEffectKind blockingKind)
    {
        var (combat, porteur, mina, archer, mage, arrow, magic) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        combat.AdvanceToNextCombatant();
        const string key = "test.reaction.blocked";
        porteur.ApplyStatusEffect(CombatStatusEffect.Create(key, "Bloqué", blockingKind,
            combat.StatusClockFor(porteur.Id.Value), durationTicks: CombatTime.TicksPerTurn,
            magnitude: blockingKind == StatusEffectKind.StatModifier ? -100 : 0,
            stat: blockingKind == StatusEffectKind.StatModifier ? CombatStat.Movement : CombatStat.None));
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().BeNull();
        combat.CounterGuardDelayedWindows.Should().ContainSingle();

        porteur.TickStatusEffects(combat.StatusClockFor(porteur.Id.Value) + CombatTime.TicksPerTurn);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().ContainSingle();
    }

    [Fact]
    public void DelayedCounterGuardTriggersOnTheNextEnemyActivationBeforeTheRoundChanges()
    {
        var (combat, porteur, mina, archer, mage, arrow, magic) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        combat.AdvanceToNextCombatant();
        var interception = resolver.Resolve(combat, archer, arrow, [mina]);
        interception.AllyRedirects.Should().ContainSingle().Which.DelayedRiposteTriggerRound.Should().Be(2);
        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.DelayedRiposteTargets.Should()
            .ContainSingle().Which.ProtectedId.Should().Be(mina.Id.Value);
        interception.FollowUpEvents.Should().BeNull("ranged hit is intercepted but not countered");

        // Poursuivre un vrai tour d'ennemi : l'initiative n'a pas encore bouclé.
        combat.AdvanceToNextCombatant();
        combat.ActiveCombatantId.Should().Be(mage.Id.Value);
        combat.RoundNumber.Should().Be(1);
        var hit = resolver.Resolve(combat, mage, magic, [mina]);
        var reaction = hit.FollowUpEvents.Should().ContainSingle().Which;
        reaction.SkillName.Should().Be("Riposte différée");
        reaction.ActorId.Should().Be(porteur.Id.Value);
        reaction.TargetId.Should().Be(mage.Id.Value);
        reaction.DelayedRiposteProtectedId.Should().Be(mina.Id.Value);
        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.DelayedRiposteTargets.Should().BeNull();
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
    }

    [Fact]
    public void DelayedCounterGuardDoesNotPersistBeyondTheEndOfTheFollowingRound()
    {
        var (combat, porteur, mina, archer, mage, arrow, magic) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        while (combat.RoundNumber < 3) combat.AdvanceToNextCombatant();

        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.DelayedRiposteTargets.Should().BeNull();
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().BeNull();
    }

    [Fact]
    public void DelayedCounterGuardOnlyRetaliatesOnceOnTheNextRoundAndAgainstTheActualSource()
    {
        var (combat, porteur, mina, archer, mage, arrow, magic) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().BeNull("same activation as the intercepted hit");

        while (combat.RoundNumber == 1) combat.AdvanceToNextCombatant();
        var saved = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        combat = TacticalCombatPersistenceMapper.ToDomain(saved, combat.EmotionalAffinityMatrix);
        mina = combat.Allies.Single(ally => ally.Id == mina.Id);
        mage = combat.Enemies.Single(enemy => enemy.Id == mage.Id);
        var hit = resolver.Resolve(combat, mage, magic, [mina]);
        hit.PrimaryImpacts.Should().ContainSingle().Which.CombatantId.Should().Be(mina.Id.Value);
        var reaction = hit.FollowUpEvents.Should().ContainSingle().Which;
        reaction.SkillKey.Should().Be("skill.porteur.counter-guard.delayed-riposte");
        reaction.ActorId.Should().Be(porteur.Id.Value);
        reaction.TargetId.Should().Be(mage.Id.Value);
        reaction.Visual.Should().Be("riposte");
        var baseline = TestDirectDamage.Neutral(combat,
            combat.Allies.Single(ally => ally.Id == porteur.Id), mage, reaction.SkillKey!, 10);
        reaction.Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(TestDirectDamage.Scale(baseline, .5),
            "the delayed hit is half of a normal hit using the same stat curve and roll");
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().BeNull("the window is spent");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DelayedCounterGuardPublishesThePeriodicHitThenTheRiposte(bool guardAbsorbs)
    {
        var (combat, porteur, mina, archer, mage, arrow, _) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();

        while (combat.RoundNumber == 1) combat.AdvanceToNextCombatant();
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.row2.poison", "Venin", StatusEffectKind.DamageOverTime,
            combat.StatusClockFor(mina.Id.Value), durationTicks: 4 * CombatTime.TicksPerTurn,
            magnitude: 20, tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: mage.Id.Value));
        if (guardAbsorbs)
            mina.GainGuard(250);
        while (combat.ActiveCombatantId != mina.Id.Value) combat.AdvanceToNextCombatant();

        var events = TacticalImpactRecorder.BuildTickEvents(combat);
        events.Select(evt => evt.Kind).Should().Equal("Tick", "Skill");
        var tick = events[0].Impacts.Should().ContainSingle().Which;
        tick.VitalityDelta.Should().Be(guardAbsorbs ? 0 : 20);
        tick.GuardAbsorbed.Should().Be(guardAbsorbs ? 20 : 0);
        events[1].SkillName.Should().Be("Riposte différée");
        events[1].TargetId.Should().Be(mage.Id.Value);
        var baseline = TestDirectDamage.Neutral(combat, porteur, mage, events[1].SkillKey!, 10);
        events[1].Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(TestDirectDamage.Scale(baseline, .5));
    }

    private static (TacticalCombat Combat, Combatant Porteur, Combatant Mina, Combatant Archer, Combatant Mage,
        CombatantSkill Arrow, CombatantSkill Magic) RowTwoFight()
    {
        var arrow = CombatantSkill.Create("test.row2.arrow", "Flèche", "Damage", "SingleEnemy", "Damage",
            0, 0, 24, tags: ["ranged"], category: "Physical", tacticalRange: 4, emotionalRegister: "Neutral");
        var magic = CombatantSkill.Create("test.row2.magic", "Rayon", "Damage", "SingleEnemy", "Damage",
            0, 0, 22, category: "Magic", tacticalRange: 4, emotionalRegister: "Neutral");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500, speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var mina = Ally("test.mina", "Mina", "Support", 500, speed: 5);
        var archer = Combatant.CreateEnemy("test.archer", "Archer", "Guard", 300, [arrow], speed: 15);
        var mage = Combatant.CreateEnemy("test.mage", "Mage", "Guard", 300, [magic], speed: 10);
        archer.ApplyEquipmentCombatModifiers(100, 0, 0);
        mage.ApplyEquipmentCombatModifiers(100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
            [(archer, SideBattleRank.Front), (mage, SideBattleRank.Front)],
            talents: CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte);
        return (combat, porteur, mina, archer, mage, arrow, magic);
    }
}
