using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    private const string SecondRiposteModifierTestKey = "skill.porteur.counter-guard.second-riposte";
    private const string DelayedRiposteModifierTestKey = "skill.porteur.counter-guard.delayed-riposte";

    [Fact]
    public async Task DesignationChangesRealDamageBeforeGuardAndBoostsTheFirstRiposteInTheTurnResponse()
    {
        var original = TestGameEngineFactory.CreateRun();
        var strike = ModifierAttack("test.guard-modifier.sword", 100, "Physical", "melee");
        var porteur = ModifierTestPorteur();
        var mina = Ally("modifier-test.mina", "Mina", "Support", 700, speed: 5);
        var enemy = Combatant.CreateEnemy("modifier-test.enemy", "Sentinelle", "Guard", 900, [strike],
            defense: 5, speed: 15);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        porteur.GainGuard(27);
        Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], run: original,
            talents: CounterGuardTalents.Designation | CounterGuardTalents.DoubleRiposte);

        // Identical encounter, equipment, actor IDs and round, varying only the two talents.
        // Cloning through the save mapper avoids mistaking deterministic damage variance for a bonus.
        async Task<(Run Run, TacticalCombatResponse Response)> Replay(bool upgraded)
        {
            var entity = RunPersistenceMapper.ToEntity(original);
            if (!upgraded)
                entity.ActiveCombat!.TacticalUsedOnceSkillKeysCsv = null;
            var run = RunPersistenceMapper.ToDomain(entity);
            var resolver = new CombatSkillEffectResolver();
            var clock = Mock.Of<IClock>();
            var handler = new ArmCounterGuardCommandHandler(RepositoryWith(run),
                new TacticalEnemyTurnDriver(resolver, clock, []), Mock.Of<ICombatResolutionService>(),
                Mock.Of<IRewardOfferRepository>(), clock);
            var response = await handler.Handle(new(run.Id.Value, run.PlayerId, porteur.Id.Value,
                upgraded ? mina.Id.Value : null), default);
            return (run, response);
        }

        var normal = await Replay(false);
        var focused = await Replay(true);
        var normalHit = ModifierImpact(normal.Response.Events, strike.Key, porteur.Id.Value);
        var focusedHit = ModifierImpact(focused.Response.Events, strike.Key, porteur.Id.Value);
        normalHit.GuardAbsorbed.Should().Be(porteur.Guard);
        focusedHit.GuardAbsorbed.Should().Be(porteur.Guard);
        ModifierTotal(normalHit).Should().BeGreaterThan(50);
        ModifierTotal(focusedHit).Should().Be(ScaleModifierForTest(ModifierTotal(normalHit), .95m));
        focusedHit.VitalityDelta.Should().BeLessThan(normalHit.VitalityDelta);
        focused.Run.RequireActiveTacticalCombat().CounterGuardPorteur!.CurrentVitality
            .Should().Be(porteur.CurrentVitality - focusedHit.VitalityDelta);
        focused.Response.Combat.Allies.Single(unit => unit.Combatant.Id == mina.Id.Value).Combatant.CurrentVitality
            .Should().Be(mina.CurrentVitality, "the attack was actually intercepted");

        var normalRiposte = ModifierImpact(normal.Response.Events, TacticalCombat.CounterGuardRiposteKey, enemy.Id.Value);
        var focusedRiposte = ModifierImpact(focused.Response.Events, TacticalCombat.CounterGuardRiposteKey, enemy.Id.Value);
        ModifierTotal(normalRiposte).Should().BeGreaterThan(50);
        ModifierTotal(focusedRiposte).Should().Be(ScaleModifierForTest(ModifierTotal(normalRiposte), 1.05m));
        ModifierTotal(focusedRiposte).Should().BeGreaterThan(ModifierTotal(normalRiposte));

        // The extra hit has its own skill key and thus its own deterministic damage roll.
        // Compare that key to the same attack resolved at full power, not to the first counter.
        var normalCombat = normal.Run.RequireActiveTacticalCombat();
        var ordinarySecond = ResolveOrdinaryRiposteForModifierTest(normalCombat, enemy.Id.Value,
            SecondRiposteModifierTestKey);
        var focusedSecond = ModifierImpact(focused.Response.Events, SecondRiposteModifierTestKey, enemy.Id.Value);
        ModifierTotal(focusedSecond).Should().Be(ScaleModifierForTest(ordinarySecond, .25m));
        focused.Response.Events.Select(evt => evt.SkillKey).Should().ContainInOrder(
            TacticalCombat.CounterGuardSkillKey, strike.Key, TacticalCombat.CounterGuardRiposteKey, SecondRiposteModifierTestKey);
        focused.Run.RequireActiveTacticalCombat().Enemies.Single().CurrentVitality.Should()
            .Be(enemy.CurrentVitality - focusedRiposte.VitalityDelta - focusedSecond.VitalityDelta);
    }

    [Fact]
    public void DelayedDoubleRiposteKeepsItsOwnHalfPowerAndAddsAQuarterPowerHit()
    {
        var ranged = ModifierAttack("test.guard-modifier.arrow", 80, "Physical", "ranged");
        var magic = ModifierAttack("test.guard-modifier.magic", 40, "Magic", "ranged");
        var porteur = ModifierTestPorteur();
        var mina = Ally("modifier-test.mina", "Mina", "Support", 700, speed: 5);
        var archer = Combatant.CreateEnemy("modifier-test.archer", "Archer", "Guard", 900, [ranged], speed: 15);
        var mage = Combatant.CreateEnemy("modifier-test.mage", "Mage", "Guard", 900, [magic],
            defense: 5, speed: 10);
        archer.ApplyEquipmentCombatModifiers(100, 0, 0);
        mage.ApplyEquipmentCombatModifiers(100, 0, 0);
        var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
            [(archer, SideBattleRank.Front), (mage, SideBattleRank.Front)],
            talents: CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.DoubleRiposte);

        var resolver = new CombatSkillEffectResolver();
        fight.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        fight.AdvanceToNextCombatant();
        var intercepted = resolver.Resolve(fight, archer, ranged, [mina]);
        intercepted.AllyRedirects.Should().ContainSingle();
        intercepted.FollowUpEvents.Should().BeNull("a physical ranged attack never has an immediate counter");
        fight.AdvanceToNextCombatant();

        // Establish each skill's independent baseline without damaging the original encounter.
        var ordinaryDelayed = ResolveOrdinaryRiposteForModifierTest(fight, mage.Id.Value, DelayedRiposteModifierTestKey);
        var ordinarySecond = ResolveOrdinaryRiposteForModifierTest(fight, mage.Id.Value, SecondRiposteModifierTestKey);
        var result = resolver.Resolve(fight, mage, magic, [mina]);
        result.PrimaryImpacts.Should().ContainSingle().Which.VitalityDelta.Should().BeGreaterThan(0);
        result.FollowUpEvents!.Select(evt => evt.SkillKey).Should()
            .Equal(DelayedRiposteModifierTestKey, SecondRiposteModifierTestKey);
        var delayed = ModifierImpact(result.FollowUpEvents!, DelayedRiposteModifierTestKey, mage.Id.Value);
        var second = ModifierImpact(result.FollowUpEvents!, SecondRiposteModifierTestKey, mage.Id.Value);
        ModifierTotal(delayed).Should().Be(ScaleModifierForTest(ordinaryDelayed, .50m));
        ModifierTotal(second).Should().Be(ScaleModifierForTest(ordinarySecond, .25m));
        mage.CurrentVitality.Should().Be(900 - delayed.VitalityDelta - second.VitalityDelta);
        resolver.Resolve(fight, mage, magic, [mina]).FollowUpEvents.Should().BeNull("the window is spent");
    }

    private static Combatant ModifierTestPorteur()
    {
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur", CombatantSide.Player,
            "Protagonist", 700, 700, 0, 0, 0, 0, [], attackPower: 50, speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        return porteur;
    }

    private static CombatantSkill ModifierAttack(string key, int power, string category, string tag) =>
        CombatantSkill.Create(key, key, "Damage", "SingleEnemy", "Damage", 0, 0, power,
            tags: [tag], category: category, tacticalRange: tag == "ranged" ? 4 : 1, emotionalRegister: "Neutral");

    private static int ResolveOrdinaryRiposteForModifierTest(TacticalCombat before, Guid enemyId, string skillKey)
    {
        var copy = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(before, before.RunId.Value), before.EmotionalAffinityMatrix);
        var enemy = copy.Enemies.Single(unit => unit.Id.Value == enemyId);
        var hp = enemy.CurrentVitality;
        new CombatSkillEffectResolver().Resolve(copy, copy.CounterGuardPorteur!, ModifierAttack(skillKey, 10, "Physical", "melee"), [enemy]);
        return hp - enemy.CurrentVitality;
    }

    private static TacticalImpactDto ModifierImpact(IEnumerable<TacticalCombatEventDto> events, string key, Guid target) =>
        events.Single(evt => evt.SkillKey == key).Impacts.Single(impact => impact.CombatantId == target);

    private static int ModifierTotal(TacticalImpactDto impact) => impact.VitalityDelta + impact.GuardAbsorbed;

    private static int ScaleModifierForTest(int amount, decimal multiplier) =>
        (int)Math.Round(amount * multiplier, MidpointRounding.AwayFromZero);
}
