namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Hizumi’s shared Light prayer and first five-ring specialization.</summary>
public static class HizumiLightTalents
{
    public const string Prayer="skill.mane.prayer", Halo="skill.mane.light-halo";
    public static string Light(int rank)=>$"mane.light.{rank}";
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(i=>key==ManeTalents.Node(1,i));
    public static bool Has(CombatantSkill skill,int rank)=>skill.Tags.Contains(Light(rank));
    public static CombatantSkill PrayerSkill(IReadOnlyCollection<string> tags)=>CombatantSkill.Create(
        Prayer,"Prière","Damage","AllyOrEnemy","ManePrayer",14,0,10,tags:tags,category:"Magic",emotionalRegister:"Light",cooldown:0);
    public static CombatantSkill HaloSkill(IReadOnlyCollection<string> tags)=>CombatantSkill.Create(
        Halo,"Halo de lumière","Heal","AllAllies","ManeHalo",17,0,8,tags:tags,category:"Magic",emotionalRegister:"Light",
        cooldown:3,tacticalAreaShape:TacticalAreaShape.Map);
    public static CombatantSkill HealForm(CombatantSkill skill)=>CombatantSkill.Create(skill.Key,skill.DisplayName,
        "Heal",skill.Key==Halo?"AllAllies":"SingleAlly","Heal",skill.ManaCost,0,skill.BasePower,tags:skill.Tags,
        category:"Magic",emotionalRegister:"Light",cooldown:skill.Cooldown,tacticalAreaShape:skill.TacticalAreaShape);
    public static CombatantSkill DawnForm(CombatantSkill skill)=>CombatantSkill.Create(skill.Key,skill.DisplayName,
        "Damage","AllEnemies","Damage",skill.ManaCost,0,5,tags:skill.Tags,category:"Magic",emotionalRegister:"Light",
        cooldown:skill.Cooldown,tacticalAreaShape:TacticalAreaShape.Map);
    public static bool Burns(CombatantSkill skill,double roll)=>skill.Key==Prayer&&Has(skill,2)&&roll<.10;
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        Prayer=>"Hizumi prie en direction d’un allié pour le soigner, ou d’un ennemi pour lui infliger des dégâts magiques de Lumière."
            +(Has(skill,1)?" Retire une charge d’une altération négative chez l’allié.":"")
            +(Has(skill,2)?" 10 % de chances d’infliger Embrasement à l’ennemi touché.":"")
            +(Has(skill,4)?" Applique Récupération à l’allié.":""),
        Halo=>"Soigne tous les alliés vivants."
            +(Has(skill,5)?" Frappe aussi tous les ennemis vivants avec des dégâts magiques de Lumière.":""),
        _=>null
    };
}
