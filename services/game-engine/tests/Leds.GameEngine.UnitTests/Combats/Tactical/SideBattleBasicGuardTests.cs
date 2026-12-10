using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public async Task NativeGuardWithoutLearnedSpellsUsesAnActionButNoResourcesAndOnlyTargetsTheCaster()
    {
        var hero = Combatant.Create(CombatantId.New(), "hero", "Héros", CombatantSide.Player,
            "Fighter", 100, 100, 0, 0, 0, 0, [], attackPower: 12, speed: 20);
        var target = Combatant.CreateEnemy("enemy", "Adversaire", "Guard", 100, speed: 1);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front)], [(target, SideBattleRank.Front)], run: run);
        hero.ApplyStatusEffect(CombatStatusEffect.Create("test.tax", "Taxe", StatusEffectKind.StatModifier,
            0, 0, magnitude: 30, stat: CombatStat.FlatManaCostBonus, isPermanent: true));

        var projected = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().BasicGuard;
        projected.Should().NotBeNull().And.BeEquivalentTo(new
        {
            Key = "action.basic.guard",
            EffectiveManaCost = 0,
            LegalTargetIds = new[] { hero.Id.Value },
        }, options => options.ExcludingMissingMembers());

        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var response = await handler.Handle(new(run.Id.Value, "action.basic.guard", target.Id.Value,
            ConfirmVitalitySacrifice: false, ActorId: hero.Id.Value), default);

        var guard = response.Events.Should().ContainSingle().Which;
        (guard.SkillKey, guard.SkillName, guard.TargetId).Should().Be(("action.basic.guard", "Garde", hero.Id.Value));
        guard.Impacts.Should().ContainSingle(impact => impact.CombatantId == hero.Id.Value)
            .Which.GuardGranted.Should().Be(5);
        hero.Guard.Should().Be(5);
        target.Guard.Should().Be(0);
        hero.Mana.Should().Be(0);
        hero.CurrentVitality.Should().Be(100);
        combat.TurnStateOf(hero.Id.Value).HasActed.Should().BeTrue();
        hero.Skills.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3, false)]
    public void EnemyMaySelectNativeGuardWhenBlockedFromAttackingButDoesNotReapplyAnExistingGuard(
        int startingGuard, bool shouldGuard)
    {
        var hero = Ally("hero", "Héros", "Fighter", 100, [], speed: 1);
        var enemy = Combatant.CreateEnemy("enemy", "Adversaire", "Guard", 100,
            startingGuard: startingGuard, attackPower: 15, speed: 20);
        var combat = Make([(hero, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)], tapisPropreEnabled: true);
        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);

        result.Events.Count(evt => evt.SkillKey == "action.basic.guard").Should().Be(shouldGuard ? 1 : 0);
        if (shouldGuard)
        {
            var guard = result.Events.Single(evt => evt.SkillKey == "action.basic.guard");
            guard.ThreatenedTargetIds.Should().BeNull();
            guard.Impacts.Should().ContainSingle().Which.GuardGranted.Should().Be(5);
        }
        enemy.Guard.Should().Be(shouldGuard ? 5 : startingGuard);
        enemy.Skills.Should().BeEmpty();
    }
}
