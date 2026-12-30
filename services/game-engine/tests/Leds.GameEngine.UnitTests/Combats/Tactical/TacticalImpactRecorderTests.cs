using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;
using FluentAssertions;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

/// <summary>
/// A hit fully absorbed by Guard left CurrentVitality untouched, so the plain before/after
/// vitality diff produced no impact at all — no floating number, no sign anything happened.
/// Regression coverage for surfacing Guard's own ledger alongside vitality.
/// </summary>
public sealed class TacticalImpactRecorderTests
{
    private static Domain.Combats.Tactical.TacticalCombat CreateCombat(
        Combatant ally, Combatant enemy) =>
        TestTacticalCombatHelper.Create(
            RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);

    [Theory]
    [InlineData(.9599, 0, 1, HitOutcome.Landed)]
    [InlineData(.96, 0, 1, HitOutcome.Dodged)]
    [InlineData(.97, 0, 1, HitOutcome.Missed)]
    [InlineData(.87, -10, 0, HitOutcome.Missed)]
    [InlineData(.86, -10, 0, HitOutcome.Landed)]
    [InlineData(.999, 13, 10, HitOutcome.Landed)]
    [InlineData(.0, -100, 0, HitOutcome.Missed)]
    public void PrecisionIsCheckedBeforeEvasion(double roll, int precision, int evasion, HitOutcome outcome)
    {
        HitChanceCalibration.Resolve(roll, precision, evasion).Should().Be(outcome);
    }

