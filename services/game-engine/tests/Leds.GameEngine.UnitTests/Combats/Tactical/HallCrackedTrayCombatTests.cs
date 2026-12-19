using FluentAssertions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class HallCrackedTrayCombatTests
{
    [Fact]
    public void HelpAppliesExactNonStackingDamageBonusAfterReloadAndOnFutureFights()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.AddMemoryFragment(HallCrackedTrayEffects.Help);
        run.AddMemoryFragment(HallCrackedTrayEffects.Help);
        var node = EnterNextCombat(run);
        var combat = Create(run, node, Enemy("ordinary", 8));
        run.StartTacticalCombat(combat);

        var restored = Reload(run);
        var battle = restored.RequireActiveTacticalCombat();
        var hero = battle.Allies.Single();
        var target = battle.Enemies.Single();
        Attack(battle, hero, target).Should().Be(102);
        Attack(battle, target, hero).Should().Be(100);

        Win(restored, battle);
        var second = Create(restored, EnterNextCombat(restored), Enemy("next", 8));
        Attack(second, second.Allies.Single(), second.Enemies.Single()).Should().Be(102);
    }

    [Fact]
    public void WatchSurvivesOrdinaryEscortsAndReloadAndOnlyHalvesTheRealButlerOnce()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.AddMemoryFragment(HallCrackedTrayEffects.Watch);
        var ordinary = Create(run, EnterNextCombat(run),
            Enemy(TacticalCombat.PlateauDefinition, 8), Enemy("enemy.imitation", 7, displayName: "Le Majordome"));
        run.StartTacticalCombat(ordinary);
        run.MemoryFragments.Should().NotContain(HallCrackedTrayEffects.WatchConsumed);
        Attack(ordinary, ordinary.Enemies.First(), ordinary.Allies.Single()).Should().Be(100);
        Win(run, ordinary);

        run = Reload(run);
        var node = EnterNextCombat(run);
        var butler = Enemy(TacticalCombat.ButlerKey, 8);
        var escort = Enemy(TacticalCombat.PlateauDefinition, 7);
        var prepared = Create(run, node, butler, escort);
        run.MemoryFragments.Should().NotContain(HallCrackedTrayEffects.WatchConsumed); // a factory is not a started combat
        run.StartTacticalCombat(prepared);
        run = Reload(run);
        run.MemoryFragments.Should().Contain([HallCrackedTrayEffects.Watch, HallCrackedTrayEffects.WatchConsumed]);
        var encounter = run.RequireActiveTacticalCombat();
        var hero = encounter.Allies.Single();
        Attack(encounter, encounter.Enemies.Single(enemy => enemy.Id == butler.Id), hero).Should().Be(50);
        Attack(encounter, encounter.Enemies.Single(enemy => enemy.Id == escort.Id), hero).Should().Be(100);
        var next = Create(run, node, Enemy(TacticalCombat.ButlerKey, 8));
        Attack(next, next.Enemies.Single(), next.Allies.Single()).Should().Be(100);
    }

    [Fact]
    public void ReportMakesExactlyOneEscortMissItsFirstActionEvenWithEnemyInitiativeAndReload()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.AddMemoryFragment(HallCrackedTrayEffects.Report);
        var firstEscort = Enemy(TacticalCombat.PlateauDefinition, 30, "Premier porteur");
        var secondEscort = Enemy(TacticalCombat.PlateauDefinition, 20, "Deuxième porteur");
        var butler = Enemy(TacticalCombat.ButlerKey, 12);
        var node = EnterNextCombat(run);
        run.StartTacticalCombat(Create(run, node, butler, firstEscort, secondEscort));
        run = Reload(run);
        var encounter = run.RequireActiveTacticalCombat();
        encounter.ActiveCombatantId.Should().Be(firstEscort.Id.Value);
        run.MemoryFragments.Should().Contain([HallCrackedTrayEffects.Report, HallCrackedTrayEffects.ReportConsumed]);
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);
        var turn = driver.PlayWhileEnemyHasInitiative(encounter);
        turn.Events.Should().Contain(evt => evt.Kind == "Turn" && evt.ActorId == firstEscort.Id.Value);
        turn.Events.Should().NotContain(evt => evt.Kind == "Skill" && evt.ActorId == firstEscort.Id.Value);
        turn.Events.Should().Contain(evt => evt.Kind == "Skill" && evt.ActorId == secondEscort.Id.Value);
        turn.Events.Should().Contain(evt => evt.Kind == "Skill" && evt.ActorId == butler.Id.Value);
        turn.LogEntries.Should().Contain(log => log.Message.Contains("à la suite du signalement"));
        encounter.ActiveCombatantId.Should().Be(encounter.Allies.Single().Id.Value);

        run = Reload(run);
        encounter = run.RequireActiveTacticalCombat();
        encounter.AdvanceToNextCombatant();
        driver.PlayWhileEnemyHasInitiative(encounter).Events
            .Should().Contain(evt => evt.ActorId == firstEscort.Id.Value && evt.Kind == "Skill");
        var next = Create(run, node, Enemy(TacticalCombat.ButlerKey, 12), Enemy(TacticalCombat.PlateauDefinition, 30));
        driver.PlayWhileEnemyHasInitiative(next).Events
            .Should().Contain(evt => evt.ActorId == next.Enemies.Last().Id.Value && evt.Kind == "Skill");
    }

    [Fact]
    public void WatchAlsoReducesButlerPeriodicDamageOnlyToParty()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.AddMemoryFragment(HallCrackedTrayEffects.Watch);
        var butler = Enemy(TacticalCombat.ButlerKey, 20);
        var escort = Enemy(TacticalCombat.PlateauDefinition, 15);
        var combat = Create(run, EnterNextCombat(run), butler, escort);
        var hero = combat.Allies.Single();
        ApplyDot(hero, butler, "butler");
        ApplyDot(hero, escort, "escort");
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        hero.CurrentVitality.Should().Be(hero.MaxVitality - 60);
    }

    [Fact]
    public void ReportWithSoloMajordomeIsSpentWithoutInventingAnEscortOrTouchingHimlit()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.AddMemoryFragment(HallCrackedTrayEffects.Report);
        run.AddMemoryFragment(HallCrackedTrayEffects.Watch);
        var node = EnterNextCombat(run);
        var scripted = Create(run, node, Enemy(Run.HallExitGuardEnemyKey, 99));
        scripted.UsedOnceSkillKeys.Should().NotContain(key => key.StartsWith("encounter.hall.cracked-tray."));
        var combat = Create(run, node, Enemy(TacticalCombat.ButlerKey, 30));
        run.StartTacticalCombat(combat);
        run.MemoryFragments.Should().Contain(HallCrackedTrayEffects.ReportConsumed);
        var opening = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);
        opening.Events.Should().Contain(evt => evt.Kind == "Skill" && evt.ActorId == combat.Enemies.Single().Id.Value);
        opening.LogEntries.Should().NotContain(log => log.Message.Contains("à la suite du signalement"));
    }

    [Fact]
    public void ReportAlsoCatchesFirstActivationOfASummonedEscortInALaterRound()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.AddMemoryFragment(HallCrackedTrayEffects.Report);
        var butler = Combatant.CreateEnemy("butler-instance", "Le Majordome", "Fighter", 2000,
            attackPower: 10, speed: 5, sourceDefinitionKey: TacticalCombat.ButlerKey,
            talentLoadout: new EnemyTalentLoadout(5, 3, false, "Entourage", SideBattleRank.Front, []));
        var combat = Create(run, EnterNextCombat(run), butler);
        run.StartTacticalCombat(combat);
        var escort = Enemy(TacticalCombat.PlateauDefinition, 30);
        combat.TryAddButlerEscort(butler, escort).Should().BeTrue();
        combat.AdvanceToNextCombatant();
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);
        var turn = driver.PlayWhileEnemyHasInitiative(combat);
        combat.RoundNumber.Should().Be(2);
        turn.Events.Should().Contain(evt => evt.Kind == "Turn" && evt.ActorId == escort.Id.Value);
        turn.Events.Should().NotContain(evt => evt.Kind == "Skill" && evt.ActorId == escort.Id.Value);
        turn.LogEntries.Should().Contain(log => log.ActorId == escort.Id.Value
            && log.Message.Contains("à la suite du signalement"));
    }

    private static Run Reload(Run run) => RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));

    private static MapNode EnterNextCombat(Run run)
    {
        var node = run.CurrentRoom.AvailableNodes.First(candidate => candidate.EventType == NodeEventType.Combat);
        TestGameEngineFactory.EnterNode(run, node);
        return node;
    }

    private static void Win(Run run, TacticalCombat combat)
    {
        foreach (var enemy in combat.Enemies)
            enemy.MarkDefeated();
        combat.CompleteIfAllEnemiesDefeated();
        run.CompleteActiveCombat();
        run.ProgressCurrentRoom();
    }

    private static Combatant Enemy(string sourceDefinitionKey, int speed, string? displayName = null)
        => Combatant.CreateEnemy("instance-" + Guid.NewGuid(), displayName ?? sourceDefinitionKey, "Fighter", 2000,
            attackPower: 100, speed: speed, sourceDefinitionKey: sourceDefinitionKey);

    private static TacticalCombat Create(Run run, MapNode node, params Combatant[] enemies)
    {
        var hero = Combatant.Create(CombatantId.New(), "player.self", "Porteur", CombatantSide.Player,
            "Protagonist", 2000, 2000, 0, 0, 0, 0, [], attackPower: 100, speed: 10);
        var roster = new CombatRoster([hero], enemies, HitCounterDoubleDamageEnabled: false,
            FirstHitCriticalEnabled: false, LowHpDamageAmplificationEnabled: false, DotDurationExtensionTicks: 0,
            DuelDamageAsymmetryEnabled: false, DotMagnitudeBonus: 0, HealingBlocked: false, FalaiseWindEnabled: false,
            PostDeathBasicAttackOnlyEnabled: false, TapisPropreEnabled: false, ThirdCupHealCorruptionEnabled: false,
            PresentationsEnabled: false, MiroirEnabled: false, ForgottenSkillKey: null);
        return new TacticalCombatFactory().CreateFromRoster(CombatId.New(), roster, run.CurrentRoom, node.Id, run, DateTime.UtcNow);
    }

    private static int Attack(TacticalCombat combat, Combatant actor, Combatant target)
    {
        var before = target.CurrentVitality;
        new CombatSkillEffectResolver().Resolve(combat, actor, TacticalBasicAttack.For(actor), [target]);
        return before - target.CurrentVitality;
    }

    private static void ApplyDot(Combatant hero, Combatant source, string key) =>
        hero.ApplyStatusEffect(CombatStatusEffect.Create(key, key,
            StatusEffectKind.DamageOverTime, 0, 2 * CombatTime.TicksPerTurn, 40,
            tickInterval: CombatTime.TicksPerTurn, sourceCombatantId: source.Id.Value));
}
