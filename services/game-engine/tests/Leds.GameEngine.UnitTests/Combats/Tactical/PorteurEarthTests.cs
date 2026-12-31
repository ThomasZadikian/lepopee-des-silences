using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats.Tactical;
namespace Leds.GameEngine.UnitTests.Combats.Tactical;
public sealed class PorteurEarthTests
{
    [Fact]
    public void SecondBranchIsEarthAndPreservesFire()
    {
        var tree=HeroTalentTrees.For("character.player.self")!;
        tree.Branches[0].Name.Should().Be("Maîtrise du feu");
        tree.Branches[1].Name.Should().Be("Maîtrise de la terre");
        tree.Branches[1].Talents.Select(n=>n.Name).Should().Equal("Mur de terre","Perce-sol","Mur détonnant","Marque terrestre","Croûte terrestre");
        tree.Branches[2].Name.Should().Be("Maîtrise du vent");
    }

    [Fact]
    public void WallAndCrustUseTheSameStackableProtectionWithoutExtendingExpiry()
    {
        var (battle,hero,ally,enemy,other)=Fight();
        var wall=hero.Skills.Single(s=>s.Key==PorteurEarthTalents.Wall);
        var crust=hero.Skills.Single(s=>s.Key==PorteurEarthTalents.Crust);
        wall.ManaCost.Should().Be(15);wall.Cooldown.Should().Be(2);wall.BasePower.Should().Be(0);
        crust.ManaCost.Should().Be(12);crust.Cooldown.Should().Be(0);
        var resolver=new CombatSkillEffectResolver();
        int heroDefense=hero.EffectiveDefense, allyDefense=ally.EffectiveDefense;
        var recipients=SideBattleTargeting.ResolveTargets(battle,hero,wall,hero.Id.Value);
        recipients.Should().BeEquivalentTo([hero,ally]);
        resolver.Resolve(battle,hero,wall,recipients);
        foreach(var member in recipients)member.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.ProtectionKey).Stacks.Should().Be(1);
        var expiry=ally.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.ProtectionKey).ExpiresAtTick;
        resolver.Resolve(battle,hero,crust,[ally]);
        ally.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.ProtectionKey).Stacks.Should().Be(3);
        ally.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.ProtectionKey).ExpiresAtTick.Should().Be(expiry);
        ally.EffectiveDefense.Should().Be((int)Math.Round(allyDefense*1.6));
        hero.EffectiveDefense.Should().Be((int)Math.Round(heroDefense*1.2));
        enemy.CurrentVitality.Should().BeLessThan(2000);other.CurrentVitality.Should().BeLessThan(2000);
        enemy.StatusEffects.Should().NotContain(e=>e.Key==CampaignStatusCatalog.ProtectionKey);
        PorteurEarthTalents.MarkStacks(enemy).Should().Be(1);PorteurEarthTalents.MarkStacks(other).Should().Be(1);
        var dto=TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(a=>a.Combatant.Id==ally.Id.Value).Combatant.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.ProtectionKey);
        dto.Stacks.Should().Be(3);dto.Modifiers!.Single().Value.Should().Be(60);
    }

    [Fact]
    public void PerceSolKeepsDrainChangesElementAndWeaknessStacks()
    {
        var (battle,hero,_,enemy,_)=Fight();
        var perce=hero.Skills.Single(s=>s.Key==PorteurInnate.Key);
        ElementalCombatRules.SkillElement(perce).Should().Be(EmotionalType.Earth);
        perce.BasePower.Should().Be(PorteurInnate.Power);perce.ManaCost.Should().Be(PorteurInnate.ManaCost);
        hero.ApplyVitalityDamage(50);
        var before=hero.CurrentVitality;var enemyBefore=enemy.CurrentVitality;
        var resolver=new CombatSkillEffectResolver();
        resolver.Resolve(battle,hero,perce,[enemy]);
        hero.CurrentVitality.Should().Be(before+(enemyBefore-enemy.CurrentVitality)/2);
        resolver.Resolve(battle,hero,perce,[enemy]);
        enemy.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.WeaknessKey).Stacks.Should().Be(2);
        enemy.EffectiveDefense.Should().Be(8);
        var mark=enemy.StatusEffects.Single(s=>s.Key==PorteurEarthTalents.MarkKey);
        mark.Stacks.Should().Be(2);mark.IsPermanent.Should().BeTrue();
        mark.NextTickAtTick.Should().Be(CombatTime.TicksPerTurn);
        mark.PeekPerTickAmount(enemy.MaxVitality).Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void TenthLandedEarthHitConsumesMarkOnceWithoutReapplyingOrDrainingBurst()
    {
        var (battle,hero,_,enemy,other)=Fight();
        var perce=hero.Skills.Single(s=>s.Key==PorteurInnate.Key);
        var mark=PorteurEarthTalents.Mark;
        for(int i=0;i<9;i++)enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(mark,0,hero.Id.Value));
        enemy.DispelOneStatusStack(e=>e.Key==PorteurEarthTalents.MarkKey).Should().BeFalse();
        CombatArts.NegativeStatus(enemy,e=>e.Key==PorteurEarthTalents.MarkKey).Should().BeNull();
        var result=new CombatSkillEffectResolver().Resolve(battle,hero,perce,[enemy]);
        result.LogEntries.Should().ContainSingle(e=>e.Type=="EarthMarkBurst");
        PorteurEarthTalents.MarkStacks(enemy).Should().Be(0);
        PorteurEarthTalents.MarkStacks(other).Should().Be(0);
        enemy.StatusEffects.Should().ContainSingle(s=>s.Key==CampaignStatusCatalog.WeaknessKey);
        new CombatSkillEffectResolver().Resolve(battle,hero,perce,[enemy]);
        PorteurEarthTalents.MarkStacks(enemy).Should().Be(1);
    }
    [Fact]
    public void RetiredRuptureRefundsOnlyInvalidSuffixInMixedFireSave()
    {
        var snapshot=new JourneySnapshot(1,[new("character.player.self",6500,3,0,0,
            ["porteur.fire.1","porteur.rupture.2","porteur.deni.3"])],["find/old"]);
        var restored=JourneyExperience.Restore(snapshot);
        restored.Read("character.player.self").Talents.Should().Equal("porteur.fire.1");
        restored.Read("character.player.self").Available.Should().Be(2);
        restored.HasDiscovery("old").Should().BeTrue();
    }
    [Fact]
    public void MixedFireEarthBuildRetainsIndependentBurnAndConsumesOnlyTheEarthCounter()
    {
        string[] selected=[PorteurEarthTalents.Earth(1),PorteurEarthTalents.Earth(2),
            PorteurFireTalents.Fire(3),PorteurEarthTalents.Earth(4)];
        HeroTalentTrees.For("character.player.self")!.ValidateSelection(selected).Should().Equal(selected);
        var (battle,hero,_,enemy,other)=Fight(selected);
        var perce=hero.Skills.Single(s=>s.Key==PorteurInnate.Key);
        ElementalCombatRules.AttackElement(hero,perce).Should().Be(EmotionalType.Earth);
        CampaignStatusElements.Element(CampaignStatusCatalog.BurningKey).Should().Be(EmotionalType.Fire);
        PorteurFireTalents.IgnoreGuard(hero,perce).Should().Be(0);
        // Nine explicit charges on one enemy; another has its own independent count.
        for(int i=0;i<9;i++)enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(PorteurEarthTalents.Mark,0,hero.Id.Value));
        other.ApplyStatusEffect(CampaignStatusCatalog.Create(PorteurEarthTalents.Mark,0,hero.Id.Value));
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Burning,0,Guid.NewGuid(),"Brûlure","Satyr"));
        var expires=enemy.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.BurningKey).ExpiresAtTick;
        var result=new CombatSkillEffectResolver().Resolve(battle,hero,perce,[enemy]);
        result.LogEntries.Should().ContainSingle(e=>e.Type=="EarthMarkBurst");
        result.LogEntries.Should().NotContain(e=>e.Type=="GuardBypassed");
        PorteurEarthTalents.MarkStacks(enemy).Should().Be(0);
        PorteurEarthTalents.MarkStacks(other).Should().Be(1);
        var burn=enemy.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.BurningKey);
        burn.Stacks.Should().Be(2);burn.ExpiresAtTick.Should().Be(expires);
        var projected=TacticalCombatRuntimeDto.FromDomain(battle).Enemies.Single(e=>e.Combatant.Id==enemy.Id.Value).Combatant.StatusEffects;
        projected.Should().NotContain(e=>e.Key==PorteurEarthTalents.MarkKey);
        projected.Single(e=>e.Key==CampaignStatusCatalog.BurningKey).Stacks.Should().Be(2);
        new CombatSkillEffectResolver().Resolve(battle,hero,perce,[enemy]);
        PorteurEarthTalents.MarkStacks(enemy).Should().Be(1);
    }
    private static (TacticalCombat Battle,Combatant Hero,Combatant Ally,Combatant Enemy,Combatant Other) Fight(string[]? selected=null)
    {
        var run=TestGameEngineFactory.CreateRun();
        var hero=Combatant.Create(CombatantId.New(),"character.player.self","Porteur",CombatantSide.Player,"Fighter",
            200,50,0,0,300,0,PorteurFireTalents.Skills(selected??Enumerable.Range(1,5).Select(PorteurEarthTalents.Earth).ToArray()),
            attackPower:20,defense:10,speed:30,maxMana:300,magicAttack:20,sourceDefinitionKey:"character.player.self");
        var ally=Combatant.Create(CombatantId.New(),"ally.peer","Mina",CombatantSide.Player,"Fighter",100,100,0,0,50,0,[],attackPower:10,defense:10,speed:20,maxMana:50);
        var enemy=Combatant.CreateEnemy(AnnexEnemySkills.Mue,"Mue","Guard",2000,defense:10,speed:10,magicDefense:0);
        var other=Combatant.CreateEnemy(AnnexEnemySkills.Porcelain,"Porcelaire","Guard",2000,speed:8);
        foreach(var actor in new[]{hero,ally,enemy,other})actor.ApplyEquipmentCombatModifiers(100,0,0);
        var room=run.CurrentRoom;
        var battle=TacticalCombat.Create(CombatId.New(),run.Id,room.Id,room.Nodes.First().Id,
            [(hero,new(SideBattleRank.Front,0)),(ally,new(SideBattleRank.Middle,1))],
            [(enemy,new(SideBattleRank.Front,0)),(other,new(SideBattleRank.Back,1))],DateTime.UnixEpoch,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix);
        return (battle,hero,ally,enemy,other);
    }
}
