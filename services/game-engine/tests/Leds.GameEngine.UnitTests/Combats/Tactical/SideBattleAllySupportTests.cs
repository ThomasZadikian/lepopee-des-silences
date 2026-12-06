using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void AllySupportUsesRanksAndSlotTiebreakerAndNeverBecomesAFifthTurn()
    {
        var rear = Ally("rear", "Mina", "Support", 40, speed: 20);
        var first = Ally("guard", "Porteur", "Guard", 40, speed: 10);
        var second = Ally("other", "Iris", "Guard", 40, speed: 8);
        var middle = Ally("mid", "Scribe", "Support", 40, speed: 6);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 40, speed: 15);
        var combat = Make([(rear, SideBattleRank.Back), (first, SideBattleRank.Front),
                (second, SideBattleRank.Front), (middle, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], allySupport: true);

        var projected = TacticalCombatRuntimeDto.FromDomain(combat).AllySupport!;
        projected.RemainingUses.Should().Be(1);
        projected.LegalTargets.Should().BeEquivalentTo(new AllySupportTargetDto[]
        {
            new(rear.Id.Value, first.Id.Value, first.DisplayName),
            new(middle.Id.Value, first.Id.Value, first.DisplayName),
        });

        var invalid = () => combat.CallAllySupport(rear.Id.Value, first.Id.Value);
        invalid.Should().Throw<DomainException>();
        combat.AllySupportUsed.Should().BeFalse();
        combat.TurnStateOf(rear.Id.Value).HasActed.Should().BeFalse();

        combat.CallAllySupport(rear.Id.Value, rear.Id.Value);
        combat.AllySupportUsed.Should().BeTrue();
        combat.TurnStateOf(rear.Id.Value).HasActed.Should().BeTrue();
        combat.InitiativeOrder.Should().HaveCount(5);
        combat.Allies.Should().HaveCount(4);
        var repeat = () => combat.CallAllySupport(rear.Id.Value, rear.Id.Value);
        repeat.Should().Throw<DomainException>().WithMessage("*déjà intervenue*");
    }

    [Fact]
    public void GuardAndInterceptionPersistAndOnlyLandedPhysicalDamageConsumesIt()
    {
        var rear = Ally("rear", "Mina", "Support", 100, speed: 10);
        var front = Ally("front", "Porteur", "Guard", 100, speed: 20);
        var strike = Skill("test.ally.redirect.strike", "Physical");
        var spell = Skill("test.ally.redirect.magic", "Magic");
        var enemy = Combatant.CreateEnemy("enemy", "Sentinelle", "Guard", 100, [strike, spell], speed: 15);
        enemy.ApplyEquipmentCombatModifiers(10, 0, 0);
        front.GainGuard(10);
        var original = Make([(front, SideBattleRank.Front), (rear, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], allySupport: true);
        original.CallAllySupport(front.Id.Value, rear.Id.Value);
        original.MarkOnceSkillUsed("equipment:opaque-key");
        original.AdvanceToNextCombatant();

        var combat = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(original, original.RunId.Value),
            original.EmotionalAffinityMatrix);
        combat.UsedOnceSkillKeys.Should().Equal("equipment:opaque-key");
        combat.AllySupportUsed.Should().BeTrue();
        combat.ActiveInterception.Should().Be(new TacticalCombat.Interception(rear.Id.Value, front.Id.Value));
        var protector = combat.Allies.Single(ally => ally.Id == front.Id);
        var protectedAlly = combat.Allies.Single(ally => ally.Id == rear.Id);
        var attacker = combat.Enemies.Single();
        var effects = new CombatSkillEffectResolver();

        attacker.ApplyEquipmentCombatModifiers(-100, 0, 0);
        effects.Resolve(combat, attacker, strike, [protectedAlly]).LogEntries.Should()
            .Contain(entry => entry.Type == "AttackMissed");
        combat.ActiveInterception.Should().NotBeNull();
        attacker.ApplyEquipmentCombatModifiers(10, 0, 0);

        effects.Resolve(combat, attacker, spell, [protectedAlly]).AllyRedirects.Should().BeNull();
        var afterMagic = protectedAlly.CurrentVitality;
        afterMagic.Should().BeLessThan(100);
        combat.ActiveInterception.Should().NotBeNull();

        var hit = effects.Resolve(combat, attacker, strike, [protectedAlly]);
        hit.AllyRedirects.Should().ContainSingle()
            .Which.Should().Be(new AllyRedirectDto(rear.Id.Value, front.Id.Value));
        protectedAlly.CurrentVitality.Should().Be(afterMagic);
        protector.Guard.Should().BeLessThan(10);
        combat.ActiveInterception.Should().BeNull();
    }

    [Fact]
    public async Task AllyActionChecksOwnershipAndExpiredWardCannotSurviveTargetActivation()
    {
        var front = Ally("front", "Porteur", "Guard", 45, speed: 20);
        var rear = Ally("rear", "Mina", "Support", 45, speed: 15);
        var enemy = Combatant.CreateEnemy("enemy", "Sentinelle", "Guard", 45, speed: 1);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(front, SideBattleRank.Front), (rear, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], run: run, allySupport: true);
        var handler = new CallAllySupportCommandHandler(RepositoryWith(run), EmptyDriver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>());
        await FluentActions.Awaiting(() => handler.Handle(
            new(run.Id.Value, Guid.NewGuid(), front.Id.Value, rear.Id.Value), default))
            .Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => handler.Handle(
            new(run.Id.Value, run.PlayerId, rear.Id.Value, rear.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
        combat.AllySupportUsed.Should().BeFalse();

        var reply = await handler.Handle(new(run.Id.Value, run.PlayerId, front.Id.Value, rear.Id.Value), default);
        reply.Events.Should().ContainSingle().Which.Kind.Should().Be(TacticalCombatEventDto.AllyKind);
        reply.Combat.ActiveCombatantId.Should().Be(rear.Id.Value);
        reply.Combat.AllySupport!.RemainingUses.Should().Be(0);
        reply.Combat.AllySupport.ActiveProtection.Should().BeNull();
    }

    [Fact]
    public void GuardFallsWhenProtectorLeavesItsForwardRankOrIsDefeated()
    {
        var rear = Ally("rear", "Mina", "Support", 40, speed: 10);
        var front = Ally("front", "Porteur", "Guard", 40, speed: 20);
        var caster = Ally("caller", "Scribe", "Support", 40, speed: 30);
        var enemy = Combatant.CreateEnemy("enemy", "Sentinelle", "Guard", 40, speed: 1);
        var combat = Make([(rear, SideBattleRank.Middle), (front, SideBattleRank.Front), (caster, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], allySupport: true);

        combat.CallAllySupport(caster.Id.Value, rear.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.MoveActiveCombatantToRank(SideBattleRank.Middle);
        combat.ActiveInterception.Should().BeNull();

        var newCombat = Make([(rear, SideBattleRank.Middle), (front, SideBattleRank.Front), (caster, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], allySupport: true);
        newCombat.CallAllySupport(caster.Id.Value, rear.Id.Value);
        front.ApplyVitalityDamage(front.CurrentVitality);
        newCombat.OnCombatantDefeated(front.Id.Value);
        newCombat.ActiveInterception.Should().BeNull();
    }
}
