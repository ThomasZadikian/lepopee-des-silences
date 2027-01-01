using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Pattes tranchantes. Tags select passive rules; the shared engine owns every hit and status.</summary>
public static class MinaWindTalents
{
    public const string Whirlwind="skill.mina.whirlwind", BlessedWounds="mina.wind.blessed-wounds";
    public const int WhirlwindMinHits=2,WhirlwindMaxHits=4,RecoveryPercent=35;
    public static string Wind(int rank)=>$"mina.wind.{rank}";
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(i=>key==$"mina.the-world.{i}");
    public static bool Has(Combatant actor,int rank)=>MinaCombatKit.Talent(actor,"wind",rank);
    public static bool Sweeps(Combatant actor,CombatantSkill skill)=>skill.Key==Whirlwind&&Has(actor,4);
    public static int HitCount(double roll)=>WhirlwindMinHits+Math.Clamp((int)(roll*(WhirlwindMaxHits-WhirlwindMinHits+1)),0,WhirlwindMaxHits-WhirlwindMinHits);
    public static bool Cuts(Combatant actor,CombatantSkill skill,double roll)=>
        skill.Key==Whirlwind?roll<.10:skill.Key==MinaCombatKit.StandProud&&Has(actor,1)&&roll<.15;
    public static decimal DeepWounds(Combatant actor,Combatant target)=>
        Has(actor,3)&&CampaignStatusCatalog.Stacks(target,CampaignStatusCatalog.BleedingKey)>0?1.10m:1m;
    public static IEnumerable<CombatantSkill> Skills(IReadOnlyCollection<string> tags)
    {
        if(tags.Contains(Wind(2)))yield return CombatantSkill.Create(Whirlwind,"Tourbillon","Damage","AllEnemies","Damage",
            12,0,8,tags:tags,category:"Physical",emotionalRegister:"Wind",cooldown:2,tacticalAreaShape:TacticalAreaShape.Map);
    }
    public static string? Description(CombatantSkill skill)=>skill.Key==Whirlwind
        ?"Ourson bondit au milieu des ennemis et les taillade dans une bourrasque. Chaque frappe réussie a 10 % de chances par cible d’infliger Saignement."
          +(skill.Tags.Contains(Wind(4))?" Frappe de 2 à 4 fois.":"")
        :null;
    public static int Recovery(int actualVitalityDamage)=>MinaCombatKit.Percent(actualVitalityDamage,RecoveryPercent);
}
