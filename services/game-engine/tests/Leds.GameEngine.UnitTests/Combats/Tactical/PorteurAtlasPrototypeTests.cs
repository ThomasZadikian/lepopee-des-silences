using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void PrototypeAllowsEveryCombinationWithoutLosingFinal()
    {
        var tree = HeroTalentTrees.For("character.player.self")!;
        var builds = tree.Rings.Aggregate(new List<string[]> { Array.Empty<string>() },
            (prefixes, rank) => prefixes.SelectMany(prefix => rank.Select(slot => prefix.Append(slot.Talent.Key).ToArray())).ToList());
        builds.Should().HaveCount(243);
        foreach (var build in builds)
        {
            tree.ValidateSelection([.. build, tree.Capstone!.Key, tree.Heroic!.Key]);
        }
    }

    [Fact]
    public void PrototypeLetsMovementTriggerVigilanceWithoutBondAndGrantsGuardWithoutOpening()
    {
        var (fight, hero, mina, _, archer, _, arrow, _, _) = PrototypeFight(
            "porteur.effroi.1", "porteur.deni.2", "porteur.effroi.4", "porteur.rupture.4", "porteur.rupture.5");
        var resolver = new CombatSkillEffectResolver();
        fight.ArmCounterGuard(hero.Id.Value);
        fight.AdvanceToNextCombatant();
        var guard = mina.Guard;
        resolver.Resolve(fight, archer, arrow, [mina]).AllyRedirects.Should().ContainSingle();
        fight.RankOf(hero).Should().Be(SideBattleRank.Middle);
        hero.StatusEffects.Should().Contain(s => s.Key == TacticalCombat.LeapingStrikeVigilanceKey && s.Magnitude == 10);
        mina.Guard.Should().Be(guard + 3);
        fight.CounterGuardResolveMultiplier(hero).Should().Be(1.05m);
    }

    [Fact]
    public void PrototypeSharesDamageAndTriggersSteadfastEvenWithoutRearProtection()
    {
        var (fight, hero, mina, _, _, bruiser, _, _, _) = PrototypeFight(
            "porteur.deni.1", "porteur.effroi.3", "porteur.deni.3", "porteur.deni.4", "porteur.deni.5");
        bruiser.ApplyStatusEffect(Leds.GameEngine.Domain.Combats.StatusEffects.CombatStatusEffect.Create(
            "test.prototype.attack", "Attack", Leds.GameEngine.Domain.Combats.StatusEffects.StatusEffectKind.StatModifier,
            0, 0, magnitude: 100, stat: Leds.GameEngine.Domain.Combats.StatusEffects.CombatStat.AttackPower, isPermanent: true));
        var attack = TacticalBasicAttack.For(bruiser);
        var baseDamage = TacticalBasicAttack.DamageAgainst(bruiser,mina);
        var heroBefore = hero.CurrentVitality;
        var minaBefore = mina.CurrentVitality;
        var resolver = new CombatSkillEffectResolver();
        resolver.Resolve(fight, bruiser, attack, [mina]);
        (heroBefore - hero.CurrentVitality).Should().Be((int)Math.Round(baseDamage * .15m, MidpointRounding.AwayFromZero));
        (minaBefore - mina.CurrentVitality).Should().Be((int)Math.Round(baseDamage * .75m, MidpointRounding.AwayFromZero));
        hero.StatusEffects.Should().Contain(s => s.Key == TacticalCombat.SteadfastGuardKey && s.Magnitude == 25);
    }

    private static (TacticalCombat Combat, Combatant Porteur, Combatant Mina, Combatant Mane, Combatant Archer,
        Combatant Bruiser, CombatantSkill Arrow, CombatantSkill Claw, CombatantSkill Magic) PrototypeFight(params string[] build)
    {
        var (_, hero, mina, mane, archer, bruiser, arrow, claw, magic) = RowTwoFight();
        var fight = Make([(hero, SideBattleRank.Front), (mina, SideBattleRank.Middle), (mane, SideBattleRank.Back)],
            [(archer, SideBattleRank.Front), (bruiser, SideBattleRank.Front)],
            talents: HeroTalentTrees.CounterGuardFor(build));
        return (fight, hero, mina, mane, archer, bruiser, arrow, claw, magic);
    }
}
