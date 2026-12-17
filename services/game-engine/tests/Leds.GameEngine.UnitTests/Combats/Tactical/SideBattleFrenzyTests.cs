using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FrenzyCancelsTheInterceptedDamageWithoutReflectingAndDoublesTheMeleeRiposte(bool melee)
    {
        var (fight, porteur, mina, enemy, skill) = MakeFrenzyTrial(melee);
        var baseline = Reload(fight);
        var normalPorteur = baseline.Allies.Single(ally => ally.Id == porteur.Id);
        var normalMina = baseline.Allies.Single(ally => ally.Id == mina.Id);
        var resolver = new CombatSkillEffectResolver();

        fight.ApplyFrenzy(porteur);
        fight.ArmCounterGuard(porteur.Id.Value);
        baseline.ArmCounterGuard(normalPorteur.Id.Value);
        fight.AdvanceToNextCombatant();
        baseline.AdvanceToNextCombatant();
        var normal = resolver.Resolve(baseline, baseline.Enemies.Single(), skill, [normalMina]);
        var empowered = resolver.Resolve(fight, enemy, skill, [mina]);

        empowered.AllyRedirects.Should().ContainSingle()
            .Which.IsDamageCancelled.Should().BeTrue();
        porteur.CurrentVitality.Should().Be(porteur.MaxVitality);
        mina.CurrentVitality.Should().Be(500);
        normalPorteur.CurrentVitality.Should().BeLessThan(normalPorteur.MaxVitality);
        empowered.PrimaryImpacts?.Should().NotContain(impact => impact.VitalityDelta > 0);
        if (!melee)
        {
            enemy.CurrentVitality.Should().Be(enemy.MaxVitality, "cancellation is not reflection and ranged attacks still give no immediate riposte");
            empowered.FollowUpEvents.Should().BeNull();
            return;
        }

        var doubled = empowered.FollowUpEvents.Should().HaveCount(2).And.Subject!;
        var ordinary = normal.FollowUpEvents!;
        foreach (var (now, before) in doubled.Zip(ordinary))
        {
            now.TargetId.Should().Be(enemy.Id.Value);
            var baselineDamage = before.Impacts.Single().VitalityDelta;
            now.Impacts.Single().VitalityDelta.Should().BeCloseTo((int)Math.Round(baselineDamage * 2.5), 2);
        }
        (enemy.MaxVitality - enemy.CurrentVitality).Should().Be(doubled.Sum(evt => evt.Impacts.Sum(impact => impact.VitalityDelta)));
    }

    [Fact]
    public void FrenzyRedirectsMagicWithoutCancellingItOrGeneratingRiposte()
    {
        var (fight, porteur, mina, enemy, _) = MakeFrenzyTrial(melee: true);
        var magic = CombatantSkill.Create("skill.test.frenzy-magic", "Sort", "Damage", "SingleEnemy", "Damage",
            0, 0, 25, category: "Magic", emotionalRegister: "Neutral");
        fight.ApplyFrenzy(porteur);
        fight.ArmCounterGuard(porteur.Id.Value);
        fight.AdvanceToNextCombatant();
        var outcome = new CombatSkillEffectResolver().Resolve(fight, enemy, magic, [mina]);
        outcome.AllyRedirects.Should().ContainSingle().Which.IsDamageCancelled.Should().BeFalse();
        porteur.CurrentVitality.Should().BeLessThan(porteur.MaxVitality);
        mina.CurrentVitality.Should().Be(mina.MaxVitality);
        outcome.FollowUpEvents.Should().BeNull();
    }

    [Fact]
    public void FrenzyChangesRealIncomingAndOutgoingDamageAndExpiresWithFiveOwnerTurnCooldown()
    {
        var (fight, porteur, _, enemy, skill) = MakeFrenzyTrial(melee: true);
        var baseline = Reload(fight);
        var normalPorteur = baseline.Allies.Single(ally => ally.Id == porteur.Id);
        var normalEnemy = baseline.Enemies.Single();
        var resolver = new CombatSkillEffectResolver();
        var frenzy = porteur.Skills.Single(action => action.Key == TacticalCombat.FrenzySkillKey);
        frenzy.Cooldown.Should().Be(5);
        resolver.Resolve(fight, porteur, frenzy, [porteur]);
        fight.CounterGuardDamageMultiplier(porteur).Should().Be(1.125m);
        var hp = porteur.CurrentVitality;
        resolver.Resolve(fight, enemy, skill, [porteur]);
        resolver.Resolve(baseline, normalEnemy, skill, [normalPorteur]);
        (hp - porteur.CurrentVitality).Should().Be((int)Math.Round(
            (hp - normalPorteur.CurrentVitality) * 1.125m, MidpointRounding.AwayFromZero));

        resolver.Resolve(fight, porteur, skill, [enemy]);
        resolver.Resolve(baseline, normalPorteur, skill, [normalEnemy]);
        (enemy.MaxVitality - enemy.CurrentVitality).Should().Be((int)Math.Round(
            (normalEnemy.MaxVitality - normalEnemy.CurrentVitality) * 1.25m, MidpointRounding.AwayFromZero));

        fight.MarkActiveCombatantActed(frenzy);
        NextPorteurActivation(fight, porteur);
        var resumed = Reload(fight);
        porteur = resumed.Allies.Single(ally => ally.Id == porteur.Id);
        resumed.HasFrenzy(porteur).Should().BeTrue();
        resumed.RemainingCooldown(porteur.Id.Value, frenzy.Key).Should().Be(5);
        var projected = TacticalCombatRuntimeDto.FromDomain(resumed).Allies.Single(ally => ally.Combatant.Id == porteur.Id.Value);
        projected.SkillCooldowns[frenzy.Key].Should().Be(5);

        NextPorteurActivation(resumed, porteur);
        resumed.HasFrenzy(porteur).Should().BeTrue("the second owner activation has not ended");
        NextPorteurActivation(resumed, porteur);
        resumed.HasFrenzy(porteur).Should().BeFalse();
        resumed.RemainingCooldown(porteur.Id.Value, frenzy.Key).Should().Be(3);
        for (var i = 0; i < 3; i++)
            NextPorteurActivation(resumed, porteur);
        resumed.RemainingCooldown(porteur.Id.Value, frenzy.Key).Should().Be(0);
    }

    private static void NextPorteurActivation(TacticalCombat fight, Combatant porteur)
    {
        do fight.AdvanceToNextCombatant();
        while (fight.ActiveCombatantId != porteur.Id.Value);
    }

    private static TacticalCombat Reload(TacticalCombat fight) =>
        TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value),
            fight.EmotionalAffinityMatrix);

    private static (TacticalCombat Fight, Combatant Porteur, Combatant Mina, Combatant Enemy, CombatantSkill Skill)
        MakeFrenzyTrial(bool melee)
    {
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur", CombatantSide.Player,
            "Protagonist", 500, 500, 0, 0, 0, 0, attackPower: 47, speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var mina = Ally("mina", "Mina", "Support", 500, speed: 5);
        var skill = CombatantSkill.Create("skill.test.hit", "Frappe", "Damage", "SingleEnemy", "Damage", 0, 0, 20,
            tags: [melee ? "melee" : "ranged"], tacticalRange: melee ? 1 : 4, emotionalRegister: "Neutral");
        var enemy = Combatant.CreateEnemy("test.enemy", "Enemy", "Guard", 600, [skill], attackPower: 20, speed: 15);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Designation | CounterGuardTalents.DoubleRiposte
                | CounterGuardTalents.Frenzy);
        return (fight, porteur, mina, enemy, skill);
    }
}
