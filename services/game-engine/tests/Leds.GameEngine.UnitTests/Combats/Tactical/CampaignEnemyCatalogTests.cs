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
            ["intro.wolf"]=100,["intro.veilleur"]=52,["intro.particule"]=39,
            ["intro.porcelaire"]=95,["intro.mue"]=89,["intro.lithophage"]=135,
            ["intro.salamandre"]=450,["intro.fantome-guerres"]=140,["intro.allie-tombe"]=49,
            ["noooluth.guette-vase"]=164,["story.mina.dream.eye"]=8500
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
        Assert.Equal(60,CampaignEnemyCatalog.Spawn(CampaignEnemyCatalog.Wolf).CurrentVitality);
        Assert.Throws<ArgumentException>(()=>CampaignEnemyCatalog.Spawn("unknown"));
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
    public void Annex_variants_still_share_existing_domain_scaling()
    {
        foreach(var species in new[]{AnnexEnemySkills.Porcelain,AnnexEnemySkills.Mue,AnnexEnemySkills.Lithophage})
        foreach(var branch in Enumerable.Range(0,4))
        foreach(var rarity in new[]{"Common","Rare","Legendary"})
        {
            var expected=AnnexEnemySkills.Create(species,branch,rarity);
            var actual=CampaignEnemyCatalog.Spawn(species,branch,rarity);
            Assert.Equal(expected.MaxVitality,actual.MaxVitality);
            Assert.Equal(expected.EffectiveAttackPower,actual.EffectiveAttackPower);
            Assert.Equal(expected.EffectiveDefense,actual.EffectiveDefense);
            Assert.Equal(expected.EffectiveMagicAttack,actual.EffectiveMagicAttack);
            Assert.Equal(expected.EffectiveMagicDefense,actual.EffectiveMagicDefense);
            Assert.Equal(expected.EffectiveSpeed,actual.EffectiveSpeed);
            Assert.Equal(expected.Skills.Select(s=>s.Key),actual.Skills.Select(s=>s.Key));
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
