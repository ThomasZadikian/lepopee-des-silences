using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void LeapingStrikeAddsOnlyUnreachableBasicMeleeTargetsAndShowsReducedPreview()
    {
        var basic = BasicForLeap();
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur",
            CombatantSide.Player, "Protagonist", 100, 100, 0, 0, 0, 0, [basic],
            attackPower: 5, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var front = Combatant.CreateEnemy("front", "Avant", "Guard", 100, defense: 5, speed: 10);
        var far = Combatant.CreateEnemy("far", "Arrière", "Guard", 100, defense: 5, speed: 8);
        var combat = Make([(porteur, SideBattleRank.Middle), (ally, SideBattleRank.Middle)],
            [(front, SideBattleRank.Front), (far, SideBattleRank.Back)], talents: CounterGuardTalents.LeapingStrike);
        SideBattleTargeting.LegalCenters(combat, porteur, basic).Should().BeEquivalentTo([front, far]);
        SideBattleTargeting.IsLeapingStrike(combat, porteur, basic, front).Should().BeFalse();
        SideBattleTargeting.IsLeapingStrike(combat, porteur, basic, far).Should().BeTrue();
        SideBattleTargeting.CanReach(combat, ally, basic, far).Should().BeFalse();
        SideBattleTargeting.CanReach(combat, porteur, Skill("skill.special", "Physical"), far).Should().BeFalse();
        SideBattleTargeting.CanReach(combat, porteur, BasicForLeap(4), far).Should().BeFalse();

        var previews = TacticalCombatRuntimeDto.FromDomain(combat).Allies
            .Single(unit => unit.Combatant.Id == porteur.Id.Value).Combatant.Skills
            .Single(skill => skill.Key == basic.Key).TargetPreviews!;
        var nearPreview = previews.Single(preview => preview.TargetId == front.Id.Value);
        var farPreview = previews.Single(preview => preview.TargetId == far.Id.Value);
        nearPreview.IsLeapingStrike.Should().BeFalse();
        farPreview.IsLeapingStrike.Should().BeTrue();
        farPreview.Amount.Should().Be((int)Math.Round(nearPreview.Amount * .75m, MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void LeapingStrikeExposesPorteurOnMissAndDoesNotActuallyMoveHisRank()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var enemy = Combatant.CreateEnemy("e", "Arrière", "Guard", 100, defense: 5, speed: 10);
        porteur.ApplyEquipmentCombatModifiers(-100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Back)], [(enemy, SideBattleRank.Back)],
            talents: CounterGuardTalents.LeapingStrike);

        var resolution = new CombatSkillEffectResolver().Resolve(combat, porteur, BasicForLeap(), [enemy]);
        combat.RankOf(porteur).Should().Be(SideBattleRank.Back);
        resolution.LogEntries.Should().Contain(entry => entry.Type == "AttackMissed");
        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(10);

        combat.MarkActiveCombatantActed();
        combat.AdvanceToNextCombatant();
        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(10);
        combat.AdvanceToNextCombatant();
        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(10);
        combat.MarkActiveCombatantActed();
        combat.AdvanceToNextCombatant();
        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(0);
    }

    [Fact]
    public void ExposureBoostsOnlyPhysicalStacksOfPeriodicDamageAfterSaving()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var enemy = Combatant.CreateEnemy("e", "Arrière", "Guard", 100, defense: 5, speed: 10);
        var combat = Make([(porteur, SideBattleRank.Back)], [(enemy, SideBattleRank.Back)],
            talents: CounterGuardTalents.LeapingStrike);
        combat.ApplyLeapingStrikeExposure(porteur);
        var clock = combat.StatusClockFor(porteur.Id.Value);
        CombatStatusEffect Periodic(bool physical) => CombatStatusEffect.Create(
            "test.periodic", "Dégâts", StatusEffectKind.DamageOverTime, clock, 2 * CombatTime.TicksPerTurn,
            magnitude: 20, tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: enemy.Id.Value,
            sourceIsPhysical: physical);
        porteur.ApplyStatusEffect(Periodic(true));
        porteur.ApplyStatusEffect(Periodic(false));

        var reloaded = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value), combat.EmotionalAffinityMatrix);
        var holder = reloaded.CounterGuardPorteur!;
        reloaded.AdvanceToNextCombatant();
        reloaded.AdvanceToNextCombatant();
        holder.CurrentVitality.Should().Be(holder.MaxVitality - 42); // 22 physical + 20 other
    }

    [Fact]
    public async Task LeapingStrikeEndpointEmitsLeapAndExposureWithoutChangingRank()
    {
        var strike = BasicForLeap();
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur",
            CombatantSide.Player, "Protagonist", 100, 100, 0, 0, 0, 0, [strike],
            attackPower: 5, speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var target = Combatant.CreateEnemy("e", "Arrière", "Guard", 100, defense: 5, speed: 10);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(porteur, SideBattleRank.Middle)], [(target, SideBattleRank.Back)],
            run: run, talents: CounterGuardTalents.LeapingStrike);
        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());

        var response = await handler.Handle(new(run.Id.Value, strike.Key, target.Id.Value, false, porteur.Id.Value), default);

        var action = response.Events.Should().ContainSingle().Which;
        action.Visual.Should().Be("leap");
        action.SkillKey.Should().Be(strike.Key);
        action.Impacts.Should().Contain(impact => impact.CombatantId == porteur.Id.Value
            && impact.AppliedEffects != null && impact.AppliedEffects.Any(effect => effect.Key == TacticalCombat.LeapingStrikeExposureKey));
        combat.RankOf(porteur).Should().Be(SideBattleRank.Middle);
        porteur.EffectivePhysicalDamageTakenPercent.Should().Be(10);
    }

    private static CombatantSkill BasicForLeap(int range = 1) =>
        CombatantSkill.Create("skill.basic.strike", "Attaque", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: 25, category: "Physical", tacticalRange: range,
            emotionalRegister: "Neutral");
}
