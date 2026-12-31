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
public sealed class PorteurWindTests
{
    [Fact]
    public void ThirdBranchIsMasteryOfWindWithAllThreeElementalBranches()
    {
        var tree=HeroTalentTrees.For("character.player.self")!;
        tree.Branches.Select(b=>b.Name).Should().Equal("Maîtrise du feu","Maîtrise de la terre","Maîtrise du vent");
        tree.Branches[2].Talents.Select(n=>n.Name).Should().Equal("Taillade","Célérité","Taillade profonde","Vent embrasé","Vent arrière");
    }

    [Fact]
    public void MixedSweepingPerceNuitKeepsEarthAndBurnWithoutAnyDrain()
    {
        string[] selected=[PorteurEarthTalents.Earth(1),PorteurEarthTalents.Earth(2),
            PorteurFireTalents.Fire(3),PorteurWindTalents.Wind(4)];
        HeroTalentTrees.For("character.player.self")!.ValidateSelection(selected).Should().Equal(selected);
        var (battle,hero,ally,enemy,other)=Fight(selected);
        hero.ApplyVitalityDamage(50);
        var skill=hero.Skills.Single(s=>s.Key==PorteurInnate.Key);
        skill.TargetingType.Should().Be("AllEnemies");
        skill.TacticalAreaShape.Should().Be(TacticalAreaShape.Map);
        ElementalCombatRules.SkillElement(skill).Should().Be(EmotionalType.Earth);
        skill.BasePower.Should().Be(PorteurInnate.Power);skill.ManaCost.Should().Be(PorteurInnate.ManaCost);
        PorteurInnate.Drains(skill).Should().BeFalse();
        var targets=SideBattleTargeting.ResolveTargets(battle,hero,skill,hero.Id.Value);
        targets.Should().BeEquivalentTo([enemy,other]);
        var before=hero.CurrentVitality;var beforeAlly=ally.CurrentVitality;
        var forecast=TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(a=>a.Combatant.Id==hero.Id.Value)
            .Combatant.Skills.Single(s=>s.Key==skill.Key).TargetPreviews!;
        forecast.Should().HaveCount(2).And.OnlyContain(f=>f.CasterHeal==null||f.CasterHeal==0);
        new CombatSkillEffectResolver().Resolve(battle,hero,skill,targets);
        hero.CurrentVitality.Should().Be(before);ally.CurrentVitality.Should().Be(beforeAlly);
        foreach(var target in targets)
        {
            target.CurrentVitality.Should().BeLessThan(target.MaxVitality);
            target.StatusEffects.Should().ContainSingle(x=>x.Key==CampaignStatusCatalog.BurningKey);
            target.StatusEffects.Should().ContainSingle(x=>x.Key==CampaignStatusCatalog.WeaknessKey);
            PorteurEarthTalents.MarkStacks(target).Should().Be(0);
        }
        CampaignStatusElements.Element(CampaignStatusCatalog.BurningKey).Should().Be(EmotionalType.Fire);
        PorteurFireTalents.Description(skill).Should().Contain("sans soigner");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HasteSourcesShareStacksExpiryAndTailwindNeverChangesPositions(bool blocked)
    {
        var (battle,hero,ally,enemy,other)=Fight(healingBlocked:blocked);
        var haste=hero.Skills.Single(s=>s.Key==PorteurWindTalents.Haste);
        var tail=hero.Skills.Single(s=>s.Key==PorteurWindTalents.Tailwind);
        haste.ManaCost.Should().Be(6);haste.Cooldown.Should().Be(3);
        tail.ManaCost.Should().Be(17);tail.Cooldown.Should().Be(3);tail.BasePower.Should().Be(2);
        var positions=battle.Allies.ToDictionary(a=>a.Id.Value,a=>battle.PositionOf(a.Id.Value));
        hero.ApplyVitalityDamage(30);
        int startHp=hero.CurrentVitality;int speed=ally.EffectiveSpeed;
        var resolver=new CombatSkillEffectResolver();
        resolver.Resolve(battle,hero,haste,[ally]);
        var original=ally.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.HasteKey);
        original.Stacks.Should().Be(1);
        var expiry=original.ExpiresAtTick;
        resolver.Resolve(battle,hero,tail,SideBattleTargeting.ResolveTargets(battle,hero,tail,hero.Id.Value));
        var hasteAfter=ally.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.HasteKey);
        hasteAfter.Stacks.Should().Be(2);hasteAfter.ExpiresAtTick.Should().Be(expiry);
        ally.EffectiveSpeed.Should().Be((int)Math.Round(speed*1.2));
        ally.CurrentVitality.Should().Be(ally.MaxVitality);
        hero.CurrentVitality.Should().Be(startHp+(blocked?0:2));
        hero.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.HasteKey).Stacks.Should().Be(1);
        CampaignStatusElements.Element(CampaignStatusCatalog.HasteKey).Should().Be(EmotionalType.Wind);
        foreach(var unit in battle.Allies)battle.PositionOf(unit.Id.Value).Should().Be(positions[unit.Id.Value]);
        enemy.StatusEffects.Should().NotContain(s=>s.Key==CampaignStatusCatalog.HasteKey);
        other.StatusEffects.Should().NotContain(s=>s.Key==CampaignStatusCatalog.HasteKey);
    }

    [Fact]
    public void BleedingIsNeutralPercentOfMaximumStacksOnHitAndRetainsFirstDuration()
    {
        var (battle,hero,_,enemy,_)=Fight();
        var slash=hero.Skills.Single(s=>s.Key==PorteurWindTalents.Slash);
        slash.BasePower.Should().Be(12);slash.ManaCost.Should().Be(8);slash.Cooldown.Should().Be(1);
        ElementalCombatRules.SkillElement(slash).Should().Be(EmotionalType.Wind);
        var resolver=new CombatSkillEffectResolver();
        hero.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Blind,0));
        resolver.Resolve(battle,hero,slash,[enemy]);
        enemy.StatusEffects.Should().NotContain(s=>s.Key==CampaignStatusCatalog.BleedingKey);
        resolver.Resolve(battle,hero,slash,[enemy]);
        var applied=enemy.StatusEffects.Single(s=>s.Key==CampaignStatusCatalog.BleedingKey);
        applied.Magnitude.Should().Be(7);applied.Stacks.Should().Be(1);
        var target=Combatant.CreateEnemy("bleed-proof","Cible","Guard",100);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,0));
        var turn=CombatTime.TicksPerTurn;
        target.TickStatusEffects(turn);target.CurrentVitality.Should().Be(93);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,turn));
        target.StatusEffects.Single().Stacks.Should().Be(2);
        target.StatusEffects.Single().ExpiresAtTick.Should().Be(5*turn);
        target.TickStatusEffects(2*turn);target.CurrentVitality.Should().Be(79);
        CampaignStatusElements.Element(CampaignStatusCatalog.BleedingKey).Should().Be(EmotionalType.Neutral);
    }

    [Fact]
    public void RetiredDeniIsRefundedAfterValidEarthAndFirePrefix()
    {
        var snapshot=new JourneySnapshot(1,[new("character.player.self",6500,3,0,0,
            ["porteur.earth.1","porteur.fire.2","porteur.deni.3"])],["find/old"]);
        var restored=JourneyExperience.Restore(snapshot);
        restored.Read("character.player.self").Talents.Should().Equal("porteur.earth.1","porteur.fire.2");
        restored.Read("character.player.self").Available.Should().Be(1);
        restored.HasDiscovery("old").Should().BeTrue();
    }
    private static (TacticalCombat Battle,Combatant Hero,Combatant Ally,Combatant Enemy,Combatant Other) Fight(string[]? selected=null,bool healingBlocked=false)
    {
        var run=TestGameEngineFactory.CreateRun();
        var hero=Combatant.Create(CombatantId.New(),"character.player.self","Porteur",CombatantSide.Player,"Fighter",
            200,50,0,0,300,0,PorteurFireTalents.Skills(selected??Enumerable.Range(1,5).Select(PorteurWindTalents.Wind).ToArray()),
            attackPower:20,defense:10,speed:30,maxMana:300,magicAttack:20,sourceDefinitionKey:"character.player.self");
        var ally=Combatant.Create(CombatantId.New(),"ally.peer","Mina",CombatantSide.Player,"Fighter",100,100,0,0,50,0,[],attackPower:10,defense:10,speed:20,maxMana:50);
        var enemy=Combatant.CreateEnemy(AnnexEnemySkills.Mue,"Mue","Guard",2000,defense:10,speed:10,magicDefense:0);
        var other=Combatant.CreateEnemy(AnnexEnemySkills.Porcelain,"Porcelaire","Guard",2000,speed:8);
        foreach(var actor in new[]{hero,ally,enemy,other})actor.ApplyEquipmentCombatModifiers(100,0,0);
        var room=run.CurrentRoom;
        var battle=TacticalCombat.Create(CombatId.New(),run.Id,room.Id,room.Nodes.First().Id,
            [(hero,new(SideBattleRank.Front,0)),(ally,new(SideBattleRank.Middle,1))],
            [(enemy,new(SideBattleRank.Front,0)),(other,new(SideBattleRank.Back,1))],DateTime.UnixEpoch,
            healingBlocked:healingBlocked,emotionalAffinityMatrix:ElementalCombatRules.Matrix);
        return (battle,hero,ally,enemy,other);
    }
}
