using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData(SideBattleRank.Front, SideBattleRank.Front, true)]
    [InlineData(SideBattleRank.Front, SideBattleRank.Middle, true)]
    [InlineData(SideBattleRank.Front, SideBattleRank.Back, true)]
    [InlineData(SideBattleRank.Middle, SideBattleRank.Front, true)]
    [InlineData(SideBattleRank.Middle, SideBattleRank.Middle, true)]
    [InlineData(SideBattleRank.Middle, SideBattleRank.Back, false)]
    [InlineData(SideBattleRank.Back, SideBattleRank.Front, true)]
    [InlineData(SideBattleRank.Back, SideBattleRank.Middle, false)]
    [InlineData(SideBattleRank.Back, SideBattleRank.Back, false)]
    public void PhysicalReachDependsOnRanksAndNotOnSlots(
        SideBattleRank source, SideBattleRank target, bool reachable)
    {
        SideBattleRanks.CanReachPhysically(source, target).Should().Be(reachable);
        var strike = Skill("test.strike", "Physical");
        var magic = Skill("test.magic", "Magic");
        var ally = Ally("hero", "Hero", "Fighter", 30, [strike, magic], speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, [strike], speed: 5);
        var combat = Make([(ally, source)], [(enemy, target)]);

        SideBattleTargeting.LegalCenters(combat, ally, strike).Any().Should().Be(reachable);
        SideBattleTargeting.ResolveTargets(combat, ally, strike, enemy.Id.Value)
            .Any().Should().Be(reachable);
        SideBattleTargeting.LegalCenters(combat, ally, magic).Should().ContainSingle()
            .Which.Should().BeSameAs(enemy);

        var dto = TacticalCombatRuntimeDto.FromDomain(combat);
        dto.Allies.Single().Rank.Should().Be(SideBattleRanks.WireName(source));
        dto.Allies.Single().Combatant.Skills.Single(skill => skill.Key == strike.Key).LegalTargetIds!
            .Any().Should().Be(reachable);
    }

    [Fact]
    public void DamagePreviewUsesRealAffinityAndGuardWithoutSpendingOrPreRollingTheAction()
    {
        var strike = CombatantSkill.Create(
            "test.silence", "Silence", "Damage", "SingleEnemy", "DamageVitality",
            manaCost: 3, chargeCost: 0, basePower: 20, emotionalRegister: "Silence");
        var hero = Combatant.Create(CombatantId.New(), "hero", "Hero", CombatantSide.Player,
            "Fighter", 30, 30, 0, 0, 10, 0, [strike], attackPower: 20, speed: 20);
        var weak = Combatant.CreateEnemy("weak", "Weak", "Guard", 50, startingGuard: 4, defense: 20,
            speed: 1, naturalEmotionalType: EmotionalType.Melancolie);
        var resistant = Combatant.CreateEnemy("resistant", "Resistant", "Guard", 50, startingGuard: 5, defense: 20,
            speed: 1, naturalEmotionalType: EmotionalType.Folie);
        var immune = Combatant.CreateEnemy("immune", "Immune", "Caster", 50, defense: 20,
            speed: 1, naturalEmotionalType: EmotionalType.Effroi);
        var combat = Make([(hero, SideBattleRank.Front)],
            [(weak, SideBattleRank.Front), (resistant, SideBattleRank.Middle), (immune, SideBattleRank.Back)]);

        var dto = TacticalCombatRuntimeDto.FromDomain(combat);
        var previews = dto.Allies.Single().Combatant.Skills.Single().TargetPreviews;
        previews.Should().BeEquivalentTo(new TacticalTargetPreviewDto[]
        {
            new(weak.Id.Value, "Damage", 26, "Weak", 4),
            new(resistant.Id.Value, "Damage", 10, "Resistant", 5),
            new(immune.Id.Value, "Damage", 0, "Immune"),
        });
        TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().Combatant.Skills.Single()
            .TargetPreviews.Should().BeEquivalentTo(previews);
        hero.Mana.Should().Be(10);
        combat.HitCounter.Should().Be(0);
        combat.HasFirstHitLanded.Should().BeFalse();
        combat.TurnStateOf(hero.Id.Value).HasActed.Should().BeFalse();
        weak.CurrentVitality.Should().Be(50);
        weak.Guard.Should().Be(4);
    }

    [Fact]
    public async Task TapisPropreBlocksOnlyFirstActivationEvenWhenTheFrontFighterPassesWithoutMoving()
    {
        var strike = Skill("skill.basic.strike", "Physical");
        var hero = Ally("hero", "Hero", "Fighter", 60, [strike], speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, [strike], speed: 5);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front)], [(enemy, SideBattleRank.Back)], run: run, tapisPropreEnabled: true);
        var repo = RepositoryWith(run);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        effects.Setup(resolver => resolver.Resolve(combat, hero, strike,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.Single() == enemy)))
            .Returns(new CombatSkillEffectResolution([]));
        var skillHandler = new UseTacticalSkillCommandHandler(repo, effects.Object,
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var endTurn = new EndTacticalTurnCommandHandler(repo,
            new TacticalEnemyTurnDriver(effects.Object, Mock.Of<IClock>(), []),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>());

        // The foe would be in reach from Front. The first-turn law is a distinct block.
        var openingSkill = TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().Combatant.Skills.Single();
        openingSkill.LegalTargetIds.Should().BeEmpty();
        openingSkill.UnavailableReason.Should().Contain("Loi du Tapis Propre");
        await FluentActions.Awaiting(() => skillHandler.Handle(
            new(run.Id.Value, strike.Key, enemy.Id.Value, ActorId: hero.Id.Value), default))
            .Should().ThrowAsync<ConflictException>().WithMessage("*Loi du Tapis Propre*");

        var resumed = await endTurn.Handle(new(run.Id.Value, hero.Id.Value), default);
        resumed.Combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        resumed.Combat.Allies.Single().Rank.Should().Be("front");
        var resumedSkill = resumed.Combat.Allies.Single().Combatant.Skills.Single();
        resumedSkill.UnavailableReason.Should().BeNull();
        resumedSkill.LegalTargetIds.Should().Equal(enemy.Id.Value);
        hero.HasActedThisCombat.Should().BeFalse("waiting ends an activation, it does not perform an action");

        var landed = await skillHandler.Handle(new(run.Id.Value, strike.Key, enemy.Id.Value, ActorId: hero.Id.Value), default);
        landed.Events.Should().ContainSingle().Which.SkillKey.Should().Be(strike.Key);
        effects.VerifyAll();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StarterWeaponNeutralityIsPersistedAndOnlyAffectsTheBasicAttack(
        bool hasStarterWeapon, bool applyOffensiveOverride)
    {
        var strike = Skill("skill.basic.strike", "Physical");
        var other = Skill("test.other", "Physical");
        var ally = Combatant.Create(CombatantId.New(), "hero", "Hero", CombatantSide.Player,
            "Fighter", 50, 50, 0, 0, 10, 0, [strike, other], speed: 20,
            naturalEmotionalType: EmotionalType.Memoire);
        ally.ApplyEquipmentCombatModifiers(hitChanceBonusPercent: 10, 0, 0);
        if (applyOffensiveOverride)
            ally.ApplyAttackTypeOverride(EmotionalType.Memoire);
        var enemy = Combatant.CreateEnemy("sentinelle", "Sentinelle", "Guard", 25, speed: 5,
            naturalEmotionalType: EmotionalType.Silence);
        var equipment = hasStarterWeapon
            ? new Dictionary<Guid, IReadOnlyCollection<string>>
            {
                [ally.Id.Value] = ["item.starter.porteur.weapon", "behavior:neutral-basic-attack|item.starter.porteur.weapon"],
            }
            : null;
        var fight = Make([(ally, SideBattleRank.Front)], [(enemy, SideBattleRank.Back)], equippedItemKeys: equipment);
        var restored = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value),
            TestEmotionalAffinityMatrix.Create());
        var restoredAlly = restored.Allies.Single();
        var restoredEnemy = restored.Enemies.Single();
        var projected = TacticalCombatRuntimeDto.FromDomain(restored).Allies.Single().Combatant;
        var isNeutral = hasStarterWeapon && !applyOffensiveOverride;
        projected.EffectiveAttackRegister.Should().Be(isNeutral ? "neutral" : "memoire");
        var attack = projected.Skills.Single(s => s.Key == strike.Key);
        attack.Category.Should().Be("Physical");
        var preview = attack.TargetPreviews!.Single();
        var otherPreview = projected.Skills.Single(s => s.Key == other.Key).TargetPreviews!.Single();
        otherPreview.Effectiveness.Should().Be("Immune");
        var before = restoredEnemy.CurrentVitality;
        new CombatSkillEffectResolver().Resolve(restored, restoredAlly, strike, [restoredEnemy]);
        if (isNeutral)
        {
            preview.Effectiveness.Should().NotBe("Immune");
            preview.Amount.Should().BeGreaterThan(0);
            restoredEnemy.CurrentVitality.Should().BeLessThan(before);
        }
        else
        {
            preview.Effectiveness.Should().Be("Immune");
            preview.Amount.Should().Be(0);
            restoredEnemy.CurrentVitality.Should().Be(before);
        }
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 12)]
    public void SkillAndItemHealingPreviewsRespectMissingVitalityAndSkillOnlyBlocking(
        bool healingBlocked, int expectedSkillHeal)
    {
        var heal = CombatantSkill.Create("test.heal", "Heal", "Heal", "SingleAlly", "RestoreVitality",
            manaCost: 0, chargeCost: 0, basePower: 50, emotionalRegister: "Neutral",
            basePowerIsPercentOfMaxVitality: true);
        var support = Ally("support", "Support", "Support", 30, [heal], speed: 20);
        var wounded = Ally("wounded", "Wounded", "Guard", 40, speed: 7);
        wounded.ApplyVitalityDamage(12);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 1);
        var combat = Make([(support, SideBattleRank.Front), (wounded, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)], healingBlocked: healingBlocked);
        var potion = new CombatUsableItemDto(Guid.NewGuid(), "test.potion", "Potion",
            "HealPercent", 20, 1, "SingleAlly", "Single");

        var dto = TacticalCombatRuntimeDto.FromDomain(combat, [potion]);

        dto.Allies.First().Combatant.Skills.Single().TargetPreviews.Should()
            .BeEquivalentTo(new TacticalTargetPreviewDto[]
            {
                new(support.Id.Value, "Heal", 0),
                new(wounded.Id.Value, "Heal", expectedSkillHeal),
            });
        dto.UsableBattleItems.Single().TargetPreviews.Should()
            .BeEquivalentTo(new TacticalTargetPreviewDto[]
            {
                new(support.Id.Value, "Heal", 0),
                new(wounded.Id.Value, "Heal", 8),
            });
        wounded.CurrentVitality.Should().Be(28);
        new CombatSkillEffectResolver().Resolve(combat, support, heal, [wounded]);
        wounded.CurrentVitality.Should().Be(28 + expectedSkillHeal);
    }

    [Fact]
    public void CannotCatchAForbiddenRankWithAnAreaAttack()
    {
        var cross = Skill("test.swing", "Physical", TacticalAreaShape.Diamond);
        var ally = Ally("hero", "Hero", "Fighter", 30, [cross], speed: 20);
        var middle = Combatant.CreateEnemy("middle", "Middle", "Guard", 25);
        var back = Combatant.CreateEnemy("back", "Back", "Caster", 25);
        var combat = Make([(ally, SideBattleRank.Middle)],
            [(middle, SideBattleRank.Middle), (back, SideBattleRank.Back)]);

        SideBattleTargeting.ResolveTargets(combat, ally, cross, middle.Id.Value)
            .Should().ContainSingle().Which.Should().BeSameAs(middle);
        SideBattleTargeting.ResolveTargets(combat, ally, cross, back.Id.Value)
            .Should().BeEmpty();
    }

    [Fact]
    public void AnArenaWidePhysicalEffectCannotHitAnOpposingRearRankFromTheRear()
    {
        var physical = Skill("test.arena-physical", "Physical", TacticalAreaShape.Map);
        var magic = Skill("test.arena-magic", "Magic", TacticalAreaShape.Map);
        var ally = Ally("hero", "Hero", "Fighter", 30, [physical, magic], speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var combat = Make([(ally, SideBattleRank.Back)], [(enemy, SideBattleRank.Back)]);

        SideBattleTargeting.ResolveTargets(combat, ally, physical, ally.Id.Value)
            .Should().NotContain(enemy);
        SideBattleTargeting.ResolveTargets(combat, ally, magic, ally.Id.Value)
            .Should().Contain(enemy);
    }

    [Fact]
    public void ADirectMoveConsumesTheActionAndSurvivesPersistence()
    {
        var hero = Ally("z.hero", "Hero", "Fighter", 30, speed: 20);
        var companion = Ally("a.companion", "Companion", "Support", 30, speed: 15);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Back)], [(enemy, SideBattleRank.Front)]);

        combat.LegalVoluntaryMoveRanks(hero).Should().Equal(SideBattleRank.Middle, SideBattleRank.Back);
        combat.LegalVoluntaryMoveRanks(companion).Should().BeEmpty();
        TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single(unit => unit.Combatant.Id == hero.Id.Value)
            .LegalMoveRanks.Should().Equal("middle", "back");

        combat.MoveActiveCombatantToRank(SideBattleRank.Back);
        combat.LegalVoluntaryMoveRanks(hero).Should().BeEmpty();
        combat.PositionOf(hero.Id.Value).Should().Be(new SideBattlePosition(SideBattleRank.Back, 0));
        combat.TurnStateOf(hero.Id.Value).HasActed.Should().BeTrue();
        combat.Invoking(c => c.MoveActiveCombatantToRank(SideBattleRank.Middle)).Should().Throw<DomainException>();
        combat.Invoking(c => c.Flee()).Should().Throw<DomainException>();

        var restored = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value),
            TestEmotionalAffinityMatrix.Create());
        var dto = TacticalCombatRuntimeDto.FromDomain(restored);

        dto.Allies.Single(unit => unit.Combatant.Id == hero.Id.Value).Rank.Should().Be("back");
        dto.Allies.Single(unit => unit.Combatant.Id == hero.Id.Value).Slot.Should().Be(0);
        dto.Allies.Single(unit => unit.Combatant.Id == companion.Id.Value).Slot.Should().Be(1);
        restored.Protagonist!.Id.Should().Be(hero.Id);
        restored.ActiveCombatantId.Should().Be(hero.Id.Value);
        restored.TurnStateOf(hero.Id.Value).HasActed.Should().BeTrue();
    }

    [Fact]
    public void RehydratesOriginalRankEncodingAndRejectsLegacyGridFight()
    {
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 20);
        var companion = Ally("companion", "Companion", "Support", 30, speed: 15);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var combat = Make([(hero, SideBattleRank.Back), (companion, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Middle)], canFlee: true);
        var oldSave = TacticalCombatPersistenceMapper.ToEntity(combat, combat.RunId.Value);
        oldSave.TacticalPositionsCsv = $"{hero.Id.Value}:1,0,East;{companion.Id.Value}:2,1,North;{enemy.Id.Value}:5,0,West";
        oldSave.TacticalTurnStatesCsv = $"{hero.Id.Value}:0,0;{companion.Id.Value}:1,1;{enemy.Id.Value}:0,0";

        var restored = TacticalCombatPersistenceMapper.ToDomain(oldSave, TestEmotionalAffinityMatrix.Create());

        restored.PositionOf(hero.Id.Value).Should().Be(new SideBattlePosition(SideBattleRank.Back, 0));
        restored.PositionOf(companion.Id.Value).Should().Be(new SideBattlePosition(SideBattleRank.Middle, 1));
        restored.PositionOf(enemy.Id.Value).Should().Be(new SideBattlePosition(SideBattleRank.Middle, 0));
        restored.TurnStateOf(companion.Id.Value).HasActed.Should().BeTrue();
        restored.CanFlee.Should().BeTrue();

        oldSave.TacticalOriginX = 0;
        TacticalCombatPersistenceMapper.IsFormation(oldSave).Should().BeFalse();
        FluentActions.Invoking(() => TacticalCombatPersistenceMapper.ToDomain(
            oldSave, TestEmotionalAffinityMatrix.Create())).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ABlockedEnemyAdvancesInsteadOfStrikingInTheSameTurn()
    {
        var strike = Skill("test.strike", "Physical");
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, [strike], speed: 30);
        var hero = Ally("hero", "Hero", "Fighter", 30, [strike], speed: 15);
        var combat = Make([(hero, SideBattleRank.Back)], [(enemy, SideBattleRank.Back)]);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        var driver = new TacticalEnemyTurnDriver(effects.Object, Mock.Of<IClock>(), []);

        var result = driver.PlayWhileEnemyHasInitiative(combat);

        result.Events.Select(evt => evt.Kind).Should().Equal(TacticalCombatEventDto.TurnKind, TacticalCombatEventDto.MoveKind);
        result.Events[1].Rank.Should().Be("middle");
        combat.RankOf(enemy).Should().Be(SideBattleRank.Middle);
        combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        effects.VerifyNoOtherCalls();
    }

    [Fact]
    public void EnemyMayChooseAnotherReachableTargetInsteadOfTheBestUnreachableOne()
    {
        var strike = Skill("test.strike", "Physical");
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, [strike], speed: 30);
        var support = Ally("support", "Support", "Support", 30, speed: 15);
        var guard = Ally("guard", "Guard", "Guard", 80, speed: 14);
        var combat = Make([(support, SideBattleRank.Back), (guard, SideBattleRank.Front)], [(enemy, SideBattleRank.Back)]);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        effects.Setup(resolver => resolver.Resolve(combat, enemy, strike,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.Single() == guard)))
            .Returns(new CombatSkillEffectResolution([]));
        var driver = new TacticalEnemyTurnDriver(effects.Object, Mock.Of<IClock>(), []);

        var result = driver.PlayWhileEnemyHasInitiative(combat);

        result.Events.Select(evt => evt.Kind).Should().Equal(TacticalCombatEventDto.TurnKind, TacticalCombatEventDto.SkillKind);
        var action = result.Events[1];
        action.Kind.Should().Be(TacticalCombatEventDto.SkillKind);
        action.TargetId.Should().Be(guard.Id.Value);
        action.Options.Should().Equal([strike.DisplayName, TacticalBasicGuard.Name]);
        combat.RankOf(enemy).Should().Be(SideBattleRank.Back);
        effects.VerifyAll();
    }

    [Fact]
    public void DefeatingAFighterDoesNotSkipTheNextActivation()
    {
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 30);
        var companion = Ally("companion", "Companion", "Guard", 25, speed: 15);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 20);
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)]);

        combat.AdvanceToNextCombatant();
        hero.ApplyVitalityDamage(hero.CurrentVitality);
        combat.OnCombatantDefeated(hero.Id.Value);
        combat.ActiveCombatantId.Should().Be(enemy.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.ActiveCombatantId.Should().Be(companion.Id.Value);
    }

    [Fact]
    public void RevivingRestoresTheReservedSpotWithoutMovingInitiative()
    {
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 30);
        var companion = Ally("companion", "Companion", "Guard", 25, speed: 15);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 20);
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)]);
        var slot = combat.PositionOf(companion.Id.Value);
        companion.ApplyVitalityDamage(companion.CurrentVitality);
        combat.OnCombatantDefeated(companion.Id.Value);

        combat.Revive(companion.Id.Value, 10);
        combat.PositionOf(companion.Id.Value).Should().Be(slot);
        combat.ActiveCombatantId.Should().Be(hero.Id.Value);
        combat.InitiativeOrder.Should().NotContain(companion.Id.Value);
        combat.AdvanceToNextCombatant();
        combat.AdvanceToNextCombatant();
        combat.InitiativeOrder.Should().Contain(companion.Id.Value);
    }

    [Fact]
    public void OnlyAnUnspentRearActivationCanFleeANormalEncounter()
    {
        var hero = Ally("hero", "Hero", "Fighter", 30, speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        var combat = Make([(hero, SideBattleRank.Back)], [(enemy, SideBattleRank.Front)], canFlee: true);
        TacticalCombatRuntimeDto.FromDomain(combat).CanFlee.Should().BeTrue();

        combat.Flee();

        combat.Status.Should().Be(CombatStatus.Escaped);
        combat.RankOf(hero).Should().Be(SideBattleRank.Back);
    }

    [Fact]
    public async Task SkillEndpointRejectsPhysicalReachAndAdvancesAfterAValidSpell()
    {
        var strike = Skill("test.strike", "Physical");
        var magic = Skill("test.magic", "Magic");
        var hero = Ally("hero", "Hero", "Fighter", 30, [strike, magic], speed: 30);
        var companion = Ally("companion", "Companion", "Support", 30, speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, [strike], speed: 5);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Back), (companion, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Back)], run: run);
        var repo = RepositoryWith(run);
        var effects = new Mock<ICombatSkillEffectResolver>(MockBehavior.Strict);
        effects.Setup(resolver => resolver.Resolve(combat, hero, magic,
                It.Is<IReadOnlyCollection<Combatant>>(targets => targets.Count == 1 && targets.Single() == enemy)))
            .Returns(new CombatSkillEffectResolution([]));
        var handler = new UseTacticalSkillCommandHandler(repo, effects.Object,
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());

        await FluentActions.Awaiting(() => handler.Handle(
            new(run.Id.Value, strike.Key, enemy.Id.Value, ActorId: hero.Id.Value), default))
            .Should().ThrowAsync<ConflictException>();
        combat.ActiveCombatantId.Should().Be(hero.Id.Value);

        var result = await handler.Handle(new(run.Id.Value, magic.Key, enemy.Id.Value, ActorId: hero.Id.Value), default);
        result.Combat.ActiveCombatantId.Should().Be(companion.Id.Value);
        result.Events.Should().ContainSingle().Which.SkillKey.Should().Be(magic.Key);
        effects.VerifyAll();
    }

    [Fact]
    public async Task ItemEndpointAllowsARearAllyToHealAndHandsOffTheActivation()
    {
        var hero = Ally("hero", "Hero", "Fighter", 100, speed: 30);
        var companion = Ally("companion", "Companion", "Support", 100, speed: 20);
        var enemy = Combatant.CreateEnemy("enemy", "Enemy", "Guard", 25, speed: 5);
        companion.ApplyVitalityDamage(50);
        var run = TestGameEngineFactory.CreateRun();
        var combat = Make([(hero, SideBattleRank.Front), (companion, SideBattleRank.Back)],
            [(enemy, SideBattleRank.Front)], run: run);
        var heal = RunItem.Create("item.heal", "Soin", "Test", RunItemType.Consumable,
            default, 1, RunItemEffectType.Heal, 10);
        run.AddRunItem(heal);
        var handler = new UseTacticalItemCommandHandler(RepositoryWith(run), Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), Mock.Of<ICombatSkillEffectResolver>(), EmptyDriver());

        var result = await handler.Handle(new(run.Id.Value, heal.Id.Value, companion.Id.Value, hero.Id.Value), default);

        companion.CurrentVitality.Should().Be(60);
        result.Combat.ActiveCombatantId.Should().Be(companion.Id.Value);
        result.Events.Should().ContainSingle().Which.Impacts.Should().ContainSingle()
            .Which.CombatantId.Should().Be(companion.Id.Value);
    }

    private static IRunRepository RepositoryWith(Run run)
    {
        var repo = new Mock<IRunRepository>();
        repo.Setup(repository => repository.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        return repo.Object;
    }

    private static ITacticalEnemyTurnDriver EmptyDriver() =>
        Mock.Of<ITacticalEnemyTurnDriver>(driver => driver.PlayWhileEnemyHasInitiative(It.IsAny<TacticalCombat>())
            == new TacticalEnemyTurnsResult(Array.Empty<Leds.GameEngine.Application.Combats.Actions.CombatLogEntryDto>(),
                Array.Empty<TacticalCombatEventDto>()));

    private static Combatant Ally(string key, string name, string role, int vitality,
        IReadOnlyCollection<CombatantSkill>? skills = null, int speed = 10) =>
        Combatant.Create(CombatantId.New(), key, name, CombatantSide.Player, role, vitality,
            vitality, 0, 0, 0, 0, skills, speed: speed);

    private static CombatantSkill Skill(string key, string category,
        TacticalAreaShape shape = TacticalAreaShape.Single) => CombatantSkill.Create(
        key, key, "Damage", "SingleEnemy", "Damage",
        manaCost: 0, chargeCost: 0, basePower: 5, category: category,
        tacticalAreaShape: shape, emotionalRegister: "Neutral");

    private static TacticalCombat Make(
        (Combatant Actor, SideBattleRank Rank)[] allies,
        (Combatant Actor, SideBattleRank Rank)[] enemies, bool canFlee = false, Run? run = null,
        bool healingBlocked = false, bool tapisPropreEnabled = false,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<string>>? equippedItemKeys = null, bool allySupport = false,
        CounterGuardTalents talents = CounterGuardTalents.None)
    {
        var combat = TacticalCombat.Create(
            CombatId.New(), run?.Id ?? RunId.New(), run?.CurrentRoom.Id ?? RoomId.New(),
            run?.CurrentRoom.CurrentSelectedNode?.Id ?? run?.CurrentRoom.Nodes.First().Id ?? NodeId.New(),
            [.. allies.Select((tuple, slot) => (tuple.Actor, new SideBattlePosition(tuple.Rank, slot)))],
            [.. enemies.Select((tuple, slot) => (tuple.Actor, new SideBattlePosition(tuple.Rank, slot)))],
            DateTime.UtcNow, healingBlocked: healingBlocked, tapisPropreEnabled: tapisPropreEnabled,
            canFlee: canFlee, equippedItemKeys: equippedItemKeys, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(),
            allySupportGranted: allySupport, counterGuardTalents: talents);
        run?.StartTacticalCombat(combat);
        return combat;
    }
}