    [Theory]
    [InlineData(0, .93, .95, "DamageApplied")]
    [InlineData(0, .98, .99, "AttackMissed")]
    [InlineData(20, .84, .89, "AttackDodged")]
    [InlineData(20, .98, .99, "AttackMissed")]
    public void DamagingSkillsReportWhetherTheCasterMissedOrTheTargetDodged(
        int evasion, double minimum, double maximum, string expectedLog)
    {
        var ally = Combatant.CreateAlly("player.1", "Ariane", "Guard", 40);
        var enemy = Combatant.CreateEnemy("enemy.1", "Brute", "Bruiser", 100);
        if (evasion > 0)
            enemy.ApplyStatusEffect(CombatStatusEffect.Create("test:evasion", "Esquive", StatusEffectKind.StatModifier,
                0, 0, magnitude: evasion, stat: CombatStat.Evasion, isPermanent: true));
        var combat = CreateCombat(ally, enemy);
        var key = Enumerable.Range(1, 2000).Select(index => $"test.precision.{index}").First(candidate =>
        {
            var seed = string.Join('|', "hit", combat.Id.Value.ToString("N"), combat.TurnNumber.ToString(),
                ally.Id.Value.ToString("N"), enemy.Id.Value.ToString("N"), candidate);
            var roll = DeterministicCombatRoll.UnitInterval(seed);
            return roll >= minimum && roll < maximum;
        });
        var skill = CombatantSkill.Create(key, "Frappe d’essai", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: 10, emotionalRegister: "Neutral");
        var before = TacticalImpactRecorder.Capture([enemy]);
        var logs = new CombatSkillEffectResolver().Resolve(combat, ally, skill, [enemy]).LogEntries;

        logs.Should().Contain(entry => entry.Type == expectedLog);
        var impact = TacticalImpactRecorder.Diff(before, [enemy], logs).Should().ContainSingle().Which;
        impact.Missed.Should().Be(expectedLog == "AttackMissed");
        impact.Dodged.Should().Be(expectedLog == "AttackDodged");
        if (expectedLog != "DamageApplied")
            impact.VitalityDelta.Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DazzledAttackUsesTheOrdinaryResolverAndLogsARealMiss(bool basic)
    {
        foreach(var _ in Enumerable.Range(0,200))
        {
            var ally=Combatant.Create(CombatantId.New(),"player.1","Ariane",CombatantSide.Player,"Guard",100,100,0,0,0,0,attackPower:20,speed:10);
            var enemy=Combatant.CreateEnemy("enemy.1","Brute","Bruiser",200);
            var combat=CreateCombat(ally,enemy);
            var skill=basic?Leds.GameEngine.Domain.Combats.Tactical.TacticalBasicAttack.Descriptor:
                CombatantSkill.Create("test.dazzled.attack","Frappe","Damage","SingleEnemy","Damage",0,0,10,emotionalRegister:"Neutral");
            var seed=string.Join('|',"hit",combat.Id.Value.ToString("N"),combat.TurnNumber.ToString(),
                ally.Id.Value.ToString("N"),enemy.Id.Value.ToString("N"),skill.Key);
            var roll=DeterministicCombatRoll.UnitInterval(seed);
            if(roll<.86||roll>=.95)continue;
            var resolver=new CombatSkillEffectResolver();
            resolver.Resolve(combat,ally,skill,[enemy]).LogEntries.Should().Contain(e=>e.Type=="DamageApplied");
            LuminescentMushroom.Apply(combat,enemy,ally,LuminescentMushroom.Create());
            var hp=enemy.CurrentVitality;
            resolver.Resolve(combat,ally,skill,[enemy]).LogEntries.Should().Contain(e=>e.Type=="AttackMissed");
            enemy.CurrentVitality.Should().Be(hp);
            return;
        }
        throw new InvalidOperationException("No deterministic roll in the proof range.");
    }

    [Fact]
    public void Diff_ShouldReportGuardAbsorbed_WhenAHitIsFullyAbsorbed()
    {
        var ally = Combatant.CreateAlly("player.1", "Ariane", "Guard", 40, baseGuard: 20);
        var enemy = Combatant.CreateEnemy("enemy.1", "Brute", "Bruiser", 30);
        var combat = CreateCombat(ally, enemy);

        var before = TacticalImpactRecorder.Capture([ally]);
        ally.ApplyDamage(8); // fully absorbed: 8 <= 20 of guard, vitality untouched

        var impacts = TacticalImpactRecorder.Diff(before, [ally]);

        var impact = impacts.Should().ContainSingle().Which;
        impact.VitalityDelta.Should().Be(0);
        impact.GuardAbsorbed.Should().Be(8);
        impact.Missed.Should().BeFalse();
    }

    [Fact]
    public void Diff_ShouldReportBothVitalityLossAndGuardAbsorbed_WhenAHitSpillsOverGuard()
    {
        var ally = Combatant.CreateAlly("player.1", "Ariane", "Guard", 40, baseGuard: 5);
        var enemy = Combatant.CreateEnemy("enemy.1", "Brute", "Bruiser", 30);
        var combat = CreateCombat(ally, enemy);

        var before = TacticalImpactRecorder.Capture([ally]);
        ally.ApplyDamage(12); // 5 absorbed by guard, 7 spills onto vitality

        var impacts = TacticalImpactRecorder.Diff(before, [ally]);

        var impact = impacts.Should().ContainSingle().Which;
        impact.VitalityDelta.Should().Be(7);
        impact.GuardAbsorbed.Should().Be(5);
    }

    [Fact]
    public void Diff_ShouldReportNoGuardAbsorbed_WhenTheTargetHasNoGuard()
    {
        var ally = Combatant.CreateAlly("player.1", "Ariane", "Guard", 40);
        var enemy = Combatant.CreateEnemy("enemy.1", "Brute", "Bruiser", 30);
        var combat = CreateCombat(ally, enemy);

        var before = TacticalImpactRecorder.Capture([ally]);
        ally.ApplyDamage(10);

        var impacts = TacticalImpactRecorder.Diff(before, [ally]);

        var impact = impacts.Should().ContainSingle().Which;
        impact.VitalityDelta.Should().Be(10);
        impact.GuardAbsorbed.Should().Be(0);
    }

    [Fact]
    public void Diff_ShouldProduceNoImpact_WhenNothingChangedAtAll()
    {
        var ally = Combatant.CreateAlly("player.1", "Ariane", "Guard", 40);
        var enemy = Combatant.CreateEnemy("enemy.1", "Brute", "Bruiser", 30);
        var combat = CreateCombat(ally, enemy);

        var before = TacticalImpactRecorder.Capture([ally]);

        var impacts = TacticalImpactRecorder.Diff(before, [ally]);

        impacts.Should().BeEmpty();
    }
}
