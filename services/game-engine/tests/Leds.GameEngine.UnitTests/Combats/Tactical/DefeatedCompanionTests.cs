using FluentAssertions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void NextFightExcludesAnExhaustedFastCompanionUntilRevived()
    {
        var protagonist = new CombatEncounterDraftAlly(
            "player.self", "Le Porteur", "Fighter", [], IsProtagonist: true, EmotionalRegister: "Memoire",
            CharacterInstanceId: Guid.NewGuid());
        var mina = new CombatEncounterDraftAlly(
            "character.mina", "Mina", "Companion", [], IsProtagonist: false, Speed: 60,
            MaxVitality: 80, CurrentVitality: 0, EmotionalRegister: "Folie", CharacterInstanceId: Guid.NewGuid());
        var enemy = new CombatEncounterDraftEnemy(
            "enemy.0", "Ennemi", "Description", "Guard", 3, 1, 5, [], [], [], EmotionalRegister: "Effroi");
        var draft = new CombatEncounterDraft(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Threshold", 1, 3, "Combat", [enemy], [protagonist, mina]);

        // This is the draft created from the run's retained combat resources.
        var roster = new CombatFactory().BuildRoster(CombatId.New(), draft, speed: 30);
        var hero = roster.Allies.Single(ally => ally.SourceKey == protagonist.AllyKey);
        var companion = roster.Allies.Single(ally => ally.CharacterInstanceId == mina.CharacterInstanceId);
        companion.IsDefeated.Should().BeTrue();
        companion.RuntimeState.IsDefeated.Should().BeTrue();

        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Middle)],
            [(roster.Enemies.Single(), SideBattleRank.Front)]);
        var display = TacticalCombatRuntimeDto.FromDomain(combat);
        display.Allies.Single(unit => unit.Combatant.Id == companion.Id.Value).Combatant.Status.Should().Be("Defeated");
        display.InitiativeOrder.Should().NotContain(companion.Id.Value);
        display.ActiveCombatantId.Should().Be(hero.Id.Value);

        combat.Revive(companion.Id.Value, vitality: 10);
        combat.RebuildInitiativeOrder();
        combat.ActiveCombatantId.Should().Be(companion.Id.Value);
        companion.Status.Should().Be(CombatantStatus.Active);
    }

    [Fact]
    public async Task LegacyCombatantWithZeroVitalityCannotActEvenWhenSavedAsActive()
    {
        var run = TestGameEngineFactory.CreateRun();
        var originalMina = Ally("mina", "Mina", "Support", 100, [Skill("spell.mina", "Magic")], speed: 40);
        var save = CombatPersistenceMapper.ToEntity(originalMina, Guid.NewGuid());
        save.CurrentVitality = 0;
        save.Status = "Active"; // Old save inconsistently kept its runtime mirror positive as well.
        var recoveredMina = CombatPersistenceMapper.ToDomain(save);
        recoveredMina.CurrentVitality.Should().Be(0);
        recoveredMina.RuntimeState.IsDefeated.Should().BeTrue();
        recoveredMina.Status.Should().Be(CombatantStatus.Defeated);

        var hero = Ally("hero", "Le Porteur", "Fighter", 100, speed: 30);
        var enemy = Combatant.CreateEnemy("sentry", "Sentinelle", "Guard", 100, speed: 5);
        var combat = Make([(originalMina, SideBattleRank.Back), (hero, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)], canFlee: true, run: run);
        // Model the stale active slot left by an older version or an out-of-band vitality change.
        combat.ActiveCombatantId.Should().Be(originalMina.Id.Value);
        originalMina.MarkDefeated();

        var repository = RepositoryWith(run);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        var settlement = Mock.Of<ICombatResolutionService>();
        var rewards = Mock.Of<IRewardOfferRepository>();
        var clock = Mock.Of<IClock>();
        var enemyDriver = EmptyDriver();
        var actorId = originalMina.Id.Value;

        var skill = new UseTacticalSkillCommandHandler(repository, effects.Object, settlement, rewards, clock, enemyDriver);
        var item = new UseTacticalItemCommandHandler(repository, settlement, rewards, clock, effects.Object, enemyDriver);
        var move = new MoveSideBattleRankCommandHandler(repository, enemyDriver, settlement, rewards, clock);
        var flee = new FleeSideBattleCommandHandler(repository, clock);
        await FluentActions.Awaiting(() => skill.Handle(new(run.Id.Value, "spell.mina", enemy.Id.Value, ActorId: actorId), default))
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => item.Handle(new(run.Id.Value, Guid.NewGuid(), hero.Id.Value, ActorId: actorId), default))
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => move.Handle(new(run.Id.Value, "middle", actorId), default))
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => flee.Handle(new(run.Id.Value, actorId), default))
            .Should().ThrowAsync<ConflictException>();
        effects.VerifyNoOtherCalls();

        var end = new EndTacticalTurnCommandHandler(repository, enemyDriver, settlement, rewards, clock);
        var handedOff = await end.Handle(new(run.Id.Value, actorId), default);
        handedOff.Combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        handedOff.Combat.InitiativeOrder.Should().NotContain(actorId);
    }
}
