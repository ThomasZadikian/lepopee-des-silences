using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Microsoft.Extensions.Logging;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public async Task FleeRejectsStaleActorsAndResolvesTheNodeWithoutAReward()
    {
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 30);
        var companion = Ally("ally", "Companion", "Fighter", 30, speed: 10);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var run = TestGameEngineFactory.CreateRun();
        var node = run.CurrentRoom.Nodes.First(node => node.EventType == NodeEventType.Combat);
        run.SelectNode(node.Id.Value);
        var combat = Make([(hero, SideBattleRank.Back), (companion, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], canFlee: true, run: run);
        hero.ApplyVitalityDamage(7);
        var repo = RepositoryWith(run);
        var handler = new FleeSideBattleCommandHandler(repo, Mock.Of<IClock>());

        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, companion.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
        combat.CanFlee.Should().BeTrue();
        run.HasActiveCombat.Should().BeTrue();

        var response = await handler.Handle(new(run.Id.Value, hero.Id.Value), default);

        response.Combat.Status.Should().Be(nameof(CombatStatus.Escaped));
        response.Combat.CanFlee.Should().BeFalse();
        response.Combat.Allies.Single(ally => ally.Combatant.Id == hero.Id.Value).Rank.Should().Be("back");
        response.Events.Should().BeEmpty();
        response.LogEntries.Should().ContainSingle(entry => entry.ActorId == hero.Id.Value);
        run.ActiveTacticalCombat.Should().BeNull();
        run.HasPendingRewardOffer.Should().BeFalse();
        run.PlayerState.CurrentVitality.Should().Be(hero.CurrentVitality);
        node.State.Should().Be(NodeState.Resolved);
        Mock.Get(repo).Verify(repository => repository.UpdateAsync(run, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RankMoveRejectsStaleActorAndUnchangedRankWithoutConsumingActivation()
    {
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 30);
        var companion = Ally("companion", "Companion", "Support", 30, speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], run: run);
        var driver = new Mock<ITacticalEnemyTurnDriver>(MockBehavior.Strict);
        var handler = new MoveSideBattleRankCommandHandler(RepositoryWith(run), driver.Object,
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>());

        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, "back", companion.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, "front", hero.Id.Value), default))
            .Should().ThrowAsync<DomainException>();
        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, "unknown", hero.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();

        combat.RankOf(hero).Should().Be(SideBattleRank.Front);
        combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        combat.TurnStateOf(hero.Id.Value).HasActed.Should().BeFalse();
        driver.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task NonLethalEnemyHitAfterRankMoveIsShownAfterTheMoveAndGuardLossIsSeparateFromVitalityLoss()
    {
        var attack = Skill("test.enemy.attack", "Magic");
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 30);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, [attack], speed: 20);
        hero.GainGuard(4);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)], run: run);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        effects.Setup(resolver => resolver.Resolve(combat, enemy, attack,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.Single() == hero)))
            .Callback(() => hero.ApplyDamage(7))
            .Returns(new CombatSkillEffectResolution([]));
        var clock = Mock.Of<IClock>();
        var handler = new MoveSideBattleRankCommandHandler(RepositoryWith(run),
            new TacticalEnemyTurnDriver(effects.Object, clock, []), Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), clock);

        var result = await handler.Handle(new(run.Id.Value, "back", hero.Id.Value), default);

        result.Events.Should().SatisfyRespectively(
            movement =>
            {
                movement.Kind.Should().Be(TacticalCombatEventDto.MoveKind);
                movement.ActorId.Should().Be(hero.Id.Value);
                movement.PreviousRank.Should().Be("front");
                movement.Rank.Should().Be("back");
            },
            turn => turn.Should().Match<TacticalCombatEventDto>(
                cue => cue.Kind == TacticalCombatEventDto.TurnKind && cue.ActorId == enemy.Id.Value),
            hit =>
            {
                hit.ActorId.Should().Be(enemy.Id.Value);
                hit.SkillKey.Should().Be(attack.Key);
                var impact = hit.Impacts.Should().ContainSingle().Which;
                impact.CombatantId.Should().Be(hero.Id.Value);
                impact.Should().Be(new TacticalImpactDto(hero.Id.Value, 3, false,
                    GuardAbsorbed: 4));
            });
        result.Combat.Status.Should().Be(nameof(CombatStatus.Active));
        result.Combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        combat.RoundNumber.Should().Be(2);
        combat.TurnStateOf(hero.Id.Value).HasActed.Should().BeFalse();
        hero.CurrentVitality.Should().Be(27);
        effects.VerifyAll();
    }

    [Fact]
    public async Task CrossRankCleanseRejectsAnEnemyCenterThenHealsOnlyAlliesInTheChosenRank()
    {
        var hero = Ally("hero", "Hero", "Fighter", 100, speed: 30);
        var first = Ally("first", "First", "Support", 100, speed: 18);
        var second = Ally("second", "Second", "Guard", 100, speed: 17);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 30, speed: 5);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front), (first, SideBattleRank.Back), (second, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Back)], run: run);
        foreach (var target in new[] { hero, first, second })
        {
            target.ApplyVitalityDamage(50);
            target.ApplyStatusEffect(Poison(combat.StatusClockFor(target.Id.Value), duration: 10, damage: 5, interval: 2));
        }
        var potion = RunItem.Rehydrate(RunItemId.New(), "item.cleanse", "Antidote", "Test", RunItemType.Consumable,
            default, 2, RunItemEffectType.HealPercentAndCleanseDot, 20, DateTime.UnixEpoch, tacticalAreaShape: "Cross");
        run.AddRunItem(potion);
        var handler = new UseTacticalItemCommandHandler(RepositoryWith(run), Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), Mock.Of<ICombatSkillEffectResolver>(), EmptyDriver());
        var invalid = enemy.Id.Value;
        var center = second.Id.Value;

        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, potion.Id.Value, invalid,
                ActorId: hero.Id.Value), default)).Should().ThrowAsync<ConflictException>();
        potion.Quantity.Should().Be(2);
        combat.ActiveCombatantId.Should().Be(hero.Id.Value);

        var result = await handler.Handle(new(run.Id.Value, potion.Id.Value, center,
            ActorId: hero.Id.Value), default);

        hero.CurrentVitality.Should().Be(50);
        hero.StatusEffects.Should().ContainSingle();
        enemy.CurrentVitality.Should().Be(30);
        foreach (var target in new[] { first, second })
        {
            target.CurrentVitality.Should().Be(70);
            target.StatusEffects.Should().BeEmpty();
        }
        potion.Quantity.Should().Be(1);
        result.Combat.ActiveCombatantId.Should().Be(first.Id.Value);
        var evt = result.Events.Should().ContainSingle().Which;
        evt.Kind.Should().Be(TacticalCombatEventDto.ItemKind);
        evt.Impacts.Select(impact => (impact.CombatantId, impact.VitalityDelta))
            .Should().BeEquivalentTo(new[] { (first.Id.Value, -20), (second.Id.Value, -20) });
    }

    [Fact]
    public async Task SkillCooldownExpiresOnTheOwnersActivationAndNotOnAnAllys()
    {
        var attack = CombatantSkill.Create("test.recharge", "Recharge", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: 1, category: "Magic", cooldown: 2, emotionalRegister: "Neutral");
        var hero = Ally("hero", "Hero", "Fighter", 30, [attack], speed: 30);
        var companion = Ally("companion", "Companion", "Support", 30, speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 10);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], run: run);
        var clock = Mock.Of<IClock>();
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        effects.Setup(resolver => resolver.Resolve(combat, hero, attack,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.Single() == enemy)))
            .Returns(new CombatSkillEffectResolution([]));
        effects.Setup(resolver => resolver.Resolve(combat, enemy, TacticalBasicAttack.Descriptor,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.All(t => t == hero || t == companion))))
            .Returns(new CombatSkillEffectResolution([]));
        var driver = new TacticalEnemyTurnDriver(effects.Object, clock, []);
        var repository = RepositoryWith(run);
        var resolution = Mock.Of<ICombatResolutionService>();
        var rewards = Mock.Of<IRewardOfferRepository>();
        var useSkill = new UseTacticalSkillCommandHandler(repository, effects.Object, resolution, rewards, clock, driver);
        var endTurn = new EndTacticalTurnCommandHandler(repository, driver, resolution, rewards, clock);
        var cast = new UseTacticalSkillCommand(run.Id.Value, attack.Key, enemy.Id.Value, ActorId: hero.Id.Value);

        await useSkill.Handle(cast, default);
        combat.ActiveCombatantId.Should().Be(companion.Id.Value);
        combat.RemainingCooldown(hero.Id.Value, attack.Key).Should().Be(2);

        await endTurn.Handle(new(run.Id.Value, companion.Id.Value), default);
        combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        combat.RemainingCooldown(hero.Id.Value, attack.Key).Should().Be(1);
        await FluentActions.Awaiting(() => useSkill.Handle(cast, default)).Should().ThrowAsync<ConflictException>();
        combat.TurnStateOf(hero.Id.Value).HasActed.Should().BeFalse();

        await endTurn.Handle(new(run.Id.Value, hero.Id.Value), default);
        combat.RemainingCooldown(hero.Id.Value, attack.Key).Should().Be(1);
        await endTurn.Handle(new(run.Id.Value, companion.Id.Value), default);
        combat.RemainingCooldown(hero.Id.Value, attack.Key).Should().Be(0);
        await useSkill.Handle(cast, default);

        effects.Verify(resolver => resolver.Resolve(combat, hero, attack,
            It.IsAny<IReadOnlyCollection<Combatant>>()), Times.Exactly(2));
    }

    [Fact]
    public async Task LastEnemyDefeatResolvesTheRunNodeAndPublishesTheSameRewardAsTheResponse()
    {
        var (run, targetNode) = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat);
        var attack = Skill("test.hero.attack", "Magic");
        var hero = Ally("hero", "Hero", "Fighter", 30, [attack], speed: 30);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 20);
        var combat = Make([(hero, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)], run: run);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        effects.Setup(resolver => resolver.Resolve(combat, hero, attack,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.Single() == enemy)))
            .Callback(() => enemy.ApplyVitalityDamage(25))
            .Returns(new CombatSkillEffectResolution([]));
        var driver = new Mock<ITacticalEnemyTurnDriver>(MockBehavior.Strict);
        var repository = RepositoryWith(run);
        var rewards = new Mock<IRewardOfferRepository>();
        var outbox = new Mock<IOutboxWriter>(MockBehavior.Strict);
        outbox.Setup(writer => writer.WriteAsync(
                It.Is<CombatVictoryPalaceShardsIntegrationEvent>(ev => ev.CombatId == combat.Id.Value
                    && ev.PlayerId == run.PlayerId && ev.Amount >= 2 && ev.Amount <= 5),
                It.IsAny<CancellationToken>())).Returns(Task.CompletedTask).Verifiable();
        var handler = new UseTacticalSkillCommandHandler(repository, effects.Object,
            RealResolutionService(outbox.Object), rewards.Object, Mock.Of<IClock>(), driver.Object);

        var result = await handler.Handle(new(run.Id.Value, attack.Key, enemy.Id.Value, ActorId: hero.Id.Value), default);

        result.Combat.Status.Should().Be(nameof(CombatStatus.Completed));
        var hit = result.Events.Should().ContainSingle().Which.Impacts.Should().ContainSingle().Which;
        hit.CombatantId.Should().Be(enemy.Id.Value);
        hit.VitalityDelta.Should().Be(25);
        hit.Defeated.Should().BeTrue();
        run.CurrentRoom.Nodes.Single(node => node.Id == targetNode.Id).State.Should().Be(NodeState.Resolved);
        result.Run.ActiveCombatId.Should().BeNull();
        result.Run.Status.Should().Be(nameof(RunStatus.Active));
        result.Run.PendingRewardOfferId.Should().NotBeNull().And.Be(run.PendingRewardOfferId!.Value.Value);
        rewards.Verify(repo => repo.AddAsync(run.Id,
            It.Is<RewardOffer>(offer => offer.Id == run.PendingRewardOfferId), It.IsAny<CancellationToken>()), Times.Once);
        Mock.Get(repository).Verify(repo => repo.UpdateAsync(run, It.IsAny<CancellationToken>()), Times.Once);
        driver.VerifyNoOtherCalls();
        outbox.Verify();
        outbox.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LethalStatusOnLastAllySurfacesBeforeDefeatAndDoesNotProduceAReward()
    {
        var (run, _) = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat);
        var hero = Ally("hero", "Hero", "Fighter", 5, speed: 30);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 20);
        var combat = Make([(hero, SideBattleRank.Front)], [(enemy, SideBattleRank.Front)], run: run);
        hero.ApplyStatusEffect(Poison(combat.StatusClockFor(hero.Id.Value), duration: 5, damage: 5, interval: 1));
        var clock = Mock.Of<IClock>(c => c.UtcNow == new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero));
        var outbox = new Mock<IOutboxWriter>();
        var rewards = new Mock<IRewardOfferRepository>(MockBehavior.Strict);
        var handler = new MoveSideBattleRankCommandHandler(RepositoryWith(run),
            new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), clock, []), RealResolutionService(outbox.Object), rewards.Object, clock);

        var result = await handler.Handle(new(run.Id.Value, "back", hero.Id.Value), default);

        result.Events.Should().SatisfyRespectively(
            movement => movement.Kind.Should().Be(TacticalCombatEventDto.MoveKind),
            turn => turn.Should().Match<TacticalCombatEventDto>(
                cue => cue.Kind == TacticalCombatEventDto.TurnKind && cue.ActorId == enemy.Id.Value),
            attack =>
            {
                attack.ActorId.Should().Be(enemy.Id.Value);
                attack.SkillKey.Should().Be(TacticalBasicAttack.Key);
                attack.Impacts.Should().NotContain(impact => impact.Defeated || impact.VitalityDelta > 0);
            },
            tick =>
            {
                tick.Kind.Should().Be(TacticalCombatEventDto.TickKind);
                tick.ActorId.Should().Be(hero.Id.Value);
                var impact = tick.Impacts.Should().ContainSingle().Which;
                impact.VitalityDelta.Should().Be(5);
                impact.Defeated.Should().BeTrue();
            });
        result.Combat.Status.Should().Be(nameof(CombatStatus.Failed));
        result.Run.Outcome.Should().Be(nameof(RunOutcome.Defeat));
        result.Run.ActiveCombatId.Should().BeNull();
        result.Run.PendingRewardOfferId.Should().BeNull();
        outbox.Verify(writer => writer.WriteAsync(It.Is<RunFailedIntegrationEvent>(evt => evt.RunId == run.Id.Value),
            It.IsAny<CancellationToken>()), Times.Once);
        rewards.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PeriodicDamagePreservesBothActivationsWhenFirstTargetDiesAndNamesItsSource()
    {
        var run = TestGameEngineFactory.CreateRun();
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 30);
        var companion = Ally("companion", "Companion", "Support", 5, speed: 20);
        var survivor = Ally("survivor", "Survivor", "Guard", 25, speed: 10);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Middle), (survivor, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], run: run);

        foreach (var target in new[] { companion, survivor })
            target.ApplyStatusEffect(CombatStatusEffect.Create("test.poison", "Venin du seuil", StatusEffectKind.DamageOverTime,
                combat.StatusClockFor(target.Id.Value), 5 * CombatTime.TicksPerTurn, 12,
                tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: enemy.Id.Value));

        var clock = Mock.Of<IClock>();
        var handler = new MoveSideBattleRankCommandHandler(RepositoryWith(run),
            new TacticalEnemyTurnDriver(Mock.Of<ICombatSkillEffectResolver>(), clock, []), Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), clock);

        var result = await handler.Handle(new(run.Id.Value, "back", hero.Id.Value), default);

        result.Combat.Status.Should().Be(nameof(CombatStatus.Active));
        result.Combat.ActiveCombatantId.Should().Be(survivor.Id.Value);
        result.Events.Select(evt => (evt.Kind, evt.ActorId)).Should().Equal(
            (TacticalCombatEventDto.MoveKind, hero.Id.Value),
            (TacticalCombatEventDto.TickKind, companion.Id.Value),
            (TacticalCombatEventDto.TickKind, survivor.Id.Value));
        var lethal = result.Events[1].Impacts.Should().ContainSingle().Which;
        lethal.VitalityDelta.Should().Be(5, "12 damage cannot remove more than the remaining vitality");
        lethal.Defeated.Should().BeTrue();
        lethal.PeriodicEffect!.Name.Should().Be("Venin du seuil");
        lethal.PeriodicEffect.SourceIds.Should().Equal(enemy.Id.Value);
        result.Events[2].Impacts.Should().ContainSingle().Which.VitalityDelta.Should().Be(12);
    }

    [Theory]
    [InlineData(true, "tactical-extend-periodic-duration", "item.aiguille-relieur")]
    [InlineData(false, "tactical-mind-control", "item.iris-amethyste")]
    public async Task EquipmentAbilityReportsPeriodicsBeforeFollowingActivation(
        bool extendsExisting, string behavior, string itemKey)
    {
        var hero = Ally("hero", "Hero", "Fighter", 100, speed: 30);
        var forcedSkill = CombatantSkill.Create(
            "test.nuage", "Nuage toxique", "Debuff", "SingleEnemy", "Debuff", 0, 0, 0,
            statusEffects: [new SkillStatusEffectSpec("test.poison", "Venin", StatusEffectKind.DamageOverTime,
                Magnitude: 12, DurationTicks: 2 * CombatTime.TicksPerTurn, TickInterval: CombatTime.TicksPerTurn)],
            emotionalRegister: "Neutral");
        var caster = Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, [forcedSkill], speed: 10);
        var target = Combatant.CreateEnemy("enemy", "Porteur", "Guard", 100, speed: 20);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front)], [(caster, SideBattleRank.Front), (target, SideBattleRank.Middle)],
            run: run, equippedItemKeys: new Dictionary<Guid, IReadOnlyCollection<string>>
            {
                [hero.Id.Value] = [$"behavior:{behavior}|{itemKey}"],
            });
        if (extendsExisting)
            target.ApplyStatusEffect(Poison(combat.StatusClockFor(target.Id.Value), duration: 4, damage: 12, interval: 1));

        var abilityId = TacticalEquipmentAbilityCatalog.GetUsable(combat).Single().ItemId;
        var center = extendsExisting ? target.Id.Value : caster.Id.Value;
        var handler = new UseTacticalItemCommandHandler(RepositoryWith(run), Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), new CombatSkillEffectResolver(), EmptyDriver());
        var result = await handler.Handle(new(run.Id.Value, abilityId, center, ActorId: hero.Id.Value), default);

        var firstEvent = result.Events.First();
        firstEvent.Kind.Should().Be(TacticalCombatEventDto.ItemKind);
        var effectImpact = firstEvent.Impacts.Should().ContainSingle().Which;
        effectImpact.CombatantId.Should().Be(target.Id.Value);
        var after = effectImpact.PeriodicEffectsAfter.Should().ContainSingle().Which;
        after.NextTickInTurns.Should().Be(1);
        if (extendsExisting)
        {
            var before = effectImpact.PeriodicEffectsBefore.Should().ContainSingle().Which;
            after.TicksRemaining.Should().Be(before.TicksRemaining + CombatTime.TicksPerTurn);
        }
        else
        {
            effectImpact.PeriodicEffectsBefore.Should().BeEmpty();
            after.Sources.Should().ContainSingle().Which.Should().Be(new CombatStatusOriginDto("Nuage toxique", "Sentinelle"));
        }
        combat.HasUsedOnceSkill($"equipment:{behavior}").Should().BeTrue();
    }

    private static CombatStatusEffect Poison(int start, int duration, int damage, int interval) =>
        CombatStatusEffect.Create("test.poison", "Poison", StatusEffectKind.DamageOverTime,
            start, CombatTime.TicksPerTurn * duration, damage, tickInterval: CombatTime.TicksPerTurn * interval);

    private static CombatResolutionService RealResolutionService(IOutboxWriter outbox) => new(
        new RewardOfferFactory(new CombatRiskProfileResolver(), Mock.Of<ICatalogContentGateway>(),
            new EnemyLootRewardBuilder(Mock.Of<ICatalogContentGateway>())),
        new GroundLootBuilder(Mock.Of<ICatalogContentGateway>()),
        outbox, Mock.Of<ILogger<CombatResolutionService>>());
}
