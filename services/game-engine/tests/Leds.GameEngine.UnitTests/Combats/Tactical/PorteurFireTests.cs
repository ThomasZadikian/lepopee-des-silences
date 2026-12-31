using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.UnitTests.Common.Factories;
namespace Leds.GameEngine.UnitTests.Combats.Tactical;
public sealed class PorteurFireTests
{
    [Fact]
    public void FirstBranchIsMasteryOfFireWithFiveValidatedTalents()
    {
        var tree=HeroTalentTrees.For("character.player.self")!;
        tree.Branches[0].Name.Should().Be("Maîtrise du feu");
        tree.Branches[0].Talents.Select(n=>n.Name).Should().Equal("Gerbes de flammes","Perce-défense","Lumière de l’aube","Lumière éclatante","Veille du porteur");
    }

    [Fact]
    public void GuardBypassProtectsIgnoredGuardAndOnlyActualHpCanBeDrained()
    {
        var split=CombatantRuntimeState.SplitDamage(8,14,10);
        split.Absorbed.Should().Be(4);split.VitalityDamage.Should().Be(4);
        var (battle,hero,ally,enemy,other)=Fight();
        enemy.GainGuard(14);
        var skill=hero.Skills.Single(x=>x.Key==PorteurInnate.Key);
        var before=enemy.CurrentVitality;var beforeHero=hero.CurrentVitality;
        var forecast=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(x=>x.Combatant.Id==hero.Id.Value).Combatant.Skills.Single(x=>x.Key==skill.Key).TargetPreviews!.Single(x=>x.TargetId==enemy.Id.Value);
        forecast.GuardAbsorbed.Should().Be(4);
        var result=new CombatSkillEffectResolver().Resolve(battle,hero,skill,[enemy]);
        enemy.Guard.Should().Be(10);
        (before-enemy.CurrentVitality).Should().BeGreaterThan(0);
        hero.CurrentVitality.Should().Be(beforeHero+(before-enemy.CurrentVitality)/2);
        enemy.StatusEffects.Should().ContainSingle(x=>x.Key==CampaignStatusCatalog.BurningKey);
        result.LogEntries.Should().Contain(x=>x.Type=="GuardBypassed");
    }

