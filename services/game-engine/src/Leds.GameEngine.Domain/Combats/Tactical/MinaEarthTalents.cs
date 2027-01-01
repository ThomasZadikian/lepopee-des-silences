using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Renforcement: one talent per ring, physical attacks and common states.
/// </summary>
public static class MinaEarthTalents
{
    public const string Rengorgement="skill.mina.rengorgement", Strike="skill.mina.earth-strike", Golem="skill.mina.earth-golem";
    public const string Burst="skill.mina.golem-burst", Return="skill.mina.golem-return";
    public const string GolemDefinition="summon.mina.earth-golem", GolemLifetime="mina.golem.lifetime";
    public static string Earth(int rank)=>$"mina.earth.{rank}";
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(i=>key==$"mina.killer-queen.{i}");
    public static bool Has(Combatant actor,int rank)=>MinaCombatKit.Talent(actor,"earth",rank);
    public static bool IsGolem(Combatant unit)=>unit.SourceDefinitionKey==GolemDefinition;
    public static bool IsGolem( string key)=>key==GolemDefinition;
    public static bool IsSkill(string key)=>key is Rengorgement or Strike or Golem;
    public static bool IsPhysicalEarthAction(CombatantSkill skill)=>skill.Key is Rengorgement or Strike or Burst;
    public static bool BreaksGuard(Combatant actor,CombatantSkill skill,Combatant? target)=>skill.Key==MinaCombatKit.StandProud&&Has(actor,2)&&target?.Guard>0;
    public static int Power(Combatant actor,CombatantSkill skill,Combatant? target)=>skill.BasePower+(BreaksGuard(actor,skill,target)?4:0);
    public static bool Bleeds(CombatantSkill skill,double roll)=>skill.Key==Strike&&roll<.10;
    // Materialisation is a single shared source. It never reinforces Mina's own casts,
    // a generic basic attack, a tick, or a recursively generated burst.
    public static Combatant? Materializer(ICombatContext combat,Combatant actor,CombatantSkill skill)=>
        actor.Side==CombatantSide.Player&&ElementalCombatRules.AttackElement(actor,skill)==EmotionalType.Earth
        ?combat.Allies.FirstOrDefault(a=>a!=actor&&!a.IsDefeated&&Has(a,4)):null;
    public static decimal ReinforcementDamage(ICombatContext combat,Combatant actor,CombatantSkill skill)=>
        Materializer(combat,actor,skill)!=null?1.10m:1m;
    public static bool ReinforcesBuff(ICombatContext combat,Combatant actor,Combatant target,CombatantSkill skill,SkillStatusEffectSpec spec)=>
        target.Side==actor.Side&&Materializer(combat,actor,skill)!=null&&spec.Magnitude>0
        &&(spec.Kind is StatusEffectKind.StatModifier or StatusEffectKind.HealOverTime or StatusEffectKind.GuardOverTime)
        &&spec.Key is not (CampaignStatusCatalog.GalvanizedKey or CampaignStatusCatalog.DazzledKey or CampaignStatusCatalog.SlowKey);
    public static bool IsDirectHostile(Combatant actor,CombatantSkill skill)=>actor.Side==CombatantSide.Enemy
        && skill.TargetingType is "SingleEnemy" or "AllyOrEnemy" && skill.TacticalAreaShape==TacticalAreaShape.Single
        &&skill.Key!=AnnexEnemySkills.Fork
        &&(skill.SkillType=="Damage"||skill.EffectType is "Damage" or "DamageVitality"||TacticalBasicAttack.Is(skill));
    public static IEnumerable<CombatantSkill> Skills(IReadOnlyCollection<string> tags)
    {
        if(tags.Contains(Earth(1)))yield return CombatantSkill.Create(Rengorgement,"Rengorgement","Damage","SingleEnemy","Damage",
            12,0,7,tags:tags,category:"Physical",emotionalRegister:"Earth",cooldown:2,tacticalRange:3);
        if(tags.Contains(Earth(3)))yield return CombatantSkill.Create(Strike,"Frappe terrestre","Damage","AllEnemies","Damage",
            14,0,7,tags:tags,category:"Physical",emotionalRegister:"Earth",cooldown:2,tacticalAreaShape:TacticalAreaShape.Map);
        if(tags.Contains(Earth(5)))yield return CombatantSkill.Create(Golem,"Golem de terre","Buff","Self","MinaEarthGolem",
            20,0,0,tags:tags,category:"Physical",emotionalRegister:"Earth",cooldown:5);
    }
    public static CombatantSkill BurstSkill()=>CombatantSkill.Create(Burst,"Explosion du golem","Damage","AllEnemies","Damage",
        0,0,7,category:"Physical",emotionalRegister:"Earth",tacticalAreaShape:TacticalAreaShape.Map);
    public static CombatantSkill ReturnSkill()=>CombatantSkill.Create(Return,"Retour d’Ourson","Buff","Self","Guard",
        0,0,15,category:"Physical",emotionalRegister:"Earth");
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        Rengorgement=>"Mina gagne Galvanisé, puis Ourson frappe un ennemi.",
        Strike=>"Ourson frappe le sol au milieu des ennemis. Chaque ennemi touché a 10 % de chances de subir Saignement.",
        Golem=>"Ourson devient un golem au premier rang (100 PV, 20 garde) pendant 2 tours. Attire les attaques directes et subit aussi les attaques de zone, sans protéger le groupe contre celles-ci. Détruit : explose sur tous les ennemis et Mina subit Affaiblie. Survivant : offre 15 garde à tous les alliés vivants.",
        _=>null
    };
}
