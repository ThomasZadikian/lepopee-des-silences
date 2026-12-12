using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void SecondOpeningTriggersThroughBothFightersGuardWithoutSpendingTheirAction()
    {
        var (combat, porteur, mina, _, archer, bruiser, arrow, claw, _) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        combat.AdvanceToNextCombatant();
        mina.GainGuard(250);
        porteur.GainGuard(250);
        var startingVitality = mina.CurrentVitality;

        var hit = resolver.Resolve(combat, bruiser, claw, [mina]);

        mina.CurrentVitality.Should().Be(startingVitality);
        hit.PrimaryImpacts.Should().ContainSingle(impact => impact.CombatantId == mina.Id.Value
            && impact.GuardAbsorbed > 0 && impact.VitalityDelta == 0);
        hit.FollowUpEvents.Should().ContainSingle(evt => evt.ActorId == porteur.Id.Value && evt.TargetId == bruiser.Id.Value);
        porteur.Guard.Should().Be(250);
        combat.ActiveCombatantId.Should().Be(bruiser.Id.Value);
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
    }

    [Theory]
    [InlineData(StatusEffectKind.Stun)]
    [InlineData(StatusEffectKind.Silence)]
    [InlineData(StatusEffectKind.StatModifier)]
    public void SecondOpeningRemainsReadyWhileThePorteurHasAnActionBlockingStatus(StatusEffectKind blockingKind)
    {
        var (combat, porteur, mina, _, archer, bruiser, arrow, claw, _) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        combat.AdvanceToNextCombatant();
        const string key = "test.reaction.blocked";
        porteur.ApplyStatusEffect(CombatStatusEffect.Create(key, "Bloqué", blockingKind,
            combat.StatusClockFor(porteur.Id.Value), durationTicks: CombatTime.TicksPerTurn,
            magnitude: blockingKind == StatusEffectKind.StatModifier ? -100 : 0,
            stat: blockingKind == StatusEffectKind.StatModifier ? CombatStat.Movement : CombatStat.None));

        resolver.Resolve(combat, bruiser, claw, [mina]).FollowUpEvents.Should().BeNull();
        combat.CounterGuardDelayedWindows.Should().ContainSingle();

        porteur.DispelOneStatusStack(effect => effect.Key == key).Should().BeTrue();
        resolver.Resolve(combat, bruiser, claw, [mina]).FollowUpEvents.Should().ContainSingle();
    }

    [Fact]
    public void SecondOpeningRetaliatesOnceOnADifferentAllyAgainstTheActualSourceAfterSave()
    {
        var (combat, porteur, mina, mane, archer, bruiser, arrow, claw, magic) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        var interception = resolver.Resolve(combat, archer, arrow, [mina]);
        interception.AllyRedirects.Should().ContainSingle().Which.DelayedRiposteTriggerRound.Should().Be(2);
        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.DelayedRiposteTargets.Should()
            .ContainSingle().Which.ProtectedId.Should().Be(porteur.Id.Value);
        interception.FollowUpEvents.Should().BeNull("ranged hit is intercepted but not countered");
        resolver.Resolve(combat, bruiser, claw, [mane]).FollowUpEvents.Should().BeNull("the window starts next activation");

        var saved = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        combat = TacticalCombatPersistenceMapper.ToDomain(saved, combat.EmotionalAffinityMatrix);
        mane = combat.Allies.Single(ally => ally.Id == mane.Id);
        archer = combat.Enemies.Single(enemy => enemy.Id == archer.Id);
        bruiser = combat.Enemies.Single(enemy => enemy.Id == bruiser.Id);
        combat.AdvanceToNextCombatant();
        combat.ActiveCombatantId.Should().Be(bruiser.Id.Value);
        combat.RoundNumber.Should().Be(1);

        resolver.Resolve(combat, bruiser, magic, [mane]).FollowUpEvents.Should().BeNull("magic does not consume the window");
        resolver.Resolve(combat, archer, arrow, [mane]).FollowUpEvents.Should().BeNull("ranged physical damage does not consume it");
        var hit = resolver.Resolve(combat, bruiser, claw, [mane]);

        hit.PrimaryImpacts.Should().ContainSingle().Which.CombatantId.Should().Be(mane.Id.Value);
        var reaction = hit.FollowUpEvents.Should().ContainSingle().Which;
        reaction.SkillName.Should().Be("Seconde ouverture");
        reaction.SkillKey.Should().Be("skill.porteur.counter-guard.delayed-riposte");
        reaction.ActorId.Should().Be(porteur.Id.Value);
        reaction.TargetId.Should().Be(bruiser.Id.Value);
        reaction.DelayedRiposteProtectedId.Should().Be(mane.Id.Value);
        reaction.Visual.Should().Be("riposte");
        var baseline = TestDirectDamage.Neutral(combat, combat.CounterGuardPorteur!, bruiser, reaction.SkillKey!, 10);
        reaction.Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(TestDirectDamage.Scale(baseline, .5));
        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.DelayedRiposteTargets.Should().BeNull();
        combat.CounterGuardDelayedWindows.Should().BeEmpty();
        resolver.Resolve(combat, bruiser, claw, [mane]).FollowUpEvents.Should().BeNull("the window has been spent");
    }

    [Fact]
    public void SecondOpeningEndsAtTheStartOfThePorteursTurnAndPublishesItsResolve()
    {
        var (combat, porteur, mina, _, archer, bruiser, arrow, claw, _) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        while (combat.ActiveCombatantId != porteur.Id.Value) combat.AdvanceToNextCombatant();

        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.DelayedRiposteTargets.Should().BeNull();
        TacticalImpactRecorder.BuildTickEvents(combat).Should().ContainSingle()
            .Which.SecondOpeningExpired.Should().BeTrue();
        combat.CounterGuardResolveMultiplier(porteur).Should().Be(1.05m);
        resolver.Resolve(combat, bruiser, claw, [mina]).FollowUpEvents.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SecondOpeningDoesNotRetaliateAgainstPeriodicDamage(bool guardAbsorbs)
    {
        var (combat, porteur, mina, _, archer, bruiser, arrow, _, _) = RowTwoFight();
        var resolver = new CombatSkillEffectResolver();
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        resolver.Resolve(combat, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();

        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.row2.poison", "Venin", StatusEffectKind.DamageOverTime,
            combat.StatusClockFor(mina.Id.Value), durationTicks: 4 * CombatTime.TicksPerTurn,
            magnitude: 20, tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: bruiser.Id.Value));
        if (guardAbsorbs)
            mina.GainGuard(250);
        while (combat.ActiveCombatantId != mina.Id.Value) combat.AdvanceToNextCombatant();

        var events = TacticalImpactRecorder.BuildTickEvents(combat);
        var evt = events.Should().ContainSingle().Which;
        evt.Kind.Should().Be("Tick");
        var tick = evt.Impacts.Should().ContainSingle().Which;
        tick.VitalityDelta.Should().Be(guardAbsorbs ? 0 : 20);
        tick.GuardAbsorbed.Should().Be(guardAbsorbs ? 20 : 0);
        combat.CounterGuardDelayedWindows.Should().ContainSingle();
    }

    private static (TacticalCombat Combat, Combatant Porteur, Combatant Mina, Combatant Mane, Combatant Archer,
        Combatant Bruiser, CombatantSkill Arrow, CombatantSkill Claw, CombatantSkill Magic) RowTwoFight()
    {
        var arrow = CombatantSkill.Create("test.row2.arrow", "Flèche", "Damage", "SingleEnemy", "Damage",
            0, 0, 24, tags: ["ranged"], category: "Physical", tacticalRange: 4, emotionalRegister: "Neutral");
        var claw = CombatantSkill.Create("test.row2.claw", "Griffe", "Damage", "SingleEnemy", "Damage",
            0, 0, 22, category: "Physical", tacticalRange: 1, emotionalRegister: "Neutral");
        var magic = CombatantSkill.Create("test.row2.magic", "Rayon", "Damage", "SingleEnemy", "Damage",
            0, 0, 22, category: "Magic", tacticalRange: 4, emotionalRegister: "Neutral");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500, speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var mina = Ally("test.mina", "Mina", "Support", 500, speed: 5);
        var mane = Ally("test.mane", "Mané", "Support", 500, speed: 3);
        var archer = Combatant.CreateEnemy("test.archer", "Archer", "Guard", 300, [arrow], speed: 15);
        var bruiser = Combatant.CreateEnemy("test.bruiser", "Bruiser", "Guard", 300, [claw, magic], speed: 10);
        archer.ApplyEquipmentCombatModifiers(100, 0, 0);
        bruiser.ApplyEquipmentCombatModifiers(100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle), (mane, SideBattleRank.Back)],
            [(archer, SideBattleRank.Front), (bruiser, SideBattleRank.Front)],
            talents: CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte);
        return (combat, porteur, mina, mane, archer, bruiser, arrow, claw, magic);
    }
}