    [Fact]
    public void GerbesTargetsAllFoesVeilleAllLivingAlliesAndCompoundBuffRefreshes()
    {
        var (battle,hero,ally,enemy,other)=Fight();
        var volley=hero.Skills.Single(x=>x.Key==PorteurFireTalents.Gerbes);
        var vigil=hero.Skills.Single(x=>x.Key==PorteurFireTalents.Veille);
        volley.ManaCost.Should().Be(11);volley.BasePower.Should().Be(10);
        vigil.ManaCost.Should().Be(15);vigil.BasePower.Should().Be(0);
        ElementalCombatRules.SkillElement(volley).Should().Be(EmotionalType.Fire);
        var foes=SideBattleTargeting.ResolveTargets(battle,hero,volley,hero.Id.Value);
        foes.Should().BeEquivalentTo([enemy,other]);
        var friends=SideBattleTargeting.ResolveTargets(battle,hero,vigil,hero.Id.Value);
        friends.Should().BeEquivalentTo([hero,ally]);
        var resolver=new CombatSkillEffectResolver();
        var hp=ally.CurrentVitality;var mana=hero.Mana;
        resolver.Resolve(battle,hero,volley,foes);
        ally.CurrentVitality.Should().Be(hp);hero.Mana.Should().Be(mana-11);
        foreach(var foe in foes)foe.CurrentVitality.Should().BeLessThan(400);
        int attack=hero.EffectiveAttackPower,magic=hero.EffectiveMagicAttack;
        resolver.Resolve(battle,hero,vigil,friends);
        hero.Mana.Should().Be(mana-26);hero.EffectiveAttackPower.Should().Be((int)Math.Round(attack*1.1));
        hero.EffectiveMagicAttack.Should().Be((int)Math.Round(magic*1.1));
        foreach(var member in friends)
        {
            var state=member.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.GalvanizedKey);
            state.Stacks.Should().Be(1);
            state.ExpiresAtTick.Should().Be(battle.StatusClockFor(member.Id.Value)+5*CombatTime.TicksPerTurn+1);
            member.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Galvanized,battle.StatusClockFor(member.Id.Value)+CombatTime.TicksPerTurn));
            member.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.GalvanizedKey).Stacks.Should().Be(1);
            member.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.GalvanizedKey).ExpiresAtTick.Should().Be(state.ExpiresAtTick+CombatTime.TicksPerTurn);
        }
        enemy.StatusEffects.Should().NotContain(x=>x.Key==CampaignStatusCatalog.GalvanizedKey);
        var dto=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatRuntimeDto.FromDomain(battle)
            .Allies.Single(x=>x.Combatant.Id==hero.Id.Value).Combatant.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.GalvanizedKey);
        dto.Modifiers!.Select(x=>x.Value).Should().Equal(10m,10m);
        dto.Element.Should().Be("Fire");
    }
    [Fact]
    public void DazzledRequiresActualHpLossAndIndependentChance()
    {
        var (_,hero,_,_,_)=Fight();
        var gerbes=hero.Skills.Single(x=>x.Key==PorteurFireTalents.Gerbes);
        PorteurFireTalents.AppliesDazzled(hero,gerbes,0,0).Should().BeFalse();
        PorteurFireTalents.AppliesDazzled(hero,gerbes,1,.099).Should().BeTrue();
        PorteurFireTalents.AppliesDazzled(hero,gerbes,1,.1).Should().BeFalse();
    }
    [Fact]
    public void SharedBurnFromSatyrAndPorteurHasOneKeyAndOneExpiry()
    {
        var (battle,hero,_,enemy,_)=Fight();
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Burning,0,Guid.NewGuid(),"Brûlure","Satyr"));
        var expiry=enemy.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.BurningKey).ExpiresAtTick;
        new CombatSkillEffectResolver().Resolve(battle,hero,hero.Skills.Single(x=>x.Key==PorteurInnate.Key),[enemy]);
        var burn=enemy.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.BurningKey);
        burn.Stacks.Should().Be(2);burn.ExpiresAtTick.Should().Be(expiry);
        burn.StackOrigins.Select(o=>o.CasterName).Should().Contain(["Satyr",hero.DisplayName]);
    }
    [Fact]
    public void LegacyEffroiRefundsInvalidRanksButKeepsEarlierValidChoices()
    {
        var snapshot=new Leds.GameEngine.Application.Progression.JourneySnapshot(1,
          [new("character.player.self",3000,2,0,0,["porteur.rupture.1","porteur.effroi.3"])],["find/old"]);
        var restored=Leds.GameEngine.Application.Progression.JourneyExperience.Restore(snapshot);
        restored.Read("character.player.self").Talents.Should().Equal("porteur.rupture.1");
        restored.Read("character.player.self").Available.Should().Be(1);
        restored.HasDiscovery("old").Should().BeTrue();
    }
    private static (TacticalCombat Battle,Combatant Hero,Combatant Ally,Combatant Enemy,Combatant Other) Fight()
    {
        var run=TestGameEngineFactory.CreateRun();
        var hero=Combatant.Create(CombatantId.New(),"character.player.self","Porteur",CombatantSide.Player,"Fighter",
            200,50,0,0,100,0,PorteurFireTalents.Skills(Enumerable.Range(1,5).Select(PorteurFireTalents.Fire).ToArray()),
            attackPower:20,defense:10,speed:30,maxMana:100,magicAttack:20,sourceDefinitionKey:"character.player.self");
        var ally=Combatant.CreateAlly("ally.peer","Mina","Fighter",100);
        var enemy=Combatant.CreateEnemy(AnnexEnemySkills.Mue,"Mue","Guard",400,speed:10,magicDefense:0);
        var other=Combatant.CreateEnemy(AnnexEnemySkills.Porcelain,"Porcelaire","Guard",400,speed:8);
        foreach(var actor in new[]{hero,ally,enemy,other})actor.ApplyEquipmentCombatModifiers(100,0,0);
        var room=run.CurrentRoom;
        var battle=TacticalCombat.Create(CombatId.New(),run.Id,room.Id,room.Nodes.First().Id,
            [(hero,new(SideBattleRank.Front,0)),(ally,new(SideBattleRank.Middle,1))],
            [(enemy,new(SideBattleRank.Front,0)),(other,new(SideBattleRank.Back,1))],DateTime.UnixEpoch,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix);
        return (battle,hero,ally,enemy,other);
    }
}
