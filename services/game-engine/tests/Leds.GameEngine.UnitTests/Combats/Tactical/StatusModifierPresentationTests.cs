using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class StatusModifierPresentationTests
{
    [Theory]
    [InlineData(CombatStat.Speed, -10, 3, true, "Vitesse de base", -30, "Percent")]
    [InlineData(CombatStat.Focus, 4, 2, false, "Focus", 8, "Flat")]
    [InlineData(CombatStat.Evasion, 10, 1, false, "Esquive", 10, "PercentagePoints")]
    [InlineData(CombatStat.PhysicalDamageTakenPercent, 10, 1, false, "Dégâts physiques subis", 10, "Percent")]
    public void PublishesSignedStackTotalInItsActualUnit(CombatStat stat, int magnitude, int stacks,
        bool relative, string label, int value, string unit)
    {
        var wire = Project("test", stat, magnitude, stacks, relative);
        var modifier = wire.GetProperty("modifiers").EnumerateArray().Should().ContainSingle().Which;
        AssertModifier(modifier, label, value, unit);
    }

    [Fact]
    public void LastBastionAndFrenzyShowEachSeparateEffectWithoutTouchingStats()
    {
        var frenzy = Project(TacticalCombat.FrenzyKey, CombatStat.None, 25);
        var mixed = frenzy.GetProperty("modifiers");
        AssertModifier(mixed[0], "Dégâts infligés par les techniques", 25, "Percent");
        AssertModifier(mixed[1], "Dégâts subis", 12.5m, "Percent");
        frenzy.GetProperty("detail").GetString().Should().Contain("Contre-garde");

        var bastion = Project(Combatant.LastBastionStatusKey, CombatStat.IncomingDamageReductionPercent, 20)
            .GetProperty("modifiers");
        bastion.GetArrayLength().Should().Be(4);
        AssertModifier(bastion[0], "PV maximum", 25, "Percent");
        AssertModifier(bastion[3], "Dégâts subis", -20, "Percent");
    }

    [Fact]
    public void DistinguishesCompoundStackedEffectsFromControlAndUnknownTechnicalValues()
    {
        var flurry = Project(TacticalCombat.FlurryEffectKey, CombatStat.Speed, 2, 3, true)
            .GetProperty("modifiers");
        AssertModifier(flurry[0], "Vitesse de base", 6, "Percent");
        AssertModifier(flurry[1], "Dégâts infligés par les techniques", 6, "Percent");

        var restraint = Project(MinaCombatKit.DiamondImmobile, CombatStat.Movement, -100, 1, true);
        restraint.GetProperty("detail").GetString().Should().Contain("changement volontaire de rang");
        Project("unknown.flag", CombatStat.None, 23).TryGetProperty("modifiers", out _).Should().BeFalse();
    }

    [Fact]
    public void RuntimeAndReplayCarryTheSameNumbersAndPolarity()
    {
        var ally = Combatant.Create(CombatantId.New(), "ally", "Mina", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 10, 0, speed: 15);
        var enemy = Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, speed: 8);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        var old = TacticalImpactRecorder.Capture([enemy], includeStateEffects: true, combat: combat);
        var now = combat.StatusClockFor(enemy.Id.Value);
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.resist", "Résistance expérimentale",
            StatusEffectKind.AffinityModifier, now, 2 * CombatTime.TicksPerTurn,
            emotionalType: EmotionalType.Deni, affinityOutcome: DamageEffectiveness.Resistant));
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.exposed", "Exposé",
            StatusEffectKind.StatModifier, now, 2 * CombatTime.TicksPerTurn,
            magnitude: 10, stat: CombatStat.PhysicalDamageTakenPercent));
        var runtime = TacticalCombatRuntimeDto.FromDomain(combat).Enemies.Single().Combatant.StatusEffects;
        var replay = TacticalImpactRecorder.Diff(old, [enemy], combat: combat).Single().NonVitalityEffectsAfter;
        replay.Should().BeEquivalentTo(runtime);
        runtime.Should().ContainSingle(effect => effect.Key == "test.resist").Which.Detail.Should().Contain("Déni");
        runtime.Should().ContainSingle(effect => effect.Key == "test.exposed").Which.Polarity.Should().Be("Debuff");
    }

    private static JsonElement Project(string key, CombatStat stat, int magnitude, int stacks = 1, bool relative = false)
    {
        var status = new NonVitalityStatusSnapshot(key, "Effet", StatusEffectKind.StatModifier, stat,
            magnitude, stacks, relative, 0, 0, 0, 0, 2 * CombatTime.TicksPerTurn, false, []);
        return JsonSerializer.SerializeToElement(CombatantStatusEffectDto.FromNonVitalitySnapshot(status),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    private static void AssertModifier(JsonElement modifier, string label, decimal value, string unit)
    {
        modifier.GetProperty("label").GetString().Should().Be(label);
        modifier.GetProperty("value").GetDecimal().Should().Be(value);
        modifier.GetProperty("unit").GetString().Should().Be(unit);
    }
}
