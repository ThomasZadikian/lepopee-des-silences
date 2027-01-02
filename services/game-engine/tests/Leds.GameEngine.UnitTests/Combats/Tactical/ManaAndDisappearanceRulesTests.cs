using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    private static CombatantSkill CostlySkill() => CombatantSkill.Create(
        "test.costly","Sort coûteux","Damage","SingleEnemy","Damage",
        manaCost:20,chargeCost:1,basePower:10,emotionalRegister:"Neutral");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CannotSubstituteVitalityForMana_RegardlessOfFaction(bool heroActing)
    {
        var skill=CostlySkill();
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,
            "Fighter",100,100,0,0,3,1,[skill],speed:20,maxMana:50);
        var enemy=Combatant.Create(CombatantId.New(),"enemy","Ennemi",CombatantSide.Enemy,
            "Fighter",100,100,0,0,3,1,[skill],speed:1,maxMana:50);
        var battle=Make([(hero,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)]);
        var actor=heroActing?hero:enemy;
        var target=heroActing?enemy:hero;
        CombatBlindness.Apply(battle,target,actor,"test.blind");
        int mana=actor.Mana; decimal charge=actor.Charge;
        var resolve=()=>new CombatSkillEffectResolver().Resolve(battle,actor,skill,[target]);
        resolve.Should().Throw<DomainException>().WithMessage("*Mana insuffisant*");
        (actor.CurrentVitality,actor.Mana,actor.Charge,target.CurrentVitality)
            .Should().Be((100,mana,charge,100));
        actor.StatusEffects.Should().Contain(e=>e.Kind==StatusEffectKind.Blind,
            "a rejected cast cannot consume an existing status");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsufficientManaRejectsTheCommandEvenWithLegacySacrificeConfirmation(bool confirm)
    {
        var skill=CostlySkill();
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,
            "Fighter",100,100,0,0,3,1,[skill],speed:20,maxMana:50);
        var enemy=Combatant.CreateEnemy("enemy","Ennemi","Guard",100,speed:1);
        var run=TestGameEngineFactory.CreateRun();
        var battle=Make([(hero,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)],run:run);
        var shown=TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single().Combatant.Skills.Single();
        shown.LegalTargetIds.Should().BeEmpty();
        shown.UnavailableReason.Should().Contain("Mana insuffisant");
        int mana=hero.Mana;
        var handler=new UseTacticalSkillCommandHandler(RepositoryWith(run),new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(),Mock.Of<IRewardOfferRepository>(),Mock.Of<IClock>(),EmptyDriver());
        var act=async()=>await handler.Handle(new(run.Id.Value,skill.Key,enemy.Id.Value,
            ConfirmVitalitySacrifice:confirm,ActorId:hero.Id.Value),default);
        await act.Should().ThrowAsync<ConflictException>().WithMessage("*Mana insuffisant*");
        (hero.CurrentVitality,hero.Mana,hero.Charge,enemy.CurrentVitality).Should().Be((100,mana,1,100));
        battle.ActiveCombatantId.Should().Be(hero.Id.Value);
        battle.TurnStateOf(hero.Id.Value).HasActed.Should().BeFalse();
    }

    [Fact]
    public void EnemyWithInsufficientManaFallsBackToItsBasicAttackWithoutSacrifice()
    {
        var skill=CombatantSkill.Create("test.costly","Sort coûteux","Damage","SingleEnemy","Damage",20,0,99,
            emotionalRegister:"Neutral");
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,"Fighter",100,100,0,0,0,0,
            speed:1);
        var enemy=Combatant.Create(CombatantId.New(),"enemy","Ennemi",CombatantSide.Enemy,"Bruiser",100,100,0,0,0,0,
            [skill],attackPower:8,speed:20,maxMana:50);
        var battle=Make([(hero,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)]);
        var events=new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(),Mock.Of<IClock>(),[])
            .PlayWhileEnemyHasInitiative(battle).Events;
        events.Should().ContainSingle(e=>e.SkillKey==TacticalBasicAttack.Key);
        events.Should().NotContain(e=>e.SkillKey==skill.Key);
        enemy.CurrentVitality.Should().Be(100);
        enemy.Mana.Should().Be(2);
    }

    [Fact]
    public void FourPercentManaRegenerationOccursOnEachFightersOwnActivationOnlyAndCaps()
    {
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,"Fighter",100,100,0,0,94,0,
            speed:20,maxMana:100);
        var enemy=Combatant.Create(CombatantId.New(),"enemy","Ennemi",CombatantSide.Enemy,"Bruiser",100,100,0,0,91,0,
            speed:1,maxMana:100);
        var battle=Make([(hero,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)]);
        void Regen(Guid recipient,int amount)
        {
            var gains=Leds.GameEngine.Application.Runs.TacticalCombat.TacticalImpactRecorder.BuildTickEvents(battle)
                .SelectMany(e=>e.Impacts).Where(i=>i.ManaRestored>0).ToArray();
            if(amount==0)gains.Should().BeEmpty();
            else
            {
                gains.Should().ContainSingle();
                gains[0].CombatantId.Should().Be(recipient);
                gains[0].ManaRestored.Should().Be(amount);
            }
        }
        (hero.Mana,enemy.Mana).Should().Be((98,91));
        Regen(hero.Id.Value,4);
        battle.AdvanceToNextCombatant();
        (hero.Mana,enemy.Mana).Should().Be((98,95));
        Regen(enemy.Id.Value,4);
        battle.AdvanceToNextCombatant();
        (hero.Mana,enemy.Mana).Should().Be((100,95));
        Regen(hero.Id.Value,2);
        battle.AdvanceToNextCombatant();
        (hero.Mana,enemy.Mana).Should().Be((100,99));
        Regen(enemy.Id.Value,4);
        battle.AdvanceToNextCombatant();
        Regen(hero.Id.Value,0);
        battle.AdvanceToNextCombatant();
        (hero.Mana,enemy.Mana).Should().Be((100,100));
        Regen(enemy.Id.Value,1);
    }

    [Fact]
    public void DisappearanceAbsorbsExactlyOneLandedDirectAttackEvenAfterAnActivation()
    {
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,
            "Fighter",100,100,0,0,0,0,attackPower:12,speed:20);
        var enemy=PrologueEnemySkills.Watcher();
        var battle=Make([(hero,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)]);
        var resolver=new CombatSkillEffectResolver();
        resolver.Resolve(battle,enemy,enemy.Skills.Single(),[enemy]);
        battle.AdvanceToNextCombatant();
        battle.AdvanceToNextCombatant();
        PrologueEnemySkills.IsDisappeared(enemy).Should().BeTrue("the next attack, not the next clock tick, uses this shield");
        int clock=battle.StatusClockFor(enemy.Id.Value), beforeDot=enemy.CurrentVitality;
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.dot","Poison test",StatusEffectKind.DamageOverTime,
            clock,CombatTime.TicksPerTurn,magnitude:3,tickInterval:CombatTime.TicksPerTurn));
        enemy.TickStatusEffects(clock+CombatTime.TicksPerTurn);
        enemy.CurrentVitality.Should().Be(beforeDot-3);
        PrologueEnemySkills.IsDisappeared(enemy).Should().BeTrue("periodic damage still applies and does not consume Disparition");
        var projected=TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single().BasicAttack!;
        projected.LegalTargetIds.Should().Contain(enemy.Id.Value);
        projected.TargetPreviews!.Single().Amount.Should().Be(0);
        int hp=enemy.CurrentVitality,guard=enemy.Guard;
        resolver.Resolve(battle,hero,TacticalBasicAttack.Descriptor,[enemy]);
        (enemy.CurrentVitality,enemy.Guard).Should().Be((hp,guard));
        PrologueEnemySkills.IsDisappeared(enemy).Should().BeFalse();
        TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single().BasicAttack!.TargetPreviews!.Single().Amount
            .Should().BeGreaterThan(0);
        resolver.Resolve(battle,hero,TacticalBasicAttack.Descriptor,[enemy]);
        enemy.CurrentVitality.Should().BeLessThan(hp);
    }
}
