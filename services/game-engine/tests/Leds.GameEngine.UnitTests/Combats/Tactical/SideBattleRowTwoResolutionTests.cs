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
        mina.GainGuard(250);
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().BeNull("no HP lost through guard");

        // Spend the remaining guard without going through a second attacker.
        if (mina.Guard > 0) mina.ApplyDamage(mina.Guard);
        var hit = resolver.Resolve(combat, mage, magic, [mina]);
        hit.PrimaryImpacts.Should().ContainSingle().Which.CombatantId.Should().Be(mina.Id.Value);
        var reaction = hit.FollowUpEvents.Should().ContainSingle().Which;
        reaction.SkillKey.Should().Be("skill.porteur.counter-guard.delayed-riposte");
        reaction.ActorId.Should().Be(porteur.Id.Value);
        reaction.TargetId.Should().Be(mage.Id.Value);
        reaction.Visual.Should().Be("riposte");
        reaction.Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(6,
            "a 12-damage ordinary riposte against zero defense becomes half");
        resolver.Resolve(combat, mage, magic, [mina]).FollowUpEvents.Should().BeNull("the window is spent");
    }

    [Fact]
    public void DelayedCounterGuardPublishesThePeriodicHitThenTheRiposte()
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
        while (combat.ActiveCombatantId != mina.Id.Value) combat.AdvanceToNextCombatant();

        var events = TacticalImpactRecorder.BuildTickEvents(combat);
        events.Select(evt => evt.Kind).Should().Equal("Tick", "Skill");
        events[0].Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(20);
        events[1].SkillName.Should().Be("Riposte différée");
        events[1].TargetId.Should().Be(mage.Id.Value);
        events[1].Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(6);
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
