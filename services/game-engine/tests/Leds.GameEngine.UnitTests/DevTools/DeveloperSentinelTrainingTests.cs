using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class DeveloperSentinelTrainingTests
{
    [Theory]
    [InlineData("bastion", TacticalCombat.SentinelBastion, TacticalCombat.SentinelAssiseKey)]
    [InlineData("sommation", TacticalCombat.SentinelSommation, TacticalCombat.SentinelWaveKey)]
    [InlineData("verdict", TacticalCombat.SentinelVerdict, TacticalCombat.SentinelLintelKey)]
    public void MaximumLevelUsesExactlyOneBranchAndThreeSpells(string branch, string branchName, string technique)
    {
        var beginner = DeveloperSentinelTraining.Create(1, null, "Common");
        beginner.EnemyTalents!.BranchName.Should().BeNull();
        beginner.Skills.Select(skill => skill.Key).Should().Equal(TacticalCombat.SentinelSealKey);
        beginner.MaxVitality.Should().Be(105);
        beginner.NaturalEmotionalType.Should().Be(EmotionalType.Effroi);

        var advanced = DeveloperSentinelTraining.Create(7, branch, "Legendary");
        advanced.MaxVitality.Should().Be(226);
        advanced.EnemyTalents!.BranchName.Should().Be(branchName);
        advanced.EnemyTalents.Progression.Level.Should().Be(7);
        advanced.Skills.Select(skill => skill.Key).Should().Equal(TacticalCombat.SentinelSealKey, technique, TacticalCombat.SentinelGateKey);
    }

    [Fact]
    public void SealIsAnnouncedThenEvadedViaTheSafeRankAcrossReload()
    {
        var sentinel = DeveloperSentinelTraining.Create(3, "sommation", "Common");
        var fight = Fight(sentinel);
        StartSentinelTurn(fight);
        var driver = Driver();

        var prepared = driver.PlayWhileEnemyHasInitiative(fight).Events.Should()
            .ContainSingle(entry => entry.SkillKey == TacticalCombat.SentinelSealKey).Subject;
        prepared.SentinelSeal.Should().NotBeNull();
        prepared.SentinelSeal!.CasterId.Should().Be(sentinel.Id.Value);
        prepared.SentinelSeal.Ranks.Should().Equal("front");
        prepared.SentinelSeal.SafeRank.Should().Be("middle");
        prepared.GroundRanks.Should().BeNull("preparation never displays an impact");
        fight.Allies.Should().OnlyContain(hero => hero.CurrentVitality == hero.MaxVitality);

        var saved = TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value);
        var resumed = TacticalCombatPersistenceMapper.ToDomain(saved, fight.EmotionalAffinityMatrix);
        var preview = resumed.ActiveSentinelSeals.Should().ContainSingle().Subject;
        preview.Ranks.Should().Equal(SideBattleRank.Front);
        preview.SafeRank.Should().Be(SideBattleRank.Middle);

        var mover = resumed.Allies.Single(hero => resumed.RankOf(hero) == SideBattleRank.Front);
        for (var index = 0; index < resumed.Allies.Count && resumed.ActiveCombatantId != mover.Id.Value; index++)
        {
            resumed.ActiveCombatantId.Should().NotBe(sentinel.Id.Value, "le héros peut réagir avant l’impact");
            resumed.AdvanceToNextCombatant();
        }
        resumed.ActiveCombatantId.Should().Be(mover.Id.Value);
        resumed.MoveActiveCombatantToRank(SideBattleRank.Middle);
        mover.Guard.Should().Be(3);
        StartSentinelTurn(resumed);
        var release = driver.PlayWhileEnemyHasInitiative(resumed);
        var impact = release.Events.Should()
            .ContainSingle(entry => entry.SkillKey == TacticalCombat.SentinelSealImpactKey && entry.Automatic).Subject;
        impact.GroundRanks.Should().Equal(new[] { "front" }, "the impact still cracks the floor when every hero moves away");
        impact.SentinelSeal.Should().BeNull("the release does not create a new pending seal");
        impact.Impacts.Should().NotContain(target => target.VitalityDelta > 0 || target.GuardAbsorbed > 0);
        release.LogEntries.Should().ContainSingle(entry => entry.Type == "SentinelSealEvaded");
        resumed.ActiveSentinelSeals.Should().BeEmpty();
    }

    [Fact]
    public void GateMarksTwoRanksLeavesTheThirdSafeAndDoesNotTriggerSealTalents()
    {
        var sentinel = DeveloperSentinelTraining.Create(7, "bastion", "Common");
        var fight = Fight(sentinel);
        sentinel.ApplyDamage(sentinel.Guard);
        var preview = fight.PrepareSentinelSeal(sentinel, SideBattleRank.Front, gate: true);
        preview.Ranks.Should().Equal(SideBattleRank.Front, SideBattleRank.Middle);
        preview.SafeRank.Should().Be(SideBattleRank.Back);
        sentinel.Guard.Should().Be(0);
        fight.NotifySentinelGuardBreak(fight.Allies.ElementAt(0), sentinel, 1).Should().BeFalse();
        var release = fight.TakeSentinelSeal(sentinel)!;
        release.Ranks.Should().Equal(SideBattleRank.Front, SideBattleRank.Middle);
        release.IsGate.Should().BeTrue();
        release.Weakened.Should().BeFalse("la Dernière Porte ne cumule pas les passifs du Sceau");
    }

    [Fact]
    public void GatePlaybackReportsBothExactRanksForPreparationAndRelease()
    {
        var sentinel = DeveloperSentinelTraining.Create(7, "verdict", "Common");
        var fight = Fight(sentinel);
        StartSentinelTurn(fight);
        var driver = Driver();

        var preparation = driver.PlayWhileEnemyHasInitiative(fight).Events.Should()
            .ContainSingle(entry => entry.SkillKey == TacticalCombat.SentinelGateKey).Subject;
        preparation.SentinelSeal.Should().NotBeNull();
        preparation.SentinelSeal!.CasterId.Should().Be(sentinel.Id.Value);
        preparation.SentinelSeal.Ranks.Should().Equal("front", "middle");
        preparation.SentinelSeal.SafeRank.Should().Be("back");

        StartSentinelTurn(fight);
        var impact = driver.PlayWhileEnemyHasInitiative(fight).Events.Should()
            .ContainSingle(entry => entry.SkillKey == TacticalCombat.SentinelGateImpactKey && entry.Automatic).Subject;
        impact.GroundRanks.Should().Equal("front", "middle");
        impact.SentinelSeal.Should().BeNull();
    }

    [Fact]
    public void BreakingBastionGuardOnceWeakensItsPendingSeal()
    {
        var sentinel = DeveloperSentinelTraining.Create(6, "bastion", "Common");
        var fight = Fight(sentinel);
        sentinel.ApplyDamage(sentinel.Guard);
        fight.PrepareSentinelSeal(sentinel, SideBattleRank.Front, gate: false);
        sentinel.Guard.Should().Be(4);
        sentinel.ApplyDamage(4);
        fight.NotifySentinelGuardBreak(fight.Allies.ElementAt(0), sentinel, 4).Should().BeTrue();
        fight.NotifySentinelGuardBreak(fight.Allies.ElementAt(0), sentinel, 4).Should().BeFalse();
        fight.TakeSentinelSeal(sentinel)!.Weakened.Should().BeTrue();
    }

    [Fact]
    public void VerdictFollowsActualDamageLeaderAndConsumesTheNextSealDiscount()
    {
        var sentinel = DeveloperSentinelTraining.Create(6, "verdict", "Common");
        var fight = Fight(sentinel);
        var leader = fight.Allies.Single(hero => fight.RankOf(hero) == SideBattleRank.Back);
        fight.RecordSentinelDamage(leader, 30);
        fight.ResolveSentinelEmptySeal(sentinel);
        var next = DeveloperSentinelTraining.Candidates(fight, sentinel).First();
        next.Target.Should().Be(leader);
        next.Skill.ManaCost.Should().Be(6);
        fight.PrepareSentinelSeal(sentinel, SideBattleRank.Back, gate: false);
        TacticalCombat.SentinelSealManaCost(sentinel).Should().Be(12);
    }

    private static TacticalEnemyTurnDriver Driver() =>
        new(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);

    private static void StartSentinelTurn(TacticalCombat fight)
    {
        var turn = fight.Enemies.Single().Id.Value;
        for (var index = 0; index < 8 && fight.ActiveCombatantId != turn; index++)
            fight.AdvanceToNextCombatant();
        fight.ActiveCombatantId.Should().Be(turn);
    }

    private static TacticalCombat Fight(Combatant sentinel)
    {
        var run = TestGameEngineFactory.CreateRun();
        return TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoom.Id, run.CurrentRoom.Nodes.First().Id,
            [(Hero("avant", 22), new(SideBattleRank.Front, 0)),
                (Hero("milieu", 21), new(SideBattleRank.Middle, 1)), (Hero("arrière", 20), new(SideBattleRank.Back, 2))],
            [(sentinel, new(SideBattleRank.Front, 0))], DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
    }

    private static Combatant Hero(string label, int speed) => Combatant.Create(CombatantId.New(), $"test.hero.{label}", label,
        CombatantSide.Player, "Guard", 600, 600, 0, 0, 25, 0, defense: 8, speed: speed);
}
