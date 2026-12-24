using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void GuardResolvePersistsAndBoostsOnlyTheFirstSuccessfulBasicAttack()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("mina", "Mina", "Support", 700, speed: 5);
        var target = Combatant.CreateEnemy("e", "Cible", "Guard", 900, startingGuard: 200, speed: 10);
        var fight = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(target, SideBattleRank.Front)]);
        StockGuardResolve(fight, porteur, 2);
        fight = Reload(fight);
        porteur = fight.CounterGuardPorteur!;
        target = fight.Enemies.Single();
        var shown = TacticalCombatRuntimeDto.FromDomain(fight).Allies.Single(unit => unit.Combatant.Id == porteur.Id.Value);
        var status = shown.Combatant.StatusEffects!.Single(effect => effect.Key == TacticalCombat.CounterGuardResolveEffectKey);
        status.Modifiers.Should().ContainSingle().Which.Value.Should().Be(10);
        var unboosted = TacticalBasicAttack.DamageAgainst(porteur,target);
        var boosted = ScaleModifierForTest(unboosted, 1.10m);
        var resolver = new CombatSkillEffectResolver();
        var attack = TacticalBasicAttack.For(porteur);
        shown.BasicAttack!.TargetPreviews!.Single().GuardAbsorbed.Should().Be(boosted);

        var missed = ModifierAttack("test.guard-resolve.miss", 40, "Physical", "melee");
        porteur.ApplyEquipmentCombatModifiers(-100, 0, 0);
        resolver.Resolve(fight, porteur, missed, [target]).LogEntries.Should().Contain(log => log.Type == "AttackMissed");
        fight.CounterGuardResolveMultiplier(porteur).Should().Be(1.10m);

        resolver.Resolve(fight, porteur, attack, [target]);
        target.Guard.Should().Be(200 - boosted);
        fight.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
        resolver.Resolve(fight, porteur, attack, [target]);
        target.Guard.Should().Be(200 - boosted - unboosted);
    }

    [Fact]
    public void GuardResolveDoesNotSpendOnImmuneDamageOrHealing()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("mina", "Mina", "Support", 700, speed: 5);
        var target = Combatant.CreateEnemy("e", "Cible", "Guard", 900, speed: 10,
            naturalEmotionalType: EmotionalType.Effroi);
        var fight = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(target, SideBattleRank.Front)]);
        StockGuardResolve(fight, porteur, 1);
        var immune = CombatantSkill.Create("test.guard-resolve.immune", "Silence", "Damage", "SingleEnemy", "Damage",
            0, 0, 20, category: "Magic", emotionalRegister: "Silence");
        var heal = CombatantSkill.Create("test.guard-resolve.heal", "Soin", "Heal", "SingleAlly", "Heal",
            0, 0, 20, category: "Magic", emotionalRegister: "Neutral");
        ally.ApplyVitalityDamage(50);
        var resolver = new CombatSkillEffectResolver();
        resolver.Resolve(fight, porteur, heal, [ally]);
        ally.CurrentVitality.Should().BeGreaterThan(650);
        resolver.Resolve(fight, porteur, immune, [target]).LogEntries.Should().Contain(entry => entry.Type == "ImmuneHit");
        fight.CounterGuardResolveMultiplier(porteur).Should().Be(1.05m);
    }

    [Fact]
    public void GuardResolveBoostsOneFlurryImpactAndNoMore()
    {
        var porteur = MakeFlurryPorteur();
        var ally = Ally("mina", "Mina", "Support", 700, speed: 5);
        var target = Combatant.CreateEnemy("e", "Cible", "Guard", 900, speed: 10);
        var fight = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(target, SideBattleRank.Front)], talents: CounterGuardTalents.Flurry);
        StockGuardResolve(fight, porteur, 2);
        var baseline = Reload(fight);
        baseline.ConsumeCounterGuardResolve(baseline.CounterGuardPorteur!);
        var flurry = porteur.Skills.Single(skill => skill.Key == TacticalCombat.FlurrySkillKey);
        var resolver = new CombatSkillEffectResolver();
        int[] Hits(TacticalCombat battle) => resolver.Resolve(battle, battle.CounterGuardPorteur!, flurry, [battle.Enemies.Single()])
            .PrimaryEvents!.Select(hit => hit.Impacts.Single(impact => impact.CombatantId == target.Id.Value).VitalityDelta).ToArray();
        var expected = Hits(baseline);
        expected[0] = ScaleModifierForTest(expected[0], 1.10m);
        Hits(fight).Should().Equal(expected);
        fight.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
    }

    [Fact]
    public void GuardResolveBoostsRiposteButNotItsSecondHitOrASecondInterception()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("mina", "Mina", "Support", 700, speed: 5);
        var other = Ally("mane", "Mané", "Support", 700, speed: 4);
        var strike = ModifierAttack("test.guard-resolve.enemy", 40, "Physical", "melee");
        var target = Combatant.CreateEnemy("e", "Cible", "Guard", 900, [strike], speed: 10);
        target.ApplyEquipmentCombatModifiers(100, 0, 0);
        var fight = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle), (other, SideBattleRank.Middle)],
            [(target, SideBattleRank.Front)], talents: CounterGuardTalents.DoubleRiposte);
        StockGuardResolve(fight, porteur, 4);
        var baseline = Reload(fight);
        baseline.ConsumeCounterGuardResolve(baseline.CounterGuardPorteur!);
        var resolver = new CombatSkillEffectResolver();
        int[] Counters(TacticalCombat battle)
        {
            battle.ArmCounterGuard(battle.CounterGuardPorteur!.Id.Value);
            battle.AdvanceToNextCombatant();
            return resolver.Resolve(battle, battle.Enemies.Single(), strike, [battle.Allies.Single(unit => unit.Id == ally.Id)])
                .FollowUpEvents!.Select(evt => evt.Impacts.Single(i => i.CombatantId == target.Id.Value).VitalityDelta).ToArray();
        }
        var expected = Counters(baseline);
        expected[0] = ScaleModifierForTest(expected[0], 1.20m);
        Counters(fight).Should().Equal(expected);
        fight.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
        resolver.Resolve(fight, target, strike, [other]).AllyRedirects.Should().BeNull();
        other.CurrentVitality.Should().BeLessThan(other.MaxVitality);
    }

    private static void StockGuardResolve(TacticalCombat fight, Combatant porteur, int charges)
    {
        for (var i = 0; i < charges; i++)
        {
            fight.ArmCounterGuard(porteur.Id.Value);
            NextPorteurActivation(fight, porteur);
        }
    }
}
