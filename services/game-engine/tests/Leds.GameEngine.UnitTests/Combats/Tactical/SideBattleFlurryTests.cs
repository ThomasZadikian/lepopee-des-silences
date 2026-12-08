using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public async Task FlurryCommandPublishesThreeDistinctHitsAtSeventyFivePercentOfMaximum()
    {
        var porteur = MakeFlurryPorteur();
        var enemy = Combatant.CreateEnemy("e", "Cible", "Guard", 300, startingGuard: 20, speed: 10);
        var run = TestGameEngineFactory.CreateRun();
        var fight = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Middle)],
            run: run, talents: CounterGuardTalents.Flurry);
        var flurry = porteur.Skills.Single(skill => skill.Key == TacticalCombat.FlurrySkillKey);
        flurry.BasePower.Should().Be(40);
        var shown = TacticalCombatRuntimeDto.FromDomain(fight).Allies.Single().Combatant.Skills
            .Single(skill => skill.Key == flurry.Key);
        var forecast = shown.TargetPreviews!.Should().ContainSingle().Which;
        forecast.Amount.Should().Be(85);
        forecast.GuardAbsorbed.Should().Be(20);

        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var response = await handler.Handle(new(run.Id.Value, flurry.Key, enemy.Id.Value, false, porteur.Id.Value), default);

        response.Events.Should().HaveCount(3).And.OnlyContain(e =>
            e.ActorId == porteur.Id.Value && e.TargetId == enemy.Id.Value
            && e.SkillKey == TacticalCombat.FlurrySkillKey && e.Visual == "sword");
        response.Events.Select(e => e.Impacts.Single(i => i.CombatantId == enemy.Id.Value).VitalityDelta)
            .Should().Equal(15, 35, 35);
        response.Events.Select(e => e.Impacts.Single(i => i.CombatantId == enemy.Id.Value).GuardAbsorbed)
            .Should().Equal(20, 0, 0);
        response.Events.Take(2).SelectMany(e => e.Impacts)
            .Should().NotContain(i => i.CombatantId == porteur.Id.Value);
        response.Events[2].Impacts.Single(i => i.CombatantId == porteur.Id.Value).NonVitalityEffectsAfter
            .Should().Contain(e => e.Key == TacticalCombat.FlurryEffectKey && e.Stacks == 1 && e.Magnitude == 2);
        response.Combat.Allies.Single().SkillCooldowns[flurry.Key].Should().Be(1);
        fight.RemainingCooldown(porteur.Id.Value, flurry.Key).Should().Be(1);
        enemy.CurrentVitality.Should().Be(215);
        porteur.EffectiveSpeed.Should().Be(102);
    }

    [Fact]
    public void FlurryStopsAtDefeatWithoutRetargetingAndStillAppliesOneStack()
    {
        var porteur = MakeFlurryPorteur();
        var target = Combatant.CreateEnemy("e", "Cible", "Guard", 50);
        var other = Combatant.CreateEnemy("other", "Autre", "Guard", 300);
        var fight = Make([(porteur, SideBattleRank.Front)],
            [(target, SideBattleRank.Middle), (other, SideBattleRank.Middle)], talents: CounterGuardTalents.Flurry);
        var flurry = porteur.Skills.Single(skill => skill.Key == TacticalCombat.FlurrySkillKey);

        var resolution = new CombatSkillEffectResolver().Resolve(fight, porteur, flurry, [target]);

        resolution.PrimaryEvents.Should().HaveCount(2);
        resolution.PrimaryEvents![1].Impacts.Should().Contain(impact => impact.CombatantId == target.Id.Value && impact.Defeated);
        other.CurrentVitality.Should().Be(other.MaxVitality);
        porteur.StatusEffects.Should().ContainSingle(effect => effect.Key == TacticalCombat.FlurryEffectKey && effect.Stacks == 1);
    }

    [Fact]
    public void FlurrySkipsOneFullOwnerActivationAndStacksExpireAfterTwoOwnerTurns()
    {
        var porteur = MakeFlurryPorteur();
        var enemy = Combatant.CreateEnemy("e", "Cible", "Guard", 500);
        var fight = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)],
            talents: CounterGuardTalents.Flurry);
        var flurry = porteur.Skills.Single(skill => skill.Key == TacticalCombat.FlurrySkillKey);
        fight.ApplyFlurryMomentum(porteur);
        fight.MarkActiveCombatantActed(flurry);
        fight.AdvanceToNextCombatant();
        var saved = TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value);
        var restored = TacticalCombatPersistenceMapper.ToDomain(saved, fight.EmotionalAffinityMatrix);
        var holder = restored.CounterGuardPorteur!;
        restored.AdvanceToNextCombatant();
        restored.ActiveCombatantId.Should().Be(holder.Id.Value);
        restored.RemainingCooldown(holder.Id.Value, flurry.Key).Should().Be(1);
        holder.EffectiveSpeed.Should().Be(102);
        TacticalCombat.FlurryOutgoingDamageMultiplier(holder).Should().Be(1.02m);

        restored.AdvanceToNextCombatant();
        restored.AdvanceToNextCombatant();
        restored.RemainingCooldown(holder.Id.Value, flurry.Key).Should().Be(0);
        holder.EffectiveSpeed.Should().Be(102, "its second future activation has not ended yet");
        restored.ApplyFlurryMomentum(holder);
        restored.ApplyFlurryMomentum(holder);
        holder.StatusEffects.Should().ContainSingle(effect => effect.Key == TacticalCombat.FlurryEffectKey && effect.Stacks == 3);
        holder.EffectiveSpeed.Should().Be(106);
        TacticalCombat.FlurryOutgoingDamageMultiplier(holder).Should().Be(1.06m);
        var clock = restored.StatusClockFor(holder.Id.Value);
        while (restored.StatusClockFor(holder.Id.Value) < clock + 2 * CombatTime.TicksPerTurn)
            restored.AdvanceToNextCombatant();
        holder.EffectiveSpeed.Should().Be(106);
        restored.AdvanceToNextCombatant();
        holder.EffectiveSpeed.Should().Be(100);
        TacticalCombat.FlurryOutgoingDamageMultiplier(holder).Should().Be(1m);
    }

    [Fact]
    public void FlurryMomentumBoostsActualDamageAndItsPreview()
    {
        var porteur = MakeFlurryPorteur();
        var enemy = Combatant.CreateEnemy("e", "Cible", "Guard", 500);
        var fight = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)],
            talents: CounterGuardTalents.Flurry);
        fight.ApplyFlurryMomentum(porteur);
        fight.ApplyFlurryMomentum(porteur);
        var flurry = porteur.Skills.Single(skill => skill.Key == TacticalCombat.FlurrySkillKey);

        TacticalCombatRuntimeDto.FromDomain(fight).Allies.Single().Combatant.Skills
            .Single(skill => skill.Key == flurry.Key).TargetPreviews!.Single().Amount.Should().Be(108);
        new CombatSkillEffectResolver().Resolve(fight, porteur, flurry, [enemy]).PrimaryEvents!
            .Select(cast => cast.Impacts.Single(impact => impact.CombatantId == enemy.Id.Value).VitalityDelta)
            .Should().Equal(36, 36, 36);
        TacticalCombat.FlurryOutgoingDamageMultiplier(porteur).Should().Be(1.06m);
    }

    private static Combatant MakeFlurryPorteur()
    {
        var attack = CombatantSkill.Create("skill.basic.strike", "Attaque", "Damage", "SingleEnemy", "Damage",
            0, 0, basePower: 40, emotionalRegister: "Neutral");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500, [attack], speed: 100);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        return porteur;
    }
}
