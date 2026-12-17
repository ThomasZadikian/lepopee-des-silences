using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData("Physical", TacticalAreaShape.Single, true)]
    [InlineData("Physical", TacticalAreaShape.Cross, true)]
    [InlineData("Magic", TacticalAreaShape.Single, false)]
    public void SharedProtectionSplitsOnlyDirectPhysicalDamageAndDoesNotStackRearReduction(
        string category, TacticalAreaShape shape, bool split)
    {
        var attack = CombatantSkill.Create("test.row3.attack", "Attack", "Damage", "SingleEnemy", "Damage",
            0, 0, 120, tags: ["ranged"], category: category, tacticalRange: 4, tacticalAreaShape: shape,
            emotionalRegister: "Neutral");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500);
        var mina = Ally("test.mina", "Mina", "Support", 500);
        var other = Ally("test.same-rank", "Other", "Support", 500);
        var enemy = Combatant.CreateEnemy("test.enemy", "Enemy", "Guard", 300, [attack]);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var flags = CounterGuardTalents.RearProtection | CounterGuardTalents.SharedProtection;
        var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Back), (other, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)], talents: flags);
        var record = TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value);
        TacticalCombatPersistenceMapper.ToDomain(record, fight.EmotionalAffinityMatrix)
            .CounterGuardUpgrades.Should().Be(flags);
        record.TacticalUsedOnceSkillKeysCsv = null;
        var baseline = TacticalCombatPersistenceMapper.ToDomain(record, fight.EmotionalAffinityMatrix);
        var unprotected = baseline.Allies.Single(ally => ally.Id == mina.Id);
        var baselineEnemy = baseline.Enemies.Single();
        var resolver = new CombatSkillEffectResolver();
        resolver.Resolve(baseline, baselineEnemy, baselineEnemy.Skills.Single(), [unprotected]);
        var normal = 500 - unprotected.CurrentVitality;
        normal.Should().BeGreaterThan(30);

        var snapshot = TacticalCombatRuntimeDto.FromDomain(fight);
        snapshot.Allies.Where(ally => ally.IsRearProtected).Select(ally => ally.Combatant.Id)
            .Should().Equal(mina.Id.Value);
        snapshot.Enemies.Should().OnlyContain(unit => !unit.IsRearProtected);

        porteur.GainGuard(4);
        var units = fight.Allies.Concat(fight.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(units, includeStateEffects: true, combat: fight);
        var result = resolver.Resolve(fight, enemy, attack, [mina]);
        static int Portion(int value, decimal fraction) => (int)Math.Round(value * fraction, MidpointRounding.AwayFromZero);
        (500 - mina.CurrentVitality).Should().Be(Portion(normal, split ? .75m : .9m));
        if (split)
        {
            porteur.Guard.Should().Be(0);
            (porteur.MaxVitality - porteur.CurrentVitality).Should().Be(Portion(normal, .15m) - 4);
            result.LogEntries.Should().Contain(entry => entry.Type == "SharedProtection");
            TacticalImpactRecorder.Diff(before, units, result.LogEntries, fight)
                .Single(impact => impact.CombatantId == porteur.Id.Value)
                .SharedProtectionFor.Should().Equal(mina.Id.Value);
            result.AllyRedirects.Should().BeNull("both damage recipients are still recorded separately");
        }
        else
        {
            porteur.CurrentVitality.Should().Be(porteur.MaxVitality);
            porteur.Guard.Should().Be(4);
        }
        porteur.ApplyVitalityDamage(porteur.CurrentVitality);
        TacticalCombatRuntimeDto.FromDomain(fight).Allies.Should().OnlyContain(unit => !unit.IsRearProtected);
    }

    [Fact]
    public void DoubleRipostePublishesTwoSeparateAttacksButDoesNotHitADeadTarget()
    {
        foreach (var vitality in new[] { 300, 1 })
        {
            var melee = CombatantSkill.Create("test.row3.sword", "Sword", "Damage", "SingleEnemy", "Damage",
                0, 0, 15, tags: ["melee"], category: "Physical", emotionalRegister: "Neutral");
            var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500, speed: 20);
            var mina = Ally("test.mina", "Mina", "Support", 500);
            var enemy = Combatant.CreateEnemy("test.enemy", "Enemy", "Guard", vitality, [melee], speed: 15);
            porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
            enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
            var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
                [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.DoubleRiposte);
            fight.ArmCounterGuard(porteur.Id.Value);
            fight.AdvanceToNextCombatant();
            var events = new CombatSkillEffectResolver().Resolve(fight, enemy, melee, [mina]).FollowUpEvents!;
            if (vitality == 1)
            {
                events.Should().ContainSingle();
                enemy.IsDefeated.Should().BeTrue();
                continue;
            }

            events.Select(evt => evt.SkillKey).Should()
                .Equal(TacticalCombat.CounterGuardRiposteKey, "skill.porteur.counter-guard.second-riposte");
            events.Should().OnlyContain(evt => evt.Visual == "riposte" && evt.TargetId == enemy.Id.Value);
            var normalSecondHit = TestDirectDamage.Neutral(fight, porteur, enemy,
                "skill.porteur.counter-guard.second-riposte", 10);
            events[1].Impacts.Should().ContainSingle().Which.VitalityDelta
                .Should().Be(TestDirectDamage.Scale(normalSecondHit, .25));
        }
    }
}
