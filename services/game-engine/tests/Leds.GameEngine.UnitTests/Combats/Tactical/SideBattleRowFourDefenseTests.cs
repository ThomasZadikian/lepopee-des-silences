using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void DelayedRiposteGrantsCollectiveRearProtectionOnItsOwnImpactAtEveryRank()
    {
        var (_, porteur, mina, _, archer, mage, arrow, _, _) = RowTwoFight();
        var melee = Skill("test.collective-melee", "Physical");
        var frontAlly = Ally("test.front", "Other", "Support", 300, speed: 4);
        var talents = CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte
            | CounterGuardTalents.DoubleRiposte | CounterGuardTalents.CollectiveRearProtection | CounterGuardTalents.RearProtection;
        var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle), (frontAlly, SideBattleRank.Front)],
            [(archer, SideBattleRank.Front), (mage, SideBattleRank.Front)], talents: talents);
        var resolver = new CombatSkillEffectResolver();
        fight.ArmCounterGuard(porteur.Id.Value);
        fight.AdvanceToNextCombatant();
        var intercept = resolver.Resolve(fight, archer, arrow, [mina]);
        intercept.AllyRedirects.Should().ContainSingle();
        porteur.StatusEffects.Should().BeEmpty("interception alone is not the delayed riposte");
        fight.AdvanceToNextCombatant();
        var hit = resolver.Resolve(fight, mage, melee, [frontAlly]);
        var firstRiposte = hit.FollowUpEvents!.First();
        firstRiposte.DelayedRiposteProtectedId.Should().Be(frontAlly.Id.Value);
        firstRiposte.Impacts.Where(impact => impact.AppliedEffects?.Any(effect =>
            effect.Key == TacticalCombat.CollectiveRearProtectionKey) == true)
            .Select(impact => impact.CombatantId).Should().BeEquivalentTo(
                new[] { porteur.Id.Value, mina.Id.Value, frontAlly.Id.Value });
        hit.PrimaryImpacts!.SelectMany(impact => impact.AppliedEffects ?? [])
            .Should().NotContain(effect => effect.Key == TacticalCombat.CollectiveRearProtectionKey);
        fight.Allies.Should().OnlyContain(ally => fight.CounterGuardDamageMultiplier(ally) == .90m);
        TacticalCombatRuntimeDto.FromDomain(fight).Allies.Should().OnlyContain(ally => ally.IsRearProtected);

        var restored = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value), fight.EmotionalAffinityMatrix);
        restored.CounterGuardUpgrades.Should().Be(talents);
        restored.Allies.Should().OnlyContain(ally => restored.IsRearProtected(ally));
        var restoredFront = restored.Allies.Single(ally => ally.Id == frontAlly.Id);
        var startClock = restored.StatusClockFor(restoredFront.Id.Value);
        while (restored.StatusClockFor(restoredFront.Id.Value) < startClock + 2 * CombatTime.TicksPerTurn)
            restored.AdvanceToNextCombatant();
        restored.IsRearProtected(restoredFront).Should().BeTrue("the second activation has not ended");
        restored.AdvanceToNextCombatant();
        restored.IsRearProtected(restoredFront).Should().BeFalse();
        restored.IsRearProtected(restored.Allies.Single(ally => ally.Id == mina.Id)).Should().BeTrue("passive rank cover remains");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SteadfastGuardStartsAfterTheHitAndRequiresTwoOtherCoveredAllies(bool twoCovered, bool guardAbsorbs)
    {
        var (fight, porteur, enemy, skill) = DefenseFight(twoCovered);
        var saved = TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value);
        saved.TacticalUsedOnceSkillKeysCsv = null;
        var baseline = TacticalCombatPersistenceMapper.ToDomain(saved, fight.EmotionalAffinityMatrix);
        var baselinePorteur = baseline.Allies.Single(ally => ally.Id == porteur.Id);
        if (guardAbsorbs)
        {
            porteur.GainGuard(250);
            baselinePorteur.GainGuard(250);
        }

        var resolver = new CombatSkillEffectResolver();
        resolver.Resolve(baseline, baseline.Enemies.Single(), skill, [baselinePorteur]);
        resolver.Resolve(fight, enemy, skill, [porteur]);
        porteur.CurrentVitality.Should().Be(baselinePorteur.CurrentVitality);
        porteur.Guard.Should().Be(baselinePorteur.Guard, "the hit that raises the shield is not mitigated by it");
        if (!twoCovered)
        {
            porteur.StatusEffects.Should().BeEmpty();
            return;
        }
        porteur.StatusEffects.Should().ContainSingle(effect => effect.Key == TacticalCombat.SteadfastGuardKey);
        fight.CounterGuardDamageMultiplier(porteur).Should().Be(.75m);

        var beforeSecond = porteur.CurrentVitality + porteur.Guard;
        var baselineBeforeSecond = baselinePorteur.CurrentVitality + baselinePorteur.Guard;
        resolver.Resolve(baseline, baseline.Enemies.Single(), skill, [baselinePorteur]);
        resolver.Resolve(fight, enemy, skill, [porteur]);
        (beforeSecond - porteur.CurrentVitality - porteur.Guard).Should().Be((int)Math.Round(
            (baselineBeforeSecond - baselinePorteur.CurrentVitality - baselinePorteur.Guard) * .75m,
            MidpointRounding.AwayFromZero));
        porteur.StatusEffects.Should().ContainSingle(effect => effect.Key == TacticalCombat.SteadfastGuardKey);

        var startClock = fight.StatusClockFor(porteur.Id.Value);
        while (fight.StatusClockFor(porteur.Id.Value) < startClock + 2 * CombatTime.TicksPerTurn)
            fight.AdvanceToNextCombatant();
        fight.CounterGuardDamageMultiplier(porteur).Should().Be(.75m);
        fight.AdvanceToNextCombatant();
        fight.CounterGuardDamageMultiplier(porteur).Should().Be(1m);
    }

    private static (TacticalCombat Fight, Combatant Porteur, Combatant Enemy, CombatantSkill Skill) DefenseFight(bool twoCovered)
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500, speed: 20);
        var mina = Ally("test.mina", "Mina", "Support", 500);
        var other = Ally("test.other", "Other", "Support", 500);
        var skill = CombatantSkill.Create("test.row4.hit", "Attack", "Damage", "SingleEnemy", "Damage",
            0, 0, 65, category: "Physical", emotionalRegister: "Neutral");
        var enemy = Combatant.CreateEnemy("test.enemy", "Enemy", "Guard", 300, [skill], speed: 15);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle),
            (other, twoCovered ? SideBattleRank.Back : SideBattleRank.Front)], [(enemy, SideBattleRank.Front)],
            talents: CounterGuardTalents.RearProtection | CounterGuardTalents.SteadfastGuard);
        return (fight, porteur, enemy, skill);
    }
}
