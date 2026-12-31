using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Second elemental branch. The mark uses the shared periodic scheduler and
/// snapshots, but is a talent counter, not a removable/rotating condition.</summary>
public static class PorteurEarthTalents
{
    public const string Wall="skill.porteur.earth-wall", Crust="skill.porteur.earth-crust",
        WallBlast="skill.porteur.earth-wall-blast", MarkBurst="skill.porteur.earth-mark-burst",
        MarkKey="talent.porteur.earth-mark";
    public const string WallVisual="porteur-earth-wall", WallBlastVisual="porteur-earth-wall-blast",
        PerceVisual="porteur-perce-sol", CrustVisual="porteur-earth-crust";
    public const int Threshold=10, TickPower=3, BurstPower=16, BlastPower=7;
    public static string Earth(int rank)=>FormattableString.Invariant($"porteur.earth.{rank}");
    private static readonly HashSet<string> Keys=Enumerable.Range(1,5).Select(Earth).ToHashSet(StringComparer.Ordinal);
    public static bool IsTalent(string key)=>Keys.Contains(key);
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(rank=>key==$"porteur.rupture.{rank}");
    public static bool Has(Combatant actor,int rank)=>actor.Side==CombatantSide.Player&&
        actor.PermanentSkills.Any(s=>s.Key==PorteurInnate.Key&&s.Tags.Contains(Earth(rank)));
    public static int Points(Combatant? actor)=>actor is null?0:Enumerable.Range(1,5).Count(rank=>Has(actor,rank));
    public static bool IsTalentCounter(string key)=>key==MarkKey;
    public static bool Marks(Combatant actor,CombatantSkill skill)=>Has(actor,4)
        && skill.Key is not (MarkBurst or "action.basic.attack" or "skill.basic.strike")
        && ElementalCombatRules.AttackElement(actor,skill)==EmotionalType.Earth;
    public static SkillStatusEffectSpec Mark {get;}=new(MarkKey,"Marque terrestre",StatusEffectKind.DamageOverTime,
        TickPower,CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,IsPermanent:true);
    public static int MarkStacks(Combatant target)=>CampaignStatusCatalog.Stacks(target,MarkKey);
    public static bool ConsumeFullMark(Combatant target)
    {
        if(MarkStacks(target)<Threshold)return false;
        target.RemoveStatusEffect(MarkKey);return true;
    }
    public static IEnumerable<CombatantSkill> Skills(string[] tags)
    {
        if(tags.Contains(Earth(1)))yield return CombatantSkill.Create(Wall,"Mur de terre","Buff","AllAllies","Buff",
            15,0,0,tags:tags,category:"Magic",emotionalRegister:"Earth",cooldown:2,
            tacticalAreaShape:TacticalAreaShape.Map,statusEffects:[CampaignStatusCatalog.Protection]);
        if(tags.Contains(Earth(5)))yield return CombatantSkill.Create(Crust,"Croûte terrestre","Buff","SingleAlly","Buff",
            12,0,0,tags:tags,category:"Magic",emotionalRegister:"Earth",tacticalRange:99,
            statusEffects:[CampaignStatusCatalog.Protection with {Stacks=2}]);
    }
    public static CombatantSkill BlastSkill()=>CombatantSkill.Create(WallBlast,"Mur détonnant","Damage","AllEnemies","Damage",
        0,0,BlastPower,category:"Magic",emotionalRegister:"Earth",tacticalAreaShape:TacticalAreaShape.Map);
    public static CombatantSkill BurstSkill()=>CombatantSkill.Create(MarkBurst,"Explosion terrestre","Damage","SingleEnemy","Damage",
        0,0,BurstPower,category:"Magic",emotionalRegister:"Earth",tacticalRange:99);
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        Wall=>"Dresse un épais mur de terre entre les deux camps et offre Protection aux alliés."
            +(skill.Tags.Contains(Earth(3))?" Le mur explose ensuite vers tous les ennemis.":""),
        Crust=>"Entoure un allié d’une protection terrestre et lui offre deux charges de Protection.",
        _=>null
    };
}
