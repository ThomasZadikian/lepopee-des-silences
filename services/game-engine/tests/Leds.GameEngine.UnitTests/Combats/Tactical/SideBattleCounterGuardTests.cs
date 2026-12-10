using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.UnitTests.Common.Factories;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheMannequinSweepInterceptsOnlyTheDesignatedAllyAndRipostesOnce(bool multiTarget)
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 500, speed: 40);
        var mina = Ally("ally", "Mina", "Support", 500, speed: 5);
        var elise = Ally("other", "Élise", "Support", 500, speed: 4);
        var account = Guid.NewGuid();
        var scenario = Leds.GameEngine.Application.DevTools.DeveloperCombatTraining.Create(account, "Compte",
            new Leds.GameEngine.Application.Players.Ports.PlayerRunSnapshotCharacter(
                Guid.NewGuid(), "character.player.self", "Porteur",
                new Leds.GameEngine.Application.Players.Ports.PlayerRunSnapshotCharacterStats(100, 12, 6, 0, 10, 0, 0, 85, 0), []),
            "dummy-rupture-3", DateTimeOffset.UnixEpoch);
        var enemy = scenario.RequireActiveTacticalCombat().Enemies.Single();
        var sweep = enemy.Skills.Single(skill => skill.DisplayName == "Balayage");
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var battle = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle), (elise, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Designation);
        battle.ArmCounterGuard(porteur.Id.Value, mina.Id.Value);
        battle.AdvanceToNextCombatant();
        var porteurBefore = porteur.CurrentVitality; // Garde désignée gives +10 % to base stats.
        var result = new CombatSkillEffectResolver().Resolve(battle, enemy, sweep, multiTarget ? [elise, mina] : [mina]);

        mina.CurrentVitality.Should().Be(500);
        porteur.CurrentVitality.Should().BeLessThan(porteurBefore);
        (elise.CurrentVitality < 500).Should().Be(multiTarget);
        result.AllyRedirects.Should().ContainSingle()
            .Which.ProtectedId.Should().Be(mina.Id.Value);
        result.FollowUpEvents.Should().ContainSingle(e => e.SkillKey == TacticalCombat.CounterGuardRiposteKey);
        battle.CounterGuardProtectorId.Should().BeNull();
    }

    [Fact]
    public void UnspentCounterGuardExpiresAtTheStartOfThePorteursNextActivation()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 10);
        var battle = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)], [(enemy, SideBattleRank.Front)]);
        battle.ArmCounterGuard(porteur.Id.Value);
        while (battle.ActiveCombatantId != porteur.Id.Value || battle.RoundNumber == 1) battle.AdvanceToNextCombatant();

        battle.CounterGuardProtectorId.Should().BeNull();
        var evt = TacticalImpactRecorder.BuildTickEvents(battle).Should().ContainSingle().Subject;
        evt.ActorId.Should().Be(porteur.Id.Value);
        evt.CounterGuardExpired.Should().BeTrue();
        evt.Impacts.Should().BeEmpty();
    }

    [Fact]
    public void FirstRowTalentsPersistAndMoveRealRanksOnlyWhenDesignatedAllyIsIntercepted()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var other = Ally("other", "Mané", "Support", 100, speed: 4);
        var strike = Skill("test.talent-strike", "Physical");
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, [strike], speed: 10);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle), (other, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Interposition | CounterGuardTalents.Designation | CounterGuardTalents.Retreat);
        combat.ArmCounterGuard(porteur.Id.Value, ally.Id.Value);
        combat.AdvanceToNextCombatant();
        var saved = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        var restored = TacticalCombatPersistenceMapper.ToDomain(saved, combat.EmotionalAffinityMatrix);
        var resolver = new CombatSkillEffectResolver();
        var attacker = restored.Enemies.Single();
        var mina = restored.Allies.Single(unit => unit.Id == ally.Id);
        var uncontrolled = restored.Allies.Single(unit => unit.Id == other.Id);
        resolver.Resolve(restored, attacker, strike, [uncontrolled]).AllyRedirects.Should().BeNull();
        restored.CounterGuardProtectedId.Should().Be(ally.Id.Value);
        var result = resolver.Resolve(restored, attacker, strike, [mina]);
        result.AllyRedirects.Should().ContainSingle().Which.RankChanges!.Should().HaveCount(2);
        restored.RankOf(restored.CounterGuardPorteur!).Should().Be(SideBattleRank.Middle);
        restored.RankOf(mina).Should().Be(SideBattleRank.Back);
        restored.TurnStateOf(mina.Id.Value).HasActed.Should().BeFalse();
        mina.CurrentVitality.Should().Be(100);
        result.FollowUpEvents.Should().ContainSingle();
        restored.CounterGuardProtectedId.Should().BeNull();
    }

    [Fact]
    public void FocusedCounterGuardScalesBothHitsAndRejectsSelfBeforeSpendingTurn()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var attack = CombatantSkill.Create("test.rank1.damage", "Frappe d’essai", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: 42, category: "Physical", emotionalRegister: "Neutral");
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, [attack], speed: 10);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Front), (ally, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], talents: CounterGuardTalents.Designation);
        var bad = () => combat.ArmCounterGuard(porteur.Id.Value, porteur.Id.Value);
        bad.Should().Throw<DomainException>();
        var missing = () => combat.ArmCounterGuard(porteur.Id.Value);
        missing.Should().Throw<DomainException>().WithMessage("*Choisis un allié*");
        combat.TurnStateOf(porteur.Id.Value).HasActed.Should().BeFalse();
        var saved = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        (int Incoming, int Counter) Resolve(Guid? selected)
        {
            var copy = TacticalCombatPersistenceMapper.ToDomain(saved, combat.EmotionalAffinityMatrix);
            copy.ArmCounterGuard(porteur.Id.Value, selected);
            copy.AdvanceToNextCombatant();
            var outcome = new CombatSkillEffectResolver().Resolve(copy, copy.Enemies.Single(), attack,
                [copy.Allies.Single(unit => unit.Id == ally.Id)]);
            return (outcome.PrimaryImpacts!.Single().VitalityDelta,
                outcome.FollowUpEvents!.Single().Impacts.Single().VitalityDelta);
        }

        var focused = Resolve(ally.Id.Value);
        // Same combat ID, actors and tick: isolate the bonuses from the deterministic rolls.
        saved.TacticalUsedOnceSkillKeysCsv = null;
        var normal = Resolve(null);
        focused.Incoming.Should().Be((int)Math.Round(normal.Incoming * .95m, MidpointRounding.AwayFromZero));
        focused.Counter.Should().Be((int)Math.Round(normal.Counter * 1.05m, MidpointRounding.AwayFromZero));
        focused.Incoming.Should().BeLessThan(normal.Incoming);
        focused.Counter.Should().BeGreaterThanOrEqualTo(normal.Counter, "le bonus de 5 % peut s’arrondir au même PV");
    }

    [Theory]
    [InlineData("Physical", "SingleEnemy", TacticalAreaShape.Single, 1, true, true)]
    [InlineData("Physical", "SingleEnemy", TacticalAreaShape.Single, 4, true, false)]
    [InlineData("Physical", "SingleEnemy", TacticalAreaShape.Cross, 1, false, false)]
    [InlineData("Physical", "AllEnemies", TacticalAreaShape.Single, 1, false, false)]
    [InlineData("Magic", "SingleEnemy", TacticalAreaShape.Single, 1, false, false)]
    public void CounterGuardUsesAuthoredAttackClassificationAndSeparatesImpacts(
        string category, string targeting, TacticalAreaShape shape, int range, bool intercepted, bool riposte)
    {
        var attack = CombatantSkill.Create("test.enemy.attack", "Attaque", "Damage", targeting, "Damage",
            manaCost: 0, chargeCost: 0, basePower: 25, category: category, tacticalRange: range,
            tacticalAreaShape: shape, emotionalRegister: "Neutral");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        porteur.GainGuard(20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var ally = Ally("min.ally", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, [attack], speed: 10);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        // Only Mina is reachable by a physical attack from the rear; the Porteur's
        // physical attack could not reach the rear enemy through his usual action.
        var combat = Make([(porteur, SideBattleRank.Back), (ally, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Back)]);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();

        var resolution = new CombatSkillEffectResolver().Resolve(combat, enemy, attack, [ally]);

        if (intercepted)
        {
            resolution.AllyRedirects.Should().ContainSingle()
                .Which.Should().Be(new AllyRedirectDto(ally.Id.Value, porteur.Id.Value, "CounterGuard"));
            ally.CurrentVitality.Should().Be(100);
            porteur.Guard.Should().BeLessThan(20);
            combat.CounterGuardProtectorId.Should().BeNull();
        }
        else
        {
            resolution.AllyRedirects.Should().BeNull();
            ally.CurrentVitality.Should().BeLessThan(100);
            porteur.Guard.Should().Be(20);
            combat.CounterGuardProtectorId.Should().Be(porteur.Id.Value);
        }

        if (riposte)
        {
            resolution.PrimaryImpacts.Should().ContainSingle()
                .Which.CombatantId.Should().Be(porteur.Id.Value);
            var counter = resolution.FollowUpEvents.Should().ContainSingle().Which;
            counter.ActorId.Should().Be(porteur.Id.Value);
            counter.SkillKey.Should().Be(TacticalCombat.CounterGuardRiposteKey);
            counter.TargetId.Should().Be(enemy.Id.Value);
            counter.Impacts.Should().ContainSingle().Which.VitalityDelta.Should().BeGreaterThan(0);
            enemy.CurrentVitality.Should().BeLessThan(100);
        }
        else
        {
            resolution.FollowUpEvents.Should().BeNull();
            enemy.CurrentVitality.Should().Be(100);
        }
        combat.RankOf(porteur).Should().Be(SideBattleRank.Back);
    }

    [Fact]
    public void CounterGuardRoundTripsAndExpiresOnPorteurNotProtectedAllyActivation()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 50, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 15);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 10);
        var original = Make([(porteur, SideBattleRank.Back), (ally, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)]);
        original.ArmCounterGuard(porteur.Id.Value);
        original.TurnStateOf(porteur.Id.Value).HasActed.Should().BeTrue();
        original.AdvanceToNextCombatant();

        var saved = TacticalCombatPersistenceMapper.ToEntity(original, original.RunId.Value);
        var combat = TacticalCombatPersistenceMapper.ToDomain(saved, original.EmotionalAffinityMatrix);

        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.Active.Should().BeTrue();
        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.Available.Should().BeFalse();
        combat.UsedOnceSkillKeys.Should().BeEmpty();

        combat.AdvanceToNextCombatant();
        combat.CounterGuardProtectorId.Should().Be(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.ActiveCombatantId.Should().Be(porteur.Id.Value);
        combat.CounterGuardProtectorId.Should().BeNull();
        TacticalCombatRuntimeDto.FromDomain(combat).CounterGuard!.Available.Should().BeTrue();
    }

    [Fact]
    public void CounterGuardDoesNotTriggerOnMissOrSelfAndDoesNotCounterIfPorteurIsDefeated()
    {
        var strike = Skill("test.kill", "Physical");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 1, speed: 20);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 15);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, [strike], speed: 10);
        var combat = Make([(porteur, SideBattleRank.Back), (ally, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)]);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();

        var resolver = new CombatSkillEffectResolver();
        enemy.ApplyEquipmentCombatModifiers(-100, 0, 0);
        resolver.Resolve(combat, enemy, strike, [ally]).LogEntries.Should()
            .Contain(entry => entry.Type == "AttackMissed");
        combat.CounterGuardProtectorId.Should().Be(porteur.Id.Value);
        resolver.Resolve(combat, enemy, strike, [porteur]).AllyRedirects.Should().BeNull();
        combat.CounterGuardProtectorId.Should().Be(porteur.Id.Value);

        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var hit = resolver.Resolve(combat, enemy, strike, [ally]);
        hit.AllyRedirects.Should().ContainSingle();
        hit.FollowUpEvents.Should().BeNull();
        ally.CurrentVitality.Should().Be(100);
        porteur.IsDefeated.Should().BeTrue();
    }

    [Fact]
    public void CounterGuardEventsPutEnemyImpactThenRiposteAndKeepInitiativeWhenTheAttackerDies()
    {
        var attack = Skill("test.claw", "Physical");
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        porteur.ApplyEquipmentCombatModifiers(100, 0, 0);
        var ally = Ally("ally", "Mina", "Support", 100, speed: 5);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 1, [attack], speed: 10);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var secondEnemy = Combatant.CreateEnemy("e2", "Second", "Guard", 20, speed: 1);
        var combat = Make([(porteur, SideBattleRank.Back), (ally, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Back), (secondEnemy, SideBattleRank.Front)]);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();

        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), []);
        var turn = driver.PlayWhileEnemyHasInitiative(combat);

        turn.Events[0].Kind.Should().Be(TacticalCombatEventDto.TurnKind);
        turn.Events[0].ActorId.Should().Be(enemy.Id.Value);
        var actions = turn.Events.Skip(1).ToArray();
        actions.Select(action => action.SkillKey).Should()
            .Equal(attack.Key, TacticalCombat.CounterGuardRiposteKey);
        actions.Select(action => action.Visual).Should().Equal("claw", "riposte");
        actions[0].Impacts.Select(i => i.CombatantId).Should().Equal(porteur.Id.Value);
        actions[1].Impacts.Single().Defeated.Should().BeTrue();
        combat.ActiveCombatantId.Should().Be(ally.Id.Value);
        combat.TurnStateOf(ally.Id.Value).HasActed.Should().BeFalse();
    }
    [Fact]
    public async Task CounterGuardCommandRequiresOwnerAndFixedClassAndConsumesOneAction()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var ally = Ally("ally", "Mina", "Guard", 100, speed: 15);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 10);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(porteur, SideBattleRank.Back), (ally, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)], run: run);
        var handler = new ArmCounterGuardCommandHandler(RepositoryWith(run), EmptyDriver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>());

        await FluentActions.Awaiting(() => handler.Handle(
            new(run.Id.Value, Guid.NewGuid(), porteur.Id.Value), default))
            .Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => handler.Handle(
            new(run.Id.Value, run.PlayerId, ally.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
        combat.CounterGuardProtectorId.Should().BeNull();
        combat.TurnStateOf(porteur.Id.Value).HasActed.Should().BeFalse();

        var response = await handler.Handle(new(run.Id.Value, run.PlayerId, porteur.Id.Value), default);
        var ready = response.Events.Should().ContainSingle().Which;
        ready.SkillKey.Should().Be(TacticalCombat.CounterGuardSkillKey);
        ready.Visual.Should().Be("guard");
        response.Combat.ActiveCombatantId.Should().Be(ally.Id.Value);
        response.Combat.CounterGuard.Should().Be(new CounterGuardDto(porteur.Id.Value,
            Active: true, Available: false, "Le Porteur n’a pas la main."));

        await FluentActions.Awaiting(() => handler.Handle(
            new(run.Id.Value, run.PlayerId, porteur.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public void SpecificGardienneProtectionTakesPrecedenceWithoutConsumingCounterGuard()
    {
        var porteur = Ally("character.player.self", "Porteur", "Protagonist", 100, speed: 20);
        var guard = Ally("guard", "Mané", "Guard", 100, speed: 15);
        var rear = Ally("rear", "Mina", "Support", 100, speed: 5);
        var strike = Skill("test.shared-ward", "Physical");
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, [strike], speed: 10);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        var combat = Make([(porteur, SideBattleRank.Back), (guard, SideBattleRank.Front), (rear, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], allySupport: true);
        combat.ArmCounterGuard(porteur.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.CallAllySupport(guard.Id.Value, rear.Id.Value);
        combat.AdvanceToNextCombatant();

        var resolver = new CombatSkillEffectResolver();
        var first = resolver.Resolve(combat, enemy, strike, [rear]);

        first.AllyRedirects.Should().ContainSingle()
            .Which.Should().Be(new AllyRedirectDto(rear.Id.Value, guard.Id.Value));
        first.FollowUpEvents.Should().BeNull();
        combat.ActiveInterception.Should().BeNull();
        combat.CounterGuardProtectorId.Should().Be(porteur.Id.Value);

        var second = resolver.Resolve(combat, enemy, strike, [rear]);
        second.AllyRedirects.Should().ContainSingle()
            .Which.Should().Be(new AllyRedirectDto(rear.Id.Value, porteur.Id.Value, "CounterGuard"));
        combat.CounterGuardProtectorId.Should().BeNull();
    }

}
