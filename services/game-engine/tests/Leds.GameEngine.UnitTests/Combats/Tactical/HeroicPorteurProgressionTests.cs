using FluentAssertions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData(0, 7, 60)]
    [InlineData(1, 8, 70)]
    [InlineData(2, 9, 80)]
    [InlineData(10, 17, 160)]
    public void HeroicRankAddsTenPointsToStartingStatsPerUnlockedRank(int points, int expectedLevel, int expectedStatBonus)
    {
        var tree = HeroTalentTrees.For("character.player.self")!;
        var keys = tree.Branches[0].Talents.Select(n => n.Key).Append(tree.Capstone!.Key)
            .Concat(Enumerable.Range(1, points).Select(i => $"porteur.heroic.{i}")).ToArray();
        var porteur = ModifierTestPorteur();
        var baseAttack = porteur.EffectiveAttackPower;
        var enemy = Combatant.CreateEnemy("test.heroic", "Ennemi", "Guard", 300, [], speed: 8);
        var battle = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)],
            talents: HeroTalentTrees.CounterGuardFor(tree.ValidateSelection(keys)));
        battle.PorteurTalentProgression.Level.Should().Be(expectedLevel);
        battle.PorteurTalentProgression.StatBonusPercent.Should().Be(expectedStatBonus);
        porteur.EffectiveAttackPower.Should().Be(baseAttack * (100 + expectedStatBonus) / 100);
        var skip = () => tree.ValidateSelection([.. tree.Branches[0].Talents.Select(n => n.Key), tree.Capstone!.Key, "porteur.heroic.2"]);
        skip.Should().Throw<ConflictException>();
    }

    private static CounterGuardTalents HeroicBuild(int points, int branch = 0)
    {
        var tree = HeroTalentTrees.For("character.player.self")!;
        return HeroTalentTrees.CounterGuardFor(tree.Branches[branch].Talents.Select(n => n.Key).Append(tree.Capstone!.Key)
            .Concat(Enumerable.Range(1, points).Select(i => $"porteur.heroic.{i}")));
    }

    [Fact]
    public void MobileGuardMovesAndArmsWithOneActionAndNoAllySpecified()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("heroic.ally", "Mina", "Support", 150, speed: 5);
        var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", 300, [], speed: 8);
        var battle = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: HeroicBuild(2));
        battle.ArmCounterGuard(porteur.Id.Value, destination: SideBattleRank.Back);
        battle.RankOf(porteur).Should().Be(SideBattleRank.Back);
        battle.CounterGuardProtectorId.Should().Be(porteur.Id.Value);
        battle.CounterGuardProtectedId.Should().BeNull();
        battle.TurnStateOf(porteur.Id.Value).HasActed.Should().BeTrue();
        var repeat = () => battle.ArmCounterGuard(porteur.Id.Value, destination: SideBattleRank.Front);
        repeat.Should().Throw<DomainException>();
    }

    [Fact]
    public void LastBreathKeepsThePorteurAtOneOnlyOnFirstLethalInterceptionAcrossReload()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("heroic.ally", "Mina", "Support", 200, speed: 5);
        var magic = ModifierAttack("heroic.magic", 350, "Magic", "ranged");
        var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", 1000, [magic],
            speed: 10, attackPower: 120);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var battle = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: HeroicBuild(3));
        porteur.ApplyVitalityDamage(porteur.CurrentVitality - 40);
        battle.ArmCounterGuard(porteur.Id.Value);
        var resolver = new CombatSkillEffectResolver();
        var first = resolver.Resolve(battle, enemy, magic, [ally]);
        first.LogEntries.Should().Contain(entry => entry.Type == "HeroicLastBreath");
        porteur.CurrentVitality.Should().Be(1);
        var saved = TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value);
        battle = TacticalCombatPersistenceMapper.ToDomain(saved, battle.EmotionalAffinityMatrix);
        porteur = battle.CounterGuardPorteur!;
        battle.TrySaveHeroicLastBreath(porteur, 500).Should().BeFalse();
    }

    [Fact]
    public void BastionBlocksOneForcedMoveButAllowsVoluntaryMove()
    {
        var porteur = ModifierTestPorteur();
        var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", 300, [], speed: 8);
        var battle = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)], talents: HeroicBuild(5, 2));
        battle.ApplyLastBastion(porteur);
        battle.PlateauReversPush(porteur).Should().BeNull();
        battle.RankOf(porteur).Should().Be(SideBattleRank.Front);
        battle.PlateauReversPush(porteur).Should().NotBeNull();
        battle.MoveActiveCombatantToRank(SideBattleRank.Back);
        battle.RankOf(porteur).Should().Be(SideBattleRank.Back);
    }

    [Fact]
    public void HeroicLeapOnlyAvoidsNewExposureWhenItKnocksAnEnemyOut()
    {
        void Test(bool fragile)
        {
            var porteur = ModifierTestPorteur();
            var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", fragile ? 1 : 1000, [],
                speed: 8, defense: 5);
            var battle = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Back)], talents: HeroicBuild(5));
            var bond = porteur.Skills.Single(skill => skill.Key == TacticalCombat.RankWideLeapSkillKey);
            var impact = new CombatSkillEffectResolver().Resolve(battle, porteur, bond, [enemy]);
            enemy.IsDefeated.Should().Be(fragile);
            porteur.StatusEffects.Any(status => status.Key == TacticalCombat.LeapingStrikeExposureKey).Should().Be(!fragile);
            impact.LogEntries.Any(entry => entry.Type == "HeroicLanding").Should().Be(fragile);
        }
        Test(false);
        Test(true);
    }

    [Fact]
    public void HeroicFlurryChipsOnlyTheGuardOnTheThirdImpact()
    {
        var porteur = ModifierTestPorteur();
        var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", 1000, [], speed: 8, defense: 60);
        var battle = Make([(porteur, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)], talents: HeroicBuild(5, 1));
        enemy.GainGuard(250);
        var rafale = porteur.Skills.Single(skill => skill.Key == TacticalCombat.FlurrySkillKey);
        var result = new CombatSkillEffectResolver().Resolve(battle, porteur, rafale, [enemy]);
        result.PrimaryEvents.Should().HaveCount(3);
        result.PrimaryEvents![0].HeroicCues.Should().BeNull();
        result.PrimaryEvents[1].HeroicCues.Should().BeNull();
        result.PrimaryEvents[2].HeroicCues.Should().ContainSingle(cue => cue.Key == "HeroicFlurry");
        enemy.CurrentVitality.Should().Be(1000);
    }

    [Fact]
    public void TamedFrenzyAndSecondWindReadActualStanceAndAtRiskAlly()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("heroic.ally", "Mina", "Support", 200, speed: 5);
        var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", 1000, [], speed: 8);
        var battle = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: HeroicBuild(7, 1));
        battle.ApplyFrenzy(porteur);
        var frenzy = porteur.StatusEffects.Single(status => status.Key == TacticalCombat.FrenzyKey);
        var expiry = frenzy.ExpiresAtTick;
        battle.CounterGuardDamageMultiplier(porteur).Should().Be(1.125m);
        battle.ArmCounterGuard(porteur.Id.Value);
        battle.CounterGuardDamageMultiplier(porteur).Should().Be(1.05m);
        battle.TryExtendFrenzyFromInterception(porteur, ally).Should().BeFalse();
        ally.ApplyVitalityDamage(ally.CurrentVitality - 1);
        battle.TryExtendFrenzyFromInterception(porteur, ally).Should().BeTrue();
        frenzy.ExpiresAtTick.Should().Be(expiry + CombatTime.TicksPerTurn);
        battle.TryExtendFrenzyFromInterception(porteur, ally).Should().BeFalse();
    }

    [Fact]
    public void HeroicSweepPushesLivingTargetsAndGivesGuardOnceOnKnockout()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("heroic.ally", "Mina", "Support", 300, speed: 5);
        var melee = ModifierAttack("heroic.hit", 40, "Physical", "melee");
        var attacker = Combatant.CreateEnemy("heroic.attacker", "Attaquant", "Guard", 900, [melee], speed: 12);
        var frail = Combatant.CreateEnemy("heroic.frail", "Acolyte", "Guard", 1, [], speed: 9);
        var outsider = Combatant.CreateEnemy("heroic.other", "Autre", "Guard", 900, [], speed: 7);
        attacker.ApplyEquipmentCombatModifiers(100, 0, 0);
        var battle = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(attacker, SideBattleRank.Middle), (frail, SideBattleRank.Middle), (outsider, SideBattleRank.Front)],
            talents: HeroicBuild(10, 1));
        var porteurGuard = porteur.Guard;
        var allyGuard = ally.Guard;
        battle.ApplyFrenzy(porteur);
        battle.PrepareLastOath(porteur);
        var reaction = new CombatSkillEffectResolver().Resolve(battle, attacker, melee, [ally]);
        var events = reaction.FollowUpEvents!;
        events.Count(evt => evt.SkillKey == TacticalCombat.LastOathRiposteKey).Should().Be(1);
        events.SelectMany(evt => evt.HeroicCues ?? []).Count(cue => cue.Key == "HeroicReprise").Should().Be(1);
        battle.RankOf(attacker).Should().Be(SideBattleRank.Back);
        battle.RankOf(outsider).Should().Be(SideBattleRank.Front);
        frail.IsDefeated.Should().BeTrue();
        porteur.Guard.Should().Be(porteurGuard + 5);
        ally.Guard.Should().Be(allyGuard + 8);
    }

    [Fact]
    public void UnusedLastOathAtRankNineGrantsTenPercentOnceAtNextTurn()
    {
        var porteur = ModifierTestPorteur();
        var ally = Ally("heroic.ally", "Mina", "Support", 200, speed: 5);
        var enemy = Combatant.CreateEnemy("heroic.enemy", "Ennemi", "Guard", 300, [], speed: 8);
        var battle = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: HeroicBuild(9));
        battle.ApplyFrenzy(porteur);
        battle.PrepareLastOath(porteur);
        battle.MarkActiveCombatantActed();
        for (var turn = 0; turn < 3; turn++) battle.AdvanceToNextCombatant();
        battle.CounterGuardResolveMultiplier(porteur).Should().Be(1.10m);
        battle.CounterGuardProtectorId.Should().BeNull();
        for (var turn = 0; turn < 3; turn++) battle.AdvanceToNextCombatant();
        battle.CounterGuardResolveMultiplier(porteur).Should().Be(1.10m);
    }
}
