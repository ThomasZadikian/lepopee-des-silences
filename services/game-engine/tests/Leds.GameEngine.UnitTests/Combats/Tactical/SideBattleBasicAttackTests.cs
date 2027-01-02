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
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public async Task AttackWithoutLearnedSpellsUsesCurrentAttackAndDefenseButNoAffinityOrManaCost()
    {
        var hero = Combatant.Create(CombatantId.New(), "hero", "Héros", CombatantSide.Player,
            "Fighter", 100, 100, 0, 0, 0, 0, [], attackPower: 12, speed: 20,
            focus: 0, naturalEmotionalType: EmotionalType.Silence);
        var target = Combatant.CreateEnemy("enemy", "Cible", "Guard", 100,
            startingGuard: 4, defense: 20, speed: 1, naturalEmotionalType: EmotionalType.Effroi);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front)], [(target, SideBattleRank.Front)], run: run);
        hero.ApplyStatusEffect(Modifier("strong", CombatStat.AttackPower, 7));
        hero.ApplyStatusEffect(Modifier("tax", CombatStat.FlatManaCostBonus, 30));
        target.ApplyStatusEffect(Modifier("evasion", CombatStat.Evasion, 100));

        var shown = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single();
        shown.Combatant.Skills.Should().BeEmpty();
        shown.BasicAttack!.Damage.Should().Be(19);
        shown.BasicAttack.LegalTargetIds.Should().Equal(target.Id.Value);
        shown.BasicAttack.TargetPreviews.Should().ContainSingle()
            .Which.Should().Be(new TacticalTargetPreviewDto(target.Id.Value, "Damage", 6, GuardAbsorbed: 4));

        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var response = await handler.Handle(new(run.Id.Value, TacticalBasicAttack.Key, target.Id.Value,
            ConfirmVitalitySacrifice: false, ActorId: hero.Id.Value), default);

        var attack = response.Events.Should().ContainSingle().Which;
        (attack.SkillKey, attack.SkillName).Should().Be((TacticalBasicAttack.Key, TacticalBasicAttack.Name));
        var hit = attack.Impacts.Should().ContainSingle(impact => impact.CombatantId == target.Id.Value).Which;
        (hit.VitalityDelta, hit.GuardAbsorbed).Should().Be((6, 4));
        hit.Missed.Should().BeFalse();
        hero.CurrentVitality.Should().Be(100);
        hero.Mana.Should().Be(0);
        target.CurrentVitality.Should().Be(94);
        response.LogEntries.Should().NotContain(entry => entry.Type == "CriticalHit" || entry.Type == "AttackMissed" || entry.Type == "ImmuneHit");
    }

    [Fact]
    public async Task MinaUsesPhysicalStatsAndPhysicalReachForHerBasicAttack()
    {
        var mina = Combatant.Create(CombatantId.New(), "custom.mina", "Mina", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 0, 0, [], attackPower: 12, speed: 20,
            magicAttack: 99, sourceDefinitionKey: "character.mina");
        var enemy = Combatant.CreateEnemy("near", "Cible avant", "Guard", 100,
            startingGuard: 4, defense: 8, magicDefense: 99, speed: 1);
        var far = Combatant.CreateEnemy("far", "Cible arrière", "Guard", 100, speed: 1);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(mina, SideBattleRank.Back)], [(enemy, SideBattleRank.Front), (far, SideBattleRank.Back)], run: run);
        var projected = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().BasicAttack!;
        projected.Damage.Should().Be(12);
        projected.Category.Should().Be("Physical");
        projected.LegalTargetIds.Should().Equal(enemy.Id.Value);
        projected.TargetPreviews.Should().ContainSingle()
            .Which.Should().Be(new TacticalTargetPreviewDto(enemy.Id.Value, "Damage", 5, GuardAbsorbed: 4));

        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var response = await handler.Handle(new(run.Id.Value, TacticalBasicAttack.Key, enemy.Id.Value,
            ConfirmVitalitySacrifice: false, ActorId: mina.Id.Value), default);
        var attack = response.Events.Should().ContainSingle().Which;
        attack.Visual.Should().Be(TacticalActionVisual.MinaBear);
        var hit = attack.Impacts.Should().ContainSingle(impact => impact.CombatantId == enemy.Id.Value).Which;
        (hit.VitalityDelta, hit.GuardAbsorbed).Should().Be((5, 4));
    }

    [Fact]
    public async Task HizumiUsesPhysicalAttackRegardlessOfMagicBuffWithoutChangingNativeReach()
    {
        var hero = Combatant.Create(CombatantId.New(), "custom.hero", "Héros", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 0, 0, attackPower: 5, speed: 20,
            magicAttack: 24, sourceDefinitionKey: "character.mane");
        var target = Combatant.CreateEnemy("enemy", "Cible", "Guard", 100,
            startingGuard: 4, defense: 500, magicDefense: 20, speed: 1);
        var far = Combatant.CreateEnemy("far", "Cible arrière", "Guard", 100, speed: 1);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Back)], [(target, SideBattleRank.Front), (far, SideBattleRank.Back)], run: run);
        hero.ApplyStatusEffect(Modifier("strong", CombatStat.MagicAttack, 7));

        var projected = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().BasicAttack!;
        projected.Damage.Should().Be(5);
        projected.Category.Should().Be("Physical");
        projected.LegalTargetIds.Should().Equal(target.Id.Value);
        projected.TargetPreviews.Should().ContainSingle()
            .Which.Should().Be(new TacticalTargetPreviewDto(target.Id.Value, "Damage", 0, GuardAbsorbed: 1));

        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var response = await handler.Handle(new(run.Id.Value, TacticalBasicAttack.Key, target.Id.Value,
            ConfirmVitalitySacrifice: false, ActorId: hero.Id.Value), default);
        var hit = response.Events.Should().ContainSingle().Which.Impacts
            .Should().ContainSingle(impact => impact.CombatantId == target.Id.Value).Which;
        (hit.VitalityDelta, hit.GuardAbsorbed).Should().Be((0, 1));
        hero.Mana.Should().Be(0);
    }

    [Fact]
    public void EnemyWithNoSpellsCanAttackAndThePorteurCanInterceptTheLandedHit()
    {
        var porteur = Combatant.Create(CombatantId.New(), "character.player.self", "Porteur", CombatantSide.Player,
            "Protagonist", 100, 100, 0, 0, 0, 0, [], attackPower: 15, speed: 20);
        var mina = Ally("mina", "Mina", "Support", 10, speed: 2);
        var opponent = Combatant.CreateEnemy("enemy", "Adversaire", "Guard", 100, attackPower: 17, speed: 10);
        var battle = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
            [(opponent, SideBattleRank.Front)]);
        battle.ArmCounterGuard(porteur.Id.Value);
        battle.AdvanceToNextCombatant();

        var shown = TacticalCombatRuntimeDto.FromDomain(battle).Enemies.Single();
        shown.BasicAttack!.Damage.Should().Be(17);
        shown.BasicAttack.LegalTargetIds.Should().Contain(mina.Id.Value);
        shown.Combatant.Skills.Should().BeEmpty();

        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(battle);
        var action = result.Events.Single(entry => entry.SkillKey == TacticalBasicAttack.Key);
        action.AllyRedirects.Should().ContainSingle().Which.ProtectorId.Should().Be(porteur.Id.Value);
        action.Impacts.Single(impact => impact.CombatantId == porteur.Id.Value).VitalityDelta.Should().Be(17);
        mina.CurrentVitality.Should().Be(10);
        porteur.CurrentVitality.Should().Be(83);
    }

    [Fact]
    public void BasicAttackProjectionUsesRankAndOpeningLawWhileRemainingOutsideTheSkillInventory()
    {
        var hero = Ally("hero", "Hero", "Fighter", 100, [], speed: 20);
        var near = Combatant.CreateEnemy("near", "Avant", "Guard", 100, speed: 5);
        var far = Combatant.CreateEnemy("far", "Arrière", "Guard", 100, speed: 4);
        var fight = Make([(hero, SideBattleRank.Back)], [(near, SideBattleRank.Front), (far, SideBattleRank.Back)]);
        TacticalCombatRuntimeDto.FromDomain(fight).Allies.Single().BasicAttack!.LegalTargetIds.Should().Equal(near.Id.Value);
        var withLaw = Make([(hero, SideBattleRank.Back)], [(near, SideBattleRank.Front)], tapisPropreEnabled: true);
        var projected = TacticalCombatRuntimeDto.FromDomain(withLaw).Allies.Single().BasicAttack!;
        projected.LegalTargetIds.Should().BeEmpty();
        projected.UnavailableReason.Should().Contain("Tapis Propre");
    }

    private static CombatStatusEffect Modifier(string key, CombatStat stat, int magnitude) =>
        CombatStatusEffect.Create(key, key, StatusEffectKind.StatModifier, 0, 0, magnitude: magnitude,
            stat: stat, isPermanent: true);
}
