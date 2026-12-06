using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class PeriodicEffectHudTests
{
    [Fact]
    public void SpellAndCasterStayAttachedToTheirStacksEvenAfterCasterDiesAndCombatIsReloaded()
    {
        var ally = Ally("spore", "Mané", 30);
        var other = Ally("brume", "Mina", 25);
        var enemy = Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, speed: 10);
        enemy.ApplyEquipmentCombatModifiers(hitChanceBonusPercent: 0, dotDurationReductionPercent: 0, dotDamageReductionPercent: 25);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally, other], [enemy]);
        var resolver = new CombatSkillEffectResolver();
        var before = TacticalImpactRecorder.Capture([enemy], includeStateEffects: true, combat: combat);
        var tick = CombatTime.TicksPerTurn;
        var poison = new SkillStatusEffectSpec("poison.test", "Venin", StatusEffectKind.DamageOverTime,
            Magnitude: 12, DurationTicks: 5 * tick, TickInterval: 2 * tick, MagnitudeIsPercentOfMax: true);
        resolver.Resolve(combat, ally, Spell("morsure", "Morsure", poison), [enemy]);
        resolver.Resolve(combat, other, Spell("nuage", "Nuage toxique", poison), [enemy]);
        ally.MarkDefeated();

        var impact = TacticalImpactRecorder.Diff(before, [enemy], combat: combat).Should().ContainSingle().Which;
        impact.PeriodicEffectsBefore.Should().BeEmpty();
        var projected = impact.PeriodicEffectsAfter.Should().ContainSingle().Which;
        projected.SignedPerTickAmount.Should().Be(-18);
        projected.TickIntervalTurns.Should().Be(2);
        projected.NextTickInTurns.Should().Be(2);

        var reloaded = CombatPersistenceMapper.ToDomain(CombatPersistenceMapper.ToEntity(enemy, combat.Id.Value));
        var afterReload = CombatantRuntimeDto.FromDomain(reloaded,
            combat.StatusClockFor(enemy.Id.Value), combat.EmotionalAffinityMatrix).StatusEffects.Should().ContainSingle().Which;
        afterReload.Should().BeEquivalentTo(projected);
        afterReload.Sources.Should().Equal(new CombatStatusOriginDto("Morsure", "Mané"),
            new CombatStatusOriginDto("Nuage toxique", "Mina"));
        reloaded.StatusEffects.Single().StackSourceIds.Should().Equal(ally.Id.Value, other.Id.Value);
        reloaded.TickStatusEffects(tick + tick).Should().ContainSingle().Which.AppliedAmount.Should().Be(18);
        reloaded.DispelOneStatusStack(effect => effect.Key == "poison.test");
        reloaded.StatusEffects.Single().StackOrigins.Should().ContainSingle(origin => origin.ActionName == "Morsure");

        using var wire = JsonDocument.Parse(JsonSerializer.Serialize(impact, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var projectedJson = wire.RootElement.GetProperty("periodicEffectsAfter")[0];
        projectedJson.GetProperty("signedPerTickAmount").GetInt32().Should().Be(-18);
        projectedJson.GetProperty("sources")[0].GetProperty("casterName").GetString().Should().Be("Mané");
    }

    [Fact]
    public void HealingAtFullVitalityStillPublishesAnExpiryWithoutInventingAnImpactAmount()
    {
        var ally = Ally("healer", "Mina", 30);
        var enemy = Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, speed: 10);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        var tick = CombatTime.TicksPerTurn;
        var now = combat.StatusClockFor(ally.Id.Value);
        ally.ApplyStatusEffect(CombatStatusEffect.Create("regen.test", "Régénération", StatusEffectKind.HealOverTime,
            now, 2 * tick, magnitude: 9, tickInterval: 3000, sourceActionName: "Souffle", sourceCasterName: "Mina"));

        var original = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().Combatant.StatusEffects.Single();
        original.SignedPerTickAmount.Should().Be(9);
        original.TickIntervalTurns.Should().BeNull("3000 ticks are not a whole number of activations");
        original.NextTickInTurns.Should().Be(2);

        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        var first = TacticalImpactRecorder.BuildTickEvents(combat).Last().Impacts.Single();
        first.VitalityDelta.Should().Be(0);
        first.PeriodicEffectsAfter!.Single().NextTickInTurns.Should().Be(1);

        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        var expiry = TacticalImpactRecorder.BuildTickEvents(combat).Last().Impacts.Single();
        expiry.VitalityDelta.Should().Be(0);
        expiry.PeriodicEffect.Should().BeNull();
        expiry.PeriodicEffectsBefore!.Single().Sources!.Single().ActionName.Should().Be("Souffle");
        expiry.PeriodicEffectsAfter.Should().BeEmpty();
    }

    [Fact]
    public void EffectThatExpiresBeforeItsFirstTickDoesNotPromiseADueActivation()
    {
        var ally = Ally("healer", "Mina", 30);
        var enemy = Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, speed: 10);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        ally.ApplyStatusEffect(CombatStatusEffect.Create("regen.test", "Régénération", StatusEffectKind.HealOverTime,
            combat.StatusClockFor(ally.Id.Value), CombatTime.TicksPerTurn, magnitude: 9, tickInterval: 3000));

        var projected = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().Combatant.StatusEffects.Single();
        projected.NextTickInTurns.Should().BeNull();
        projected.Sources.Should().BeEmpty();
    }

    private static Combatant Ally(string key, string displayName, int speed) =>
        Combatant.Create(CombatantId.New(), key, displayName, CombatantSide.Player, "Fighter",
            maxVitality: 100, currentVitality: 100, guard: 0, baseGuard: 0, mana: 0, charge: 0, speed: speed);

    private static CombatantSkill Spell(string key, string displayName, SkillStatusEffectSpec effect) =>
        CombatantSkill.Create(key, displayName, "Debuff", "SingleEnemy", "Debuff", 0, 0, 0,
            statusEffects: [effect], emotionalRegister: "Neutral");
}
