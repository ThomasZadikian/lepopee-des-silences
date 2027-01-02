using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Domain.Combats.Tactical;
using Xunit;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class CampaignEnemyCatalogTests
{
    [Fact]
    public void Every_playable_campaign_enemy_has_one_definition_and_a_fresh_identity()
    {
        var expected=new Dictionary<string,int>
        {
            ["intro.wolf"]=1000,["intro.veilleur"]=800,["intro.particule"]=730,
            ["intro.porcelaire"]=750,["intro.mue"]=950,["intro.lithophage"]=1250,
            ["intro.salamandre"]=1320,["intro.fantome-guerres"]=1540,["intro.allie-tombe"]=539,
            ["noooluth.guette-vase"]=1200,["story.mina.dream.eye"]=8500
        };
        Assert.Equal(expected.Count,CampaignEnemyCatalog.All.Count);
        foreach(var (key,hp) in expected)
        {
            var a=CampaignEnemyCatalog.Spawn(key);
            var b=CampaignEnemyCatalog.Spawn(key);
            Assert.Equal(key,a.SourceDefinitionKey);
            Assert.Equal(hp,a.MaxVitality);
            Assert.NotEqual(a.Id,b.Id);
        }
        Assert.Equal(600,CampaignEnemyCatalog.Spawn(CampaignEnemyCatalog.Wolf).CurrentVitality);
        Assert.Throws<ArgumentException>(()=>CampaignEnemyCatalog.Spawn("unknown"));
    }

    [Fact]
    public void Salamander_spawns_with_authored_combat_balance_and_mana()
    {
        var boss=CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey);
        Assert.Equal(1320,boss.MaxVitality);
        Assert.Equal(513,boss.MaxMana);
        Assert.Equal(513,boss.Mana);
        Assert.Equal(147,boss.EffectiveAttackPower);
        Assert.Equal(205,boss.EffectiveMagicAttack);
        Assert.Equal(235,boss.EffectiveDefense);
        Assert.Equal(148,boss.EffectiveMagicDefense);
        Assert.Equal(SideBattleRank.Middle,boss.EnemyTalents!.InitialRank);
        var breath=Assert.Single(boss.Skills);
        Assert.Equal(80,breath.ManaCost);
        Assert.Equal(9,breath.BasePower);
        Assert.Equal(2,CampaignCombatBalance.AuraPower);
    }

    [Fact]
    public void Campaign_hero_starting_ranks_are_independent_of_party_order()
    {
        var run=Leds.GameEngine.UnitTests.Common.Factories.TestGameEngineFactory.CreateRun();
        var room=run.CurrentRoom;
        var node=room.Nodes.First(n=>n.EventType==Leds.GameEngine.Domain.Nodes.NodeEventType.Combat);
        var expected=new (string,SideBattleRank)[]{("character.mane",SideBattleRank.Back),
            ("character.mina",SideBattleRank.Middle),("character.thomas",SideBattleRank.Middle),("character.player.self",SideBattleRank.Front)};
        var allies=expected.Select(e=>Combatant.Create(CombatantId.New(),e.Item1,e.Item1,CombatantSide.Player,"Protagonist",50,50,0,0,20,0)).ToArray();
        var roster=new Leds.GameEngine.Application.Combats.CombatRoster(allies,[CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey)],
            false,false,false,0,false,0,false,false,false,false,false,false,false,null);
        var battle=new Leds.GameEngine.Application.Combats.Tactical.TacticalCombatFactory().CreateFromRoster(CombatId.New(),roster,room,node.Id,run,DateTime.UtcNow);
        foreach(var (key,rank) in expected)Assert.Equal(rank,battle.RankOf(battle.Allies.Single(x=>x.SourceDefinitionKey==key)));
        Assert.Equal(SideBattleRank.Middle,battle.RankOf(battle.Enemies.Single()));
    }

    [Fact]
    public void Reward_values_keep_existing_balance_and_scripted_exclusions()
    {
        var xp=ExperienceRules.Introduction;
        Assert.Equal(30,xp.Enemy(CampaignEnemyCatalog.Wolf,1,"Common"));
        Assert.Equal(35,xp.Enemy(AnnexEnemySkills.Porcelain,1,"Common"));
        Assert.Equal(45,xp.Enemy(AnnexEnemySkills.Lithophage,1,"Common"));
        Assert.Equal(75,xp.Enemy(GhostEnemySkills.Ghost,2,"Rare"));
        Assert.Equal(0,xp.Enemy(GhostEnemySkills.Soldier,1,"Common"));
        Assert.Throws<ArgumentException>(()=>xp.Enemy(MinaDreamEye.Key,17,"Legendary"));
    }

    [Fact]
    public void Annex_variants_share_campaign_budget_scaling_once()
    {
        foreach(var species in new[]{AnnexEnemySkills.Porcelain,AnnexEnemySkills.Mue,AnnexEnemySkills.Lithophage})
        foreach(var branch in Enumerable.Range(0,4))
        foreach(var rarity in new[]{"Common","Rare","Legendary"})
        {
            var template=AnnexEnemySkills.Create(species,branch,rarity);
            var actual=CampaignEnemyCatalog.Spawn(species,branch,rarity);
            int level=branch==0?1:2;
            var factor=CampaignCombatBalance.EnemyFactor(rarity,level);
            var hp=species==AnnexEnemySkills.Porcelain?750:species==AnnexEnemySkills.Mue?950:1250;
            Assert.Equal(CampaignCombatBalance.Scale(hp,factor),actual.MaxVitality);
            Assert.Equal(CampaignCombatBalance.Scale(600,factor),actual.EffectiveAttackPower+actual.EffectiveDefense+actual.EffectiveMagicAttack+actual.EffectiveMagicDefense+actual.EffectiveSpeed);
            Assert.Equal(template.Skills.Select(s=>s.Key),actual.Skills.Select(s=>s.Key));
        }
        Assert.Throws<ArgumentException>(()=>CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey,1,"Legendary"));
    }
    [Fact]
    public void Status_specs_and_instances_share_the_same_duration_and_magnitude()
    {
        var poison=CampaignStatusCatalog.Poison;
        var slow=CampaignStatusCatalog.Slow;
        var curse=CampaignStatusCatalog.Curse;
        Assert.Equal(7,poison.Magnitude);
        Assert.True(poison.MagnitudeIsPercentOfMax);
        Assert.Equal(-30,slow.Magnitude);
        Assert.True(slow.MagnitudeIsPercentOfBaseStat);
        Assert.Equal(7,curse.Magnitude);
        Assert.True(curse.MagnitudeIsPercentOfMax);
        Assert.Equal(10,CampaignStatusCatalog.CurseSpeedPenalty);
        foreach(var spec in new[]{poison,slow,curse})
        {
            var effect=CampaignStatusCatalog.Create(spec,0);
            Assert.Equal(5*CombatTime.TicksPerTurn,effect.ExpiresAtTick);
            Assert.Equal(spec.Magnitude,effect.Magnitude);
            Assert.Equal(spec == slow, CampaignStatusCatalog.Replaces(effect));
        }
        Assert.Equal(CombatTime.TicksPerTurn+1,CampaignStatusCatalog.Blind.DurationTicks);
        Assert.Equal(CampaignStatusCatalog.Poison,AnnexEnemySkills.PoisonSpec());
        Assert.Equal(CampaignStatusCatalog.Slow,AnnexEnemySkills.SlowSpec());
    }
}
