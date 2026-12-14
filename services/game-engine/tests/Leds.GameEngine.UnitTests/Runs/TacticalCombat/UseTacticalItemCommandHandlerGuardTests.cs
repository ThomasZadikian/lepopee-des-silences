using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.TacticalItems;

public sealed class UseTacticalItemCommandHandlerGuardTests
{
    [Fact]
    public async Task Handle_ShouldRejectMissingRunAndRunWithoutTacticalCombat()
    {
        var repository = new Mock<IRunRepository>();
        repository.Setup(r => r.GetByIdAsync(It.IsAny<RunId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Run?)null);
        var handler = Handler(repository);
        await FluentActions.Awaiting(() => handler.Handle(Command(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();

        var run = TestGameEngineFactory.CreateRun();
        repository.Setup(r => r.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        await FluentActions.Awaiting(() => handler.Handle(Command(run.Id.Value), default))
            .Should().ThrowAsync<DomainException>();
    }

    [Fact]
    public async Task Handle_ShouldRejectEnemyTurnAlreadyActedAndPostDeathRestriction()
    {
        var enemyTurnRun = RunWithCombat(enemyActsFirst: true);
        var enemyRepo = Repo(enemyTurnRun);
        await FluentActions.Awaiting(() => Handler(enemyRepo).Handle(Command(enemyTurnRun.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();

        var actedRun = RunWithCombat();
        actedRun.RequireActiveTacticalCombat().MarkActiveCombatantActed();
        await FluentActions.Awaiting(() => Handler(Repo(actedRun)).Handle(Command(actedRun.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();

        var restrictedRun = RunWithCombat(postDeathRestriction: true);
        restrictedRun.RequireActiveTacticalCombat().RegisterCombatantDefeated();
        await FluentActions.Awaiting(() => Handler(Repo(restrictedRun)).Handle(Command(restrictedRun.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Handle_ShouldRejectMissingAndNonCombatUsableItems()
    {
        var missingRun = RunWithCombat();
        await FluentActions.Awaiting(() => Handler(Repo(missingRun)).Handle(
                Command(missingRun.Id.Value, Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();

        var unusableRun = RunWithCombat();
        var unusable = RunItem.Create("item.none", "Inerte", "Test", RunItemType.Consumable,
            default, 1, RunItemEffectType.None, 0);
        unusableRun.AddRunItem(unusable);
        await FluentActions.Awaiting(() => Handler(Repo(unusableRun)).Handle(
                Command(unusableRun.Id.Value, unusable.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Handle_ShouldRejectReviveWithoutDefeatedTargetAndConsumableTargetingAnEnemy()
    {
        var reviveRun = RunWithCombat();
        var revive = RunItem.Create("item.revive", "Rappel", "Test", RunItemType.Consumable,
            default, 1, RunItemEffectType.RevivePercent, 25);
        reviveRun.AddRunItem(revive);
        await FluentActions.Awaiting(() => Handler(Repo(reviveRun)).Handle(
                new UseTacticalItemCommand(reviveRun.Id.Value, revive.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();

        var rangeRun = RunWithCombat();
        var heal = RunItem.Create("item.heal", "Soin", "Test", RunItemType.Consumable,
            default, 1, RunItemEffectType.Heal, 10);
        rangeRun.AddRunItem(heal);
        await FluentActions.Awaiting(() => Handler(Repo(rangeRun)).Handle(
                new UseTacticalItemCommand(rangeRun.Id.Value, heal.Id.Value, rangeRun.RequireActiveTacticalCombat().Enemies.Single().Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task GroupTeaHealsLivingAlliesAcrossRanksWhenOneIsKnockedOut()
    {
        var run = TestGameEngineFactory.CreateRun();
        static Combatant Ally(string key, string name, int speed) =>
            Combatant.Create(CombatantId.New(), key, name, CombatantSide.Player,
                "Support", 100, 100, 0, 0, 100, 0, speed: speed, maxMana: 100);
        var actor = Ally("player.self", "Porteur", 20);
        var living = Ally("ally.mane", "Mané", 15);
        var defeated = Ally("ally.mina", "Mina", 10);
        var enemy = Combatant.CreateEnemy("enemy.test", "Ennemi", "Enemy", 100, speed: 5);
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoom.Id, run.CurrentRoom.Nodes.First().Id,
            [(actor, new(SideBattleRank.Front, 0)), (living, new(SideBattleRank.Back, 1)), (defeated, new(SideBattleRank.Middle, 2))],
            [(enemy, new(SideBattleRank.Front, 0))], DateTime.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        run.StartTacticalCombat(battle);
        defeated.ApplyVitalityDamage(defeated.CurrentVitality);
        battle.OnCombatantDefeated(defeated.Id.Value);
        living.ApplyVitalityDamage(60);
        living.SpendMana(60);
        var tea = RunItem.Create(TacticalCombat.ButlerTeaItem, "Reste de thé", "Test", RunItemType.Consumable, default, 2,
            RunItemEffectType.HealAndManaRestorePercent, 35, tacticalAreaShape: "Map");
        run.AddRunItem(tea);

        await Handler(Repo(run)).Handle(Command(run.Id.Value, tea.Id.Value), default);

        living.CurrentVitality.Should().Be(75);
        living.Mana.Should().Be(80, "the tea restores 35 mana and the next activation restores 5 more");
        defeated.CurrentVitality.Should().Be(0);
        tea.Quantity.Should().Be(1);
    }

    [Fact]
    public async Task PochesCousuesHidesConsumablesAndRejectsDirectUseWithoutConsumingTheItem()
    {
        var run = RunWithCombat();
        var item = RunItem.Create("item.heal", "Soin", "Test", RunItemType.Consumable,
            default, 2, RunItemEffectType.Heal, 10);
        run.AddRunItem(item);
        CombatItemHelper.GetUsableBattleItems(run).Should().ContainSingle();
        run.PromulgateLaw(PalaceLaw.Create("law.poches-cousues", "Poches Cousues", "1",
            [PalaceLawDomain.Combat],
            [PalaceLawEffect.Create(RunModifierType.ConsumablesRestrictedInCombat, 1, RunModifierDuration.UntilRoomEnds)]));

        CombatItemHelper.GetUsableBattleItems(run).Should().BeEmpty();
        await FluentActions.Awaiting(() => Handler(Repo(run)).Handle(Command(run.Id.Value, item.Id.Value), default))
            .Should().ThrowAsync<ConflictException>().WithMessage("*Poches Cousues*");
        item.Quantity.Should().Be(2);
    }

    private static UseTacticalItemCommand Command(Guid runId, Guid? itemId = null) =>
        new(runId, itemId ?? Guid.NewGuid());

    private static UseTacticalItemCommandHandler Handler(Mock<IRunRepository> repository)
    {
        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(DateTimeOffset.UtcNow);
        var enemyTurns = new Mock<ITacticalEnemyTurnDriver>();
        enemyTurns.Setup(driver => driver.PlayWhileEnemyHasInitiative(It.IsAny<TacticalCombat>()))
            .Returns(new TacticalEnemyTurnsResult([], []));
        return new UseTacticalItemCommandHandler(
            repository.Object,
            new Mock<ICombatResolutionService>().Object,
            new Mock<IRewardOfferRepository>().Object,
            clock.Object,
            new Mock<ICombatSkillEffectResolver>().Object,
            enemyTurns.Object);
    }

    private static Mock<IRunRepository> Repo(Run run)
    {
        var repository = new Mock<IRunRepository>();
        repository.Setup(r => r.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        return repository;
    }

    private static Run RunWithCombat(
        bool enemyActsFirst = false,
        bool postDeathRestriction = false)
    {
        var run = TestGameEngineFactory.CreateRun();
        var ally = Combatant.CreateAlly("player.self", "A-Porteur", "Hero", 100);
        var enemy = Combatant.CreateEnemy("enemy.test", "Z-Ennemi", "Enemy", 100,
            speed: enemyActsFirst ? 20 : 5);
        var combat = TacticalCombat.Create(
            CombatId.New(), run.Id, run.CurrentRoom.Id, run.CurrentRoom.Nodes.First().Id,
            [(ally, new SideBattlePosition(SideBattleRank.Front, 0))],
            [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))],
            DateTime.UtcNow,
            postDeathBasicAttackOnlyEnabled: postDeathRestriction,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        run.StartTacticalCombat(combat);
        return run;
    }
}
