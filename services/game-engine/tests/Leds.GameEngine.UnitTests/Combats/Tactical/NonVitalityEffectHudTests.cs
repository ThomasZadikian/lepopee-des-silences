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

public sealed class NonVitalityEffectHudTests
{
    [Fact]
    public void SpellImpactRecordsBuffsAndDebuffsForBothSidesWithTheirSavedOrigins()
    {
        var ally = Ally();
        var enemy = Enemy();
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        var resolver = new CombatSkillEffectResolver();
        var before = TacticalImpactRecorder.Capture([ally, enemy], includeStateEffects: true, combat: combat);
        var duration = 2 * CombatTime.TicksPerTurn;
        var guard = new SkillStatusEffectSpec("guard.test", "Endurance", StatusEffectKind.GuardOverTime,
            Magnitude: 9, DurationTicks: duration, TickInterval: CombatTime.TicksPerTurn);
        resolver.Resolve(combat, ally, Spell("bouclier", "Bouclier", guard), [ally]);
        var debuff = new SkillStatusEffectSpec("debuff.test", "Défense affaiblie", StatusEffectKind.StatModifier,
            Magnitude: -20, DurationTicks: duration, TickInterval: 0, Stat: CombatStat.Defense, MagnitudeIsPercentOfBaseStat: true);
        resolver.Resolve(combat, ally, Spell("perce-armure", "Perce-armure", debuff), [enemy]);

        var impacts = TacticalImpactRecorder.Diff(before, [ally, enemy], combat: combat);
        impacts.Should().HaveCount(2).And.OnlyContain(i => i.VitalityDelta == 0 && i.NonVitalityEffectsBefore!.Count == 0);
        impacts.Should().OnlyContain(i => i.PeriodicEffectsAfter == null && i.PeriodicEffect == null);
        var guardStatus = impacts.Single(i => i.CombatantId == ally.Id.Value).NonVitalityEffectsAfter.Should().ContainSingle().Which;
        guardStatus.PerTickAmount.Should().Be(9);
        guardStatus.NextTickInTurns.Should().Be(1);
        guardStatus.Sources.Should().Equal(new CombatStatusOriginDto("Bouclier", "Mina"));

        var enemyImpact = impacts.Single(i => i.CombatantId == enemy.Id.Value);
        var displayedDebuff = enemyImpact.NonVitalityEffectsAfter.Should().ContainSingle().Which;
        displayedDebuff.Magnitude.Should().Be(-20);
        displayedDebuff.IsMagnitudePercentOfBaseStat.Should().BeTrue();
        displayedDebuff.NextTickInTurns.Should().BeNull();
        var reloaded = CombatPersistenceMapper.ToDomain(CombatPersistenceMapper.ToEntity(enemy, combat.Id.Value));
        var afterReload = CombatantRuntimeDto.FromDomain(reloaded,
            combat.StatusClockFor(enemy.Id.Value), combat.EmotionalAffinityMatrix).StatusEffects.Should().ContainSingle().Which;
        afterReload.Should().BeEquivalentTo(displayedDebuff);

        using var wire = JsonDocument.Parse(JsonSerializer.Serialize(enemyImpact, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        wire.RootElement.GetProperty("nonVitalityEffectsBefore").GetArrayLength().Should().Be(0);
        wire.RootElement.GetProperty("nonVitalityEffectsAfter")[0].GetProperty("sources")[0]
            .GetProperty("actionName").GetString().Should().Be("Perce-armure");
        wire.RootElement.TryGetProperty("periodicEffectsAfter", out _).Should().BeFalse();
    }

    [Fact]
    public void HolderActivationsPublishCountdownAndExpiryWithoutCreatingVitalityImpacts()
    {
        var ally = Ally();
        var enemy = Enemy();
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        var tick = CombatTime.TicksPerTurn;
        ally.ApplyStatusEffect(CombatStatusEffect.Create("silence.test", "Silence", StatusEffectKind.Silence,
            combat.StatusClockFor(ally.Id.Value), 2 * tick, sourceActionName: "Avertissement", sourceCasterName: "Sentinelle"));

        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        var update = TacticalImpactRecorder.BuildTickEvents(combat).Last().Impacts.Should().ContainSingle().Which;
        update.VitalityDelta.Should().Be(0);
        update.NonVitalityEffectsBefore!.Single().TicksRemaining.Should().Be(2 * tick);
        update.NonVitalityEffectsAfter!.Single().TicksRemaining.Should().Be(tick);

        // Silence skipped Mina's previous activation, so the opponent is active again already.
        combat.ActiveCombatantId.Should().Be(enemy.Id.Value);
        combat.AdvanceToNextCombatant();
        var expiry = TacticalImpactRecorder.BuildTickEvents(combat).Last().Impacts.Should().ContainSingle().Which;
        expiry.VitalityDelta.Should().Be(0);
        expiry.PeriodicEffect.Should().BeNull();
        expiry.AppliedEffects.Should().BeNull();
        expiry.NonVitalityEffectsBefore!.Single().Kind.Should().Be(nameof(StatusEffectKind.Silence));
        expiry.NonVitalityEffectsAfter.Should().BeEmpty();
    }

    [Fact]
    public void StatusExpirySharesTheActualPoisonImpactInsteadOfInventingASecondHit()
    {
        var ally = Ally();
        var enemy = Enemy();
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        var clock = combat.StatusClockFor(enemy.Id.Value);
        var tick = CombatTime.TicksPerTurn;
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("slow.test", "Lenteur", StatusEffectKind.StatModifier,
            clock, tick, magnitude: -2, stat: CombatStat.Speed));
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("poison.test", "Venin", StatusEffectKind.DamageOverTime,
            clock, tick, magnitude: 9, tickInterval: tick));

        combat.AdvanceToNextCombatant();
        var impact = TacticalImpactRecorder.BuildTickEvents(combat).Last().Impacts.Should().ContainSingle().Which;
        impact.VitalityDelta.Should().Be(9);
        impact.PeriodicEffect!.Name.Should().Be("Venin");
        impact.PeriodicEffect.EffectKey.Should().Be("poison.test");
        impact.NonVitalityEffectsAfter.Should().BeEmpty();
        impact.PeriodicEffectsAfter.Should().BeEmpty();
    }

