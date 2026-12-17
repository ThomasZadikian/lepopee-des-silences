using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Effects;

public sealed class CombatSkillEffectResolverTypingTests
{
    private readonly CombatSkillEffectResolver _resolver = new();

    [Fact]
    public void Weakness_amplifies_damage_and_logs()
    {
        // Silence is weak to Rupture in the catalog-owned affinity matrix.
        var (combat, hero, enemy) = CreateCombat(EmotionalType.Silence);
        var skill = DamageSkill("skill.rupture", power: 10, emotionalRegister: "Rupture");

        var result = _resolver.Resolve(combat, hero, skill, [enemy]);

        enemy.CurrentVitality.Should().Be(80 - TestDirectDamage.Scale(TestDirectDamage.Neutral(combat, hero, enemy, skill), 1.5));
        result.LogEntries.Should().Contain(e => e.Type == "WeaknessHit");
    }

    [Fact]
    public void Resistance_reduces_damage_and_logs()
    {
        // Effroi resists Rupture in the catalog-owned affinity matrix.
        var (combat, hero, enemy) = CreateCombat(EmotionalType.Effroi);
        var skill = DamageSkill("skill.rupture", power: 10, emotionalRegister: "Rupture");

        var result = _resolver.Resolve(combat, hero, skill, [enemy]);

        enemy.CurrentVitality.Should().Be(80 - TestDirectDamage.Scale(TestDirectDamage.Neutral(combat, hero, enemy, skill), .75));
        result.LogEntries.Should().Contain(e => e.Type == "ResistedHit");
    }

    [Fact]
    public void Neutral_attack_is_unchanged()
    {
        var (combat, hero, enemy) = CreateCombat(EmotionalType.Effroi);
        var skill = DamageSkill("skill.plain", power: 10, emotionalRegister: "Neutral");

        _resolver.Resolve(combat, hero, skill, [enemy]);

        enemy.CurrentVitality.Should().Be(80 - TestDirectDamage.Neutral(combat, hero, enemy, skill));
    }

    private static (TacticalCombat Combat, Combatant Hero, Combatant Enemy) CreateCombat(
        EmotionalType enemyRegister)
    {
        var hero = Combatant.CreateAlly("player.self", "Hero", "Fighter", 100); // unknown => neutral
        // Guaranteed hit chance: the tactical resolver rolls a real hit/miss chance
        // (baseline 90%) per attack that the old ATB-era fixture this file was
        // originally written against never had — pin it so these single-shot damage
        // assertions aren't ~10% flaky.
        hero.ApplyEquipmentCombatModifiers(hitChanceBonusPercent: 100, dotDurationReductionPercent: 0, dotDamageReductionPercent: 0);
        var enemy = Combatant.CreateEnemy(
            "enemy.x",
            "Enemy",
            "Guard",
            80,
            naturalEmotionalType: enemyRegister);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [hero], [enemy]);
        return (combat, hero, enemy);
    }

    private static CombatantSkill DamageSkill(string key, int power, string emotionalRegister)
    {
        return CombatantSkill.Create(
            key,
            key,
            "Damage",
            "SingleEnemy",
            "Damage",
            0,
            0,
            power,
            emotionalRegister: emotionalRegister);
    }
}
