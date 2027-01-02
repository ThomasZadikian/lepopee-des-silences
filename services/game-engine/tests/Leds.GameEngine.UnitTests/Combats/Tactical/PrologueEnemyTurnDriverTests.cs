using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class PrologueEnemyTurnDriverTests
{
    [Fact]
    public void BurningAuraPrecedesAndDoesNotReplaceFlameBreath()
    {
        var salamander = PrologueEnemySkills.Salamander();
        var survivor = Hero("survivor", 100);
        var fragile = Hero("fragile", 1);
        var combat = Battle(salamander, [survivor, fragile]);
        var result = Driver().PlayWhileEnemyHasInitiative(combat);

        var casts = result.Events.Where(e => e.Kind == TacticalCombatEventDto.SkillKind).ToArray();
        casts.Select(e => e.SkillKey).Should().Equal(PrologueEnemySkills.BurningAura, PrologueEnemySkills.FlameBreath);
        casts[0].Automatic.Should().BeTrue();
        casts[0].Visual.Should().Be("heat-wave");
        casts[0].Impacts.Single(i => i.CombatantId == survivor.Id.Value).VitalityDelta.Should().Be(4);
        casts[0].Impacts.Single(i => i.CombatantId == fragile.Id.Value).Defeated.Should().BeTrue();
        casts[1].Automatic.Should().BeFalse();
        casts[1].ThreatenedTargetIds.Should().Equal(survivor.Id.Value);
        casts[1].Impacts.Should().NotContain(i => i.CombatantId == fragile.Id.Value);
        combat.Status.Should().Be(CombatStatus.Active);
        combat.ActiveCombatantId.Should().Be(survivor.Id.Value);
    }

    [Fact]
    public void LethalBurningAuraEndsBattleBeforeAnyActiveCast()
    {
        var salamander = PrologueEnemySkills.Salamander();
        var ally = Hero("fragile", 1);
        var combat = Battle(salamander, [ally]);
        var result = Driver().PlayWhileEnemyHasInitiative(combat);
        ally.IsDefeated.Should().BeTrue();
        combat.Status.Should().Be(CombatStatus.Failed);
        result.Events.Where(e => e.Kind == TacticalCombatEventDto.SkillKind).Should().ContainSingle()
            .Which.SkillKey.Should().Be(PrologueEnemySkills.BurningAura);
        result.LogEntries.Should().Contain(entry => entry.Type == "PassiveDamage");
    }

    [Fact]
    public void WatcherUsesItsOwnDisappearanceThenRespectsCooldown()
    {
        var watcher = PrologueEnemySkills.Watcher();
        var ally = Hero("survivor", 100);
        var combat = Battle(watcher, [ally]);
        var driver = Driver();
        var first = driver.PlayWhileEnemyHasInitiative(combat);
        first.Events.Where(e => e.Kind == TacticalCombatEventDto.SkillKind).Should().ContainSingle()
            .Which.SkillKey.Should().Be(PrologueEnemySkills.Disappear);
        PrologueEnemySkills.IsDisappeared(watcher).Should().BeTrue();
        combat.ActiveCombatantId.Should().Be(ally.Id.Value);
        combat.AdvanceToNextCombatant();
        var second = driver.PlayWhileEnemyHasInitiative(combat);
        second.Events.Where(e => e.Kind == TacticalCombatEventDto.SkillKind).Should().ContainSingle()
            .Which.SkillKey.Should().NotBe(PrologueEnemySkills.Disappear);
    }

    [Fact]
    public void ScriptedRankChangeProducesAMoveNotAnUnrelatedAttack()
    {
        var watcher = PrologueEnemySkills.Watcher();
        var ally = Hero("survivor", 100);
        var combat = Battle(watcher, [ally]);
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [],
            (_, _) => SideBattleRank.Middle);
        var result = driver.PlayWhileEnemyHasInitiative(combat);
        result.Events.Should().ContainSingle(e => e.Kind == TacticalCombatEventDto.MoveKind)
            .Which.Rank.Should().Be("middle");
        result.Events.Should().NotContain(e => e.Kind == TacticalCombatEventDto.SkillKind);
        combat.RankOf(watcher).Should().Be(SideBattleRank.Middle);
        ally.CurrentVitality.Should().Be(100);
    }

    private static Combatant Hero(string key, int hp) => Combatant.Create(CombatantId.New(), $"player.{key}", key, CombatantSide.Player, "Guard", hp, hp, 0, 0, 0, 0, speed: 6);

    private static TacticalEnemyTurnDriver Driver() =>
        new(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);

    private static TacticalCombat Battle(Combatant actor, Combatant[] allies) => TacticalCombat.Create(
        CombatId.New(), RunId.New(), RoomId.New(), NodeId.New(),
        allies.Select((ally, index) => (ally, new SideBattlePosition(SideBattleRank.Front, index))).ToArray(),
        [(actor, new SideBattlePosition(SideBattleRank.Front, 0))], DateTime.UtcNow,
        emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
}
