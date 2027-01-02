using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class CampaignBalanceV2Tests
{
    [Theory]
    [InlineData(0,200)]
    [InlineData(50,200)]
    [InlineData(100,100)]
    [InlineData(200,50)]
    public void InverseDefenseHasExplicitFloor(int defense,int expected)
        => Assert.Equal(expected,CampaignCombatBalance.Damage(10,100,defense));

    [Fact]
    public void EveryBasicAttackIsPhysicalEvenForHizumi()
    {
        var hero=Combatant.Create(CombatantId.New(),"character.mane","Hizumi",CombatantSide.Player,"Support",
            1000,1000,0,0,400,0,attackPower:55,magicAttack:140,maxMana:400,sourceDefinitionKey:"character.mane");
        Assert.Equal("Physical",TacticalBasicAttack.For(hero).Category);
        Assert.Equal(55,TacticalBasicAttack.Power(hero));
    }

    [Fact]
    public void CampaignInnatesUseApprovedMana()
    {
        Assert.Equal(63,CampaignCombatBalance.Skill(PorteurInnate.Skill()).ManaCost);
        Assert.Equal(57,CampaignCombatBalance.Skill(MinaCombatKit.Skills([]).Single()).ManaCost);
        Assert.Equal(67,CampaignCombatBalance.Skill(SatyrTalents.Skills([]).Single()).ManaCost);
        Assert.Equal(47,CampaignCombatBalance.Skill(ManeTalents.Skills([]).Single()).ManaCost);
    }

    [Fact]
    public void CampaignHeroPowerIncreasesByTwoOnceOnly()
    {
        foreach(var (skill,expected) in new[] {
            (PorteurInnate.Skill(),12),
            (MinaCombatKit.Skills([]).Single(),14),
            (SatyrTalents.Skills([]).Single(),10),
            (ManeTalents.Skills([]).Single(),12)})
        {
            var calibrated=CampaignCombatBalance.Skill(skill);
            Assert.Equal(expected,calibrated.BasePower);
            Assert.Equal(expected,CampaignCombatBalance.Skill(calibrated).BasePower);
        }
        Assert.Equal(9,CampaignCombatBalance.Skill(CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey).PermanentSkills.Single()).BasePower);
    }

    [Theory]
    [InlineData(150,90,100,200,180,"Physical")]
    [InlineData(90,150,100,200,90,"Magic")]
    [InlineData(120,120,100,200,144,"Physical")]
    public void PorteurUsesStrongerAttackAndCorrespondingDefense(int physical,int magic,int defense,int magicDefense,int expected,string category)
    {
        var skill=CombatantSkill.Create("skill.porteur.test","Coup","Damage","SingleEnemy","Damage",0,0,12,category:"Magic",emotionalRegister:"Neutral");
        var hero=Combatant.Create(CombatantId.New(),"character.player.self","Porteur",CombatantSide.Player,"Fighter",850,850,0,0,250,0,[skill],attackPower:physical,defense:100,speed:100,maxMana:250,magicAttack:magic,sourceDefinitionKey:"character.player.self");
        hero.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        var target=Combatant.CreateEnemy("target","Cible","Guard",1000,defense:defense,magicDefense:magicDefense,speed:1);
        var fight=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(hero,new SideBattlePosition(SideBattleRank.Front,0))],[(target,new SideBattlePosition(SideBattleRank.Front,0))],DateTime.UtcNow,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix,campaignBalance:true);
        Assert.Equal(category,CampaignCombatBalance.DamageForm(hero,skill).Category);
        Assert.Equal(Math.Max(physical,magic)*12/10,CombatSkillEffectResolver.PreviewMagnitude(fight,hero,skill).EstimatedDamage);
        new CombatSkillEffectResolver().Resolve(fight,hero,skill,[target]);
        Assert.Equal(expected,1000-target.CurrentVitality);
        Assert.Equal("Physical",TacticalBasicAttack.For(hero).Category);
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(0)]
    [InlineData(3)]
    public void EncounterVarianceIsAppliedToTheInstanceAndPersists(int variation)
    {
        var original=CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey);
        var enemy=CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey);
        enemy.ApplyCampaignEncounterVariance(variation);
        var factor=1m+variation/100m;
        Assert.Equal(CampaignCombatBalance.Scale(original.MaxVitality,factor),enemy.MaxVitality);
        Assert.Equal(enemy.MaxVitality,enemy.CurrentVitality);
        Assert.Equal(CampaignCombatBalance.Scale(original.MaxMana,factor),enemy.MaxMana);
        Assert.Equal(CampaignCombatBalance.Scale(original.EffectiveAttackPower,factor),enemy.EffectiveAttackPower);
        Assert.Equal(CampaignCombatBalance.Scale(original.EffectiveDefense,factor),enemy.EffectiveDefense);
        Assert.Equal(CampaignCombatBalance.Scale(original.EffectiveMagicAttack,factor),enemy.EffectiveMagicAttack);
        Assert.Equal(CampaignCombatBalance.Scale(original.EffectiveMagicDefense,factor),enemy.EffectiveMagicDefense);
        Assert.Equal(CampaignCombatBalance.Scale(original.EffectiveSpeed,factor),enemy.EffectiveSpeed);
        Assert.Equal(original.MaxVitality,CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey).MaxVitality);
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,"Fighter",850,850,0,0,250,0);
        var fight=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(hero,new SideBattlePosition(SideBattleRank.Front,0))],[(enemy,new SideBattlePosition(SideBattleRank.Middle,0))],DateTime.UtcNow,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix,campaignBalance:true);
        var restored=TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(fight,fight.RunId.Value),fight.EmotionalAffinityMatrix);
        Assert.Equal(enemy.MaxVitality,restored.Enemies.Single().MaxVitality);
        Assert.Equal(enemy.EffectiveAttackPower,restored.Enemies.Single().EffectiveAttackPower);
        Assert.Throws<ArgumentOutOfRangeException>(()=>enemy.ApplyCampaignEncounterVariance(4));
        Assert.Throws<ArgumentOutOfRangeException>(()=>hero.ApplyCampaignEncounterVariance(3));
    }

    [Fact]
    public void CampaignRarityBudgetIsAppliedOnce()
    {
        var enemy=CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey);
        Assert.Equal("Uncommon",enemy.Rarity);
        Assert.Equal(1320,enemy.MaxVitality);
        Assert.Equal(880,enemy.EffectiveAttackPower+enemy.EffectiveDefense+enemy.EffectiveMagicAttack+enemy.EffectiveMagicDefense+enemy.EffectiveSpeed);
        Assert.Equal(80,enemy.PermanentSkills.Single().ManaCost);
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(1,10)]
    [InlineData(2,40)]
    [InlineData(3,80)]
    [InlineData(4,120)]
    [InlineData(5,160)]
    [InlineData(6,160)]
    public void EnemyTalentCurveIsIndependentOfHeroes(int points,int percent)
    {
        Assert.Equal(percent,CampaignCombatBalance.EnemyTalentBonusPercent(points));
        Assert.Equal(1m+percent/100m,CampaignCombatBalance.EnemyFactor("Common",points+1));
        Assert.Equal(1m+points/10m,CampaignCombatBalance.HeroFactor(points));
    }

    [Fact]
    public void EpicLevelFourUsesTheApprovedBudgetAndProjection()
    {
        // Use an authored species with a hypothetical three-point loadout.
        // Leave the actual Prologue salamander unchanged (uncommon, level 2).
        var template=Combatant.CreateEnemy(AnnexEnemySkills.Mue,"Mue épique","Guard",1,
            rarity:"Epic",authoredFinalStats:true,talentLoadout:new(5,3,false,"Test",SideBattleRank.Middle,[]));
        var enemy=CampaignCombatBalance.Enemy(template);
        Assert.Equal(4,enemy.EnemyTalents!.Progression.Level);
        Assert.Equal(1980,enemy.EffectiveAttackPower+enemy.EffectiveDefense+enemy.EffectiveMagicAttack+enemy.EffectiveMagicDefense+enemy.EffectiveSpeed);
        Assert.Equal(3135,enemy.MaxVitality); // 950 × 1100/600 × 1.8
        Assert.Equal(1155,enemy.MaxMana);
        Assert.Equal(2,enemy.EffectiveFocus);
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,"Fighter",850,850,0,0,250,0);
        var fight=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(hero,new SideBattlePosition(SideBattleRank.Front,0))],[(enemy,new SideBattlePosition(SideBattleRank.Middle,0))],DateTime.UtcNow,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix,campaignBalance:true);
        var view=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatRuntimeDto.FromDomain(fight).Enemies.Single();
        Assert.Equal(4,view.Level);
        Assert.Equal(80,view.TalentStatBonusPercent);
        Assert.Equal(80,view.Combatant.EnemyTalents!.TalentStatBonusPercent);
        Assert.Equal(2970,CampaignCombatBalance.Scale(900,CampaignCombatBalance.EnemyFactor("Epic",4)));
        Assert.Equal(1680,CampaignCombatBalance.Scale(900,CampaignCombatBalance.EnemyFactor("Uncommon",3)));
    }

    [Fact]
    public void LiveProfileUsesInverseDamageAndSurvivesPersistence()
    {
        var skill=CombatantSkill.Create("test.power","Coup","Damage","SingleEnemy","Damage",0,0,10,category:"Physical",emotionalRegister:"Neutral");
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,"Fighter",850,850,0,0,250,0,[skill],attackPower:100,defense:100,speed:100,maxMana:250,magicAttack:100);
        hero.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        var target=Combatant.CreateEnemy("target","Cible","Guard",1000,defense:200,speed:1);
        var fight=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(hero,new SideBattlePosition(SideBattleRank.Front,0))],[(target,new SideBattlePosition(SideBattleRank.Front,0))],DateTime.UtcNow,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix,campaignBalance:true);
        Assert.True(fight.UsesCampaignBalance);
        new CombatSkillEffectResolver().Resolve(fight,hero,skill,[target]);
        Assert.Equal(950,target.CurrentVitality);
        var restored=TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(fight,fight.RunId.Value),fight.EmotionalAffinityMatrix);
        Assert.True(restored.UsesCampaignBalance);
        Assert.Equal(950,restored.Enemies.Single().CurrentVitality);
    }

    [Theory]
    [InlineData("Common",600)]
    [InlineData("Uncommon",800)]
    [InlineData("Rare",950)]
    [InlineData("Epic",1100)]
    [InlineData("Legendary",1250)]
    [InlineData("Chromatic",1500)]
    public void CommonSpecReceivesExactlyOneRarityBudget(string rarity,int budget)
    {
        var enemy=CampaignEnemyCatalog.Spawn(AnnexEnemySkills.Mue,0,rarity);
        Assert.Equal(budget,enemy.EffectiveAttackPower+enemy.EffectiveDefense+enemy.EffectiveMagicAttack+enemy.EffectiveMagicDefense+enemy.EffectiveSpeed);
        Assert.Equal(2,enemy.EffectiveFocus);
    }
}
