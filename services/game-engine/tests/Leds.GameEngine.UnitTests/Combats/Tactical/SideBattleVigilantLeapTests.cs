using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public async Task VigilantLeapPublishesBothEffectsOnARealLeapEvenIfTheAttackMisses()
    {
        var strike = BasicForLeap();
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur",
            CombatantSide.Player, "Protagonist", 100, 100, 0, 0, 0, 0, [strike], speed: 20);
        porteur.ApplyEquipmentCombatModifiers(-100, 0, 0);
        var target = Combatant.CreateEnemy("e", "Arrière", "Guard", 100, speed: 10);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(porteur, SideBattleRank.Middle)], [(target, SideBattleRank.Back)],
            run: run, talents: CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap);
        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());

        var response = await handler.Handle(new(run.Id.Value, strike.Key, target.Id.Value, false, porteur.Id.Value), default);

        var action = response.Events.Should().ContainSingle().Which;
        action.Visual.Should().Be("leap");
        target.CurrentVitality.Should().Be(target.MaxVitality);
        action.Impacts.Should().Contain(impact => impact.CombatantId == porteur.Id.Value
            && impact.NonVitalityEffectsAfter != null && impact.NonVitalityEffectsAfter.Any(
                effect => effect.Key == TacticalCombat.LeapingStrikeVigilanceKey && effect.Magnitude == 10));
        combat.RankOf(porteur).Should().Be(SideBattleRank.Middle);
        var exposedUnit = TacticalCombatRuntimeDto.FromDomain(combat).Allies
            .Single(unit => unit.Combatant.Id == porteur.Id.Value).Combatant;
        exposedUnit.Evasion.Should().Be(10);
        exposedUnit.StatusEffects.Should().Contain(effect => effect.Key == TacticalCombat.LeapingStrikeVigilanceKey
            && effect.DisplayName == "Hyper attentif" && effect.Stat == "Evasion");
    }

    [Fact]
    public void VigilantLeapAffectsTheActualHitRollRatherThanOnlyTheDisplayedStat()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var enemy = Combatant.CreateEnemy("e", "Ennemi", "Guard", 100, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Back)], [(enemy, SideBattleRank.Front)],
            talents: CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap);
        combat.ApplyLeapingStrikeExposure(porteur);
        var baseline = ReloadVigilantCombat(combat);
        var baselinePorteur = baseline.CounterGuardPorteur!;
        baselinePorteur.DispelOneStatusStack(effect => effect.Key == TacticalCombat.LeapingStrikeVigilanceKey)
            .Should().BeTrue();
        baselinePorteur.EffectivePhysicalDamageTakenPercent.Should().Be(porteur.EffectivePhysicalDamageTakenPercent);

        // Identical rolls in both snapshots; select a reproducible roll in the window where only vigilance avoids the hit.
        var damageKey = Enumerable.Range(1, 2000).Select(index => $"test.vigilant-strike-{index}").First(key =>
        {
            var seed = string.Join('|', "hit", combat.Id.Value.ToString("N"), combat.RoundNumber.ToString(),
                enemy.Id.Value.ToString("N"), porteur.Id.Value.ToString("N"), key);
            var roll = DeterministicCombatRoll.UnitInterval(seed);
            return HitChanceCalibration.Resolve(roll, 0, 0) == HitOutcome.Landed
                && HitChanceCalibration.Resolve(roll, 0, porteur.EffectiveEvasion) == HitOutcome.Dodged;
        });
        var resolver = new CombatSkillEffectResolver();
        var attack = Skill(damageKey, "Physical");
        resolver.Resolve(baseline, baseline.Enemies.Single(), attack, [baselinePorteur]).LogEntries
            .Should().Contain(entry => entry.Type == "DamageApplied");
        resolver.Resolve(combat, enemy, attack, [porteur]).LogEntries
            .Should().Contain(entry => entry.Type == "AttackDodged");
        baselinePorteur.CurrentVitality.Should().BeLessThan(porteur.CurrentVitality);
        porteur.CurrentVitality.Should().Be(porteur.MaxVitality);
    }

    [Fact]
    public void VigilantLeapIsNotGrantedByBondAlone()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var enemy = Combatant.CreateEnemy("e", "Ennemi", "Guard", 100, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Middle)], [(enemy, SideBattleRank.Back)],
            talents: CounterGuardTalents.LeapingStrike);

        combat.ApplyLeapingStrikeExposure(porteur);

        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(10);
        porteur.EffectiveEvasion.Should().Be(0);
        porteur.StatusEffects.Should().NotContain(effect => effect.Key == TacticalCombat.LeapingStrikeVigilanceKey);
    }

    [Fact]
    public void VigilantLeapRefreshesWithoutStackingAndExpiresExactlyWithExposureAfterReload()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var enemy = Combatant.CreateEnemy("e", "Ennemi", "Guard", 100, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Middle)], [(enemy, SideBattleRank.Back)],
            talents: CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap);
        combat.ApplyLeapingStrikeExposure(porteur);
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        combat.ApplyLeapingStrikeExposure(porteur);

        var reloaded = ReloadVigilantCombat(combat);
        var holder = reloaded.CounterGuardPorteur!;
        holder.EffectiveEvasion.Should().Be(10);
        var expiresAt = holder.StatusEffects.Single(effect => effect.Key == TacticalCombat.LeapingStrikeExposureKey).ExpiresAtTick;
        holder.StatusEffects.Should().ContainSingle(effect =>
            effect.Key == TacticalCombat.LeapingStrikeVigilanceKey && effect.Stacks == 1 && effect.ExpiresAtTick == expiresAt);

        reloaded.AdvanceToNextCombatant();
        holder.EffectiveEvasion.Should().Be(10);
        reloaded.AdvanceToNextCombatant();
        holder.EffectiveEvasion.Should().Be(10);
        reloaded.AdvanceToNextCombatant();
        holder.EffectiveEvasion.Should().Be(0);
        holder.EffectivePhysicalDamageTakenPercent.Should().Be(0);
    }

    [Fact]
    public void DefeatClearsBothLeapEffectsAndNeitherReturnsOnRevive()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("c", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Ennemi", "Guard", 100, speed: 10);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Middle), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Back)], talents: CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap);
        combat.ApplyLeapingStrikeExposure(porteur);
        combat.AdvanceToNextCombatant();
        var strike = CombatantSkill.Create("test.ko-vigilant", "Frappe", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: 1_000, category: "Physical", emotionalRegister: "Neutral");

        new CombatSkillEffectResolver().Resolve(combat, enemy, strike, [porteur]);

        porteur.IsDefeated.Should().BeTrue();
        porteur.StatusEffects.Should().NotContain(effect => effect.Key == TacticalCombat.LeapingStrikeVigilanceKey
            || effect.Key == TacticalCombat.LeapingStrikeExposureKey);
        combat.Revive(porteur.Id.Value, 30);
        porteur.EffectiveEvasion.Should().Be(0);
        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(0);
    }

    private static TacticalCombat ReloadVigilantCombat(TacticalCombat combat) =>
        TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value), combat.EmotionalAffinityMatrix);
}