    [Fact]
    public void EquipmentPassivesPublishStatusOnTheirActualRecipientsAtActivationStart()
    {
        var ally = Ally();
        var enemy = Enemy();
        var equipment = new Dictionary<Guid, IReadOnlyCollection<string>>
        {
            [ally.Id.Value] = ["behavior:defense-after-no-magic", "behavior:team-silence-every-five-activations"]
        };
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy],
            equippedItemKeys: equipment);

        while (combat.CurrentTick < 5)
            combat.AdvanceToNextCombatant();

        var impacts = TacticalImpactRecorder.BuildTickEvents(combat).SelectMany(e => e.Impacts).ToArray();
        impacts.Should().HaveCount(2).And.OnlyContain(i => i.VitalityDelta == 0);
        impacts.Single(i => i.CombatantId == ally.Id.Value).NonVitalityEffectsAfter.Should()
            .ContainSingle(effect => effect.Key == "equipment.gants-service-muet.conditional-defense");
        impacts.Single(i => i.CombatantId == enemy.Id.Value).NonVitalityEffectsAfter.Should()
            .ContainSingle(effect => effect.Key == "equipment.metronome-choeur.silence");
    }

    [Fact]
    public void UnchangedPermanentModifierDoesNotProduceStatusOnlyEvents()
    {
        var ally = Ally();
        var enemy = Enemy();
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally], [enemy]);
        ally.ApplyStatusEffect(CombatStatusEffect.Create("focus.test", "Concentration", StatusEffectKind.StatModifier,
            combat.StatusClockFor(ally.Id.Value), 0, magnitude: 5, stat: CombatStat.Focus, isPermanent: true));
        var before = TacticalImpactRecorder.Capture([ally], includeStateEffects: true, combat: combat);

        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();

        TacticalImpactRecorder.BuildTickEvents(combat).Should().BeEmpty();
        TacticalImpactRecorder.Diff(before, [ally], combat: combat).Should().BeEmpty();
    }

    private static Combatant Ally() =>
        Combatant.Create(CombatantId.New(), "healer", "Mina", CombatantSide.Player, "Fighter",
            maxVitality: 100, currentVitality: 100, guard: 0, baseGuard: 0, mana: 0, charge: 0, speed: 30);

    private static Combatant Enemy() => Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, speed: 10);

    private static CombatantSkill Spell(string key, string displayName, SkillStatusEffectSpec effect) =>
        CombatantSkill.Create(key, displayName, "Debuff", "SingleEnemy", "Debuff", 0, 0, 0,
            statusEffects: [effect], emotionalRegister: "Neutral");
}
