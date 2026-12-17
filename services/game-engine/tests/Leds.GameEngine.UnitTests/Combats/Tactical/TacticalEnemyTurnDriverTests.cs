using FluentAssertions;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class TacticalEnemyTurnDriverTests
{
    /// <summary>
    /// A DoT ticking on the SECOND enemy's activation (handed off to mid-chain by the first
    /// enemy's own end of turn) must surface as its own Tick event — this is what lets the
    /// client show a floating damage number for a DoT tick with no actor decision behind it,
    /// same as any other impact (see TacticalImpactRecorder.BuildTickEvent).
    /// </summary>
    [Fact]
    public void PlayWhileEnemyHasInitiative_ShouldSurfaceATickEvent_WhenADotFiresOnAChainedHandoff()
    {
        var fast = Combatant.CreateEnemy("enemy.fast", "Rapide", "Skirmisher", 30, speed: 30);
        var dotted = Combatant.CreateEnemy("enemy.dotted", "Empoisonné", "Guard", 30, speed: 20);
        var player = Combatant.CreateAlly("player.self", "Ariane", "Bruiser", 40);
        var combat = CreateCombat(fast, dotted, player);

        // Anchored at currentTick 0 with a one-turn interval: fires the instant `dotted`
        // activates for the very first time (StatusClockFor is per-combatant, starting at 0).
        dotted.ApplyStatusEffect(CombatStatusEffect.Create(
            "test.poison", "Poison", StatusEffectKind.DamageOverTime,
            currentTick: 0, durationTicks: CombatTime.TicksPerTurn * 10,
            magnitude: 5, tickInterval: CombatTime.TicksPerTurn));

        var clock = Mock.Of<IClock>(
            c => c.UtcNow == DateTimeOffset.Parse("2026-08-03T10:00:00Z"));
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), clock, bossBehaviors: []);

        var result = driver.PlayWhileEnemyHasInitiative(combat);

        result.Events.Where(e => e.Kind == TacticalCombatEventDto.TurnKind)
            .Select(e => e.ActorId).Should().Equal(fast.Id.Value, dotted.Id.Value);
        result.Events[0].Kind.Should().Be(TacticalCombatEventDto.TurnKind);
        result.Events.Where(e => e.Kind == TacticalCombatEventDto.TurnKind)
            .Should().OnlyContain(e => e.Impacts.Count == 0);

        var tick = result.Events.Should().ContainSingle(e => e.Kind == TacticalCombatEventDto.TickKind)
            .Which;
        tick.ActorId.Should().Be(dotted.Id.Value);
        tick.Impacts.Should().ContainSingle();
        tick.Impacts[0].VitalityDelta.Should().Be(5);
        tick.Impacts[0].Defeated.Should().BeFalse();
    }

    [Fact]
    public void PlayWhileEnemyHasInitiative_ShouldApplyHealToEnemyAlly_NotPlayerPrey()
    {
        var heal = CombatantSkill.Create(
            "skill.enemy.heal",
            "Suture",
            "Heal",
            "SingleAlly",
            "Heal",
            manaCost: 0,
            chargeCost: 0,
            basePower: 8,
            category: "Magic", emotionalRegister: "Neutral");
        var actor = Combatant.CreateEnemy(
            "enemy.healer", "Chirurgien", "Support", 30, [heal], speed: 20);
        var woundedAlly = Combatant.CreateEnemy(
            "enemy.wounded", "Patient", "Guard", 30, speed: 5);
        woundedAlly.ApplyDamage(20);
        var player = Combatant.CreateAlly("player.self", "Ariane", "Bruiser", 40);
        var combat = CreateCombat(actor, woundedAlly, player);

        IReadOnlyCollection<Combatant>? resolvedTargets = null;
        var resolver = new Mock<ICombatSkillEffectResolver>();
        resolver
            .Setup(r => r.Resolve(
                combat,
                actor,
                heal,
                It.IsAny<IReadOnlyCollection<Combatant>>()))
            .Callback<ICombatContext, Combatant, CombatantSkill, IReadOnlyCollection<Combatant>>(
                (_, _, _, targets) => resolvedTargets = targets)
            .Returns(new CombatSkillEffectResolution([]));
        var clock = Mock.Of<IClock>(
            c => c.UtcNow == DateTimeOffset.Parse("2026-07-30T10:00:00Z"));

        var driver = new TacticalEnemyTurnDriver(resolver.Object, clock, bossBehaviors: []);
        var result = driver.PlayWhileEnemyHasInitiative(combat);

        result.Events.Single(e => e.SkillKey == heal.Key).ThreatenedTargetIds.Should().BeNull();
        resolvedTargets.Should().ContainSingle()
            .Which.Should().BeSameAs(woundedAlly);
        resolvedTargets.Should().NotContain(player);
    }

    [Fact]
    public void PlayWhileEnemyHasInitiative_ForecastsEveryIntendedTargetEvenWithoutDamage()
    {
        var attack = CombatantSkill.Create(
            "skill.enemy.sweep", "Balayage", "Damage", "AllEnemies", "Damage",
            manaCost: 0, chargeCost: 0, basePower: 12, category: "Magic",
            tacticalAreaShape: TacticalAreaShape.Map, emotionalRegister: "Neutral");
        var actor = Combatant.CreateEnemy("enemy.sweep", "Sentinelle", "Guard", 30, [attack], speed: 40);
        var first = Combatant.CreateAlly("player.first", "Mina", "Bruiser", 40);
        var second = Combatant.CreateAlly("player.second", "Mané", "Support", 40);
        var combat = TacticalCombat.Create(
            CombatId.New(), RunId.New(), RoomId.New(), NodeId.New(),
            [(first, new SideBattlePosition(SideBattleRank.Front, 0)),
                (second, new SideBattlePosition(SideBattleRank.Back, 1))],
            [(actor, new SideBattlePosition(SideBattleRank.Front, 0))], DateTime.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
        var resolver = new Mock<ICombatSkillEffectResolver>();
        resolver.Setup(r => r.Resolve(combat, actor, attack, It.IsAny<IReadOnlyCollection<Combatant>>()))
            .Returns(new CombatSkillEffectResolution([],
                PrimaryImpacts: []));

        var result = new TacticalEnemyTurnDriver(resolver.Object, Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        var cast = result.Events.Should().ContainSingle(e => e.SkillKey == attack.Key).Which;
        cast.TargetId.Should().Be(actor.Id.Value, "a map action is centered on its caster");
        cast.Impacts.Should().BeEmpty();
        cast.ThreatenedTargetIds.Should().BeEquivalentTo(new[] { first.Id.Value, second.Id.Value });
    }

    [Fact]
    public void SideBattle_DoesNotMixSentinelImmunityWithCarrierDamageOnTheSameAlly()
    {
        static CombatantSkill Attack(string key, string name) =>
            CombatantSkill.Create(key, name, "Damage", "SingleEnemy", "Damage",
                manaCost: 0, chargeCost: 0, basePower: 12, category: "Magic", emotionalRegister: "Neutral");
        var sentinel = Combatant.CreateEnemy("enemy.sentinel", "Sentinelle du Seuil", "Guard", 40,
            [Attack("skill.marble", "Chute de marbre")], speed: 30);
        var carrier = Combatant.CreateEnemy("enemy.carrier", "Porteur de Plateau", "Support", 40,
            [Attack("skill.tray", "Coup de plateau")], speed: 20);
        var ally = Combatant.CreateAlly("player.self", "Porteur", "Bruiser", 40);
        var combat = TacticalCombat.Create(
            CombatId.New(), RunId.New(), RoomId.New(), NodeId.New(),
            [(ally, new SideBattlePosition(SideBattleRank.Front, 0))],
            [
                (sentinel, new SideBattlePosition(SideBattleRank.Front, 0)),
                (carrier, new SideBattlePosition(SideBattleRank.Middle, 1)),
            ],
            DateTime.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        var resolver = new Mock<ICombatSkillEffectResolver>();
        resolver.Setup(r => r.Resolve(combat, It.IsAny<Combatant>(), It.IsAny<CombatantSkill>(),
            It.IsAny<IReadOnlyCollection<Combatant>>()))
            .Returns((ICombatContext _, Combatant actor, CombatantSkill skill, IReadOnlyCollection<Combatant> targets) =>
            {
                targets.Should().ContainSingle().Which.Should().BeSameAs(ally);
                if (actor == sentinel)
                    return new CombatSkillEffectResolution([new CombatLogEntryDto(DateTime.UtcNow,
                        "ImmuneHit", "Immunisé", actor.Id.Value, skill.Key, [ally.Id.Value])]);

                ally.ApplyDamage(12);
                ally.ApplyStatusEffect(CombatStatusEffect.Create("tray.poison", "Poison", StatusEffectKind.DamageOverTime,
                    0, CombatTime.TicksPerTurn * 3, 5, tickInterval: CombatTime.TicksPerTurn * 2));
                actor.GainGuard(7);
                return new CombatSkillEffectResolution([]);
            });
        var result = new TacticalEnemyTurnDriver(resolver.Object, Mock.Of<IClock>(), []).PlayWhileEnemyHasInitiative(combat);
        var casts = result.Events.Where(e => e.Kind == TacticalCombatEventDto.SkillKind).ToArray();

        casts.Select(e => e.ActorId).Should().Equal(sentinel.Id.Value, carrier.Id.Value);
        var immune = casts[0].Impacts.Should().ContainSingle().Which;
        immune.CombatantId.Should().Be(ally.Id.Value);
        immune.Effectiveness.Should().Be("Immune");
        immune.VitalityDelta.Should().Be(0);
        var hit = casts[1].Impacts.Single(e => e.CombatantId == ally.Id.Value);
        hit.VitalityDelta.Should().Be(12);
        hit.Effectiveness.Should().BeNull();
        hit.AppliedEffects.Should().ContainSingle(e => e.Kind == "DamageOverTime");
        casts[1].Impacts.Single(e => e.CombatantId == carrier.Id.Value).GuardGranted.Should().Be(7);
    }

    private static TacticalCombat CreateCombat(
        Combatant actor,
        Combatant woundedAlly,
        Combatant player)
    {
        return TacticalCombat.Create(
            CombatId.New(),
            new RunId(Guid.NewGuid()),
            new RoomId(Guid.NewGuid()),
            new NodeId(Guid.NewGuid()),
            [(player, new SideBattlePosition(SideBattleRank.Front, 0))],
            [
                (actor, new SideBattlePosition(SideBattleRank.Front, 0)),
                (woundedAlly, new SideBattlePosition(SideBattleRank.Front, 1)),
            ],
            DateTime.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
    }
}
