namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Third revised branch; all persistent conditions remain in the campaign status catalog.</summary>
public static class PorteurWindTalents
{
    public const string Slash="skill.porteur.wind-slash", Haste="skill.porteur.haste", Tailwind="skill.porteur.tailwind";
    public const string SlashVisual="porteur-wind-slash", HasteVisual="porteur-haste", TailwindVisual="porteur-tailwind",
        SweepingFireVisual="porteur-perce-wind-fire", SweepingEarthVisual="porteur-perce-wind-earth";
    public static string Wind(int rank)=>FormattableString.Invariant($"porteur.wind.{rank}");
    private static readonly HashSet<string> Keys=Enumerable.Range(1,5).Select(Wind).ToHashSet(StringComparer.Ordinal);
    public static bool IsTalent(string key)=>Keys.Contains(key);
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(rank=>key==$"porteur.deni.{rank}");
    public static bool Has(Combatant actor,int rank)=>actor.Side==CombatantSide.Player&&
        actor.PermanentSkills.Any(s=>s.Key==PorteurInnate.Key&&s.Tags.Contains(Wind(rank)));
    public static int Points(Combatant? actor)=>actor is null?0:Enumerable.Range(1,5).Count(rank=>Has(actor,rank));
    public static bool Sweeping(CombatantSkill skill)=>skill.Key==PorteurInnate.Key&&skill.Tags.Contains(Wind(4));
    public static IEnumerable<CombatantSkill> Skills(string[] tags)
    {
        if(tags.Contains(Wind(1)))yield return CombatantSkill.Create(Slash,"Taillade","Damage","SingleEnemy","Damage",
            8,0,12,tags:tags,category:"Magic",emotionalRegister:"Wind",cooldown:1,tacticalRange:99,
            statusEffects:tags.Contains(Wind(3))?[CampaignStatusCatalog.Bleeding]:[]);
        if(tags.Contains(Wind(2)))yield return CombatantSkill.Create(Haste,"Célérité","Buff","SingleAlly","Buff",
            6,0,0,tags:tags,category:"Magic",emotionalRegister:"Wind",cooldown:3,tacticalRange:99,
            statusEffects:[CampaignStatusCatalog.Haste]);
        if(tags.Contains(Wind(5)))yield return CombatantSkill.Create(Tailwind,"Vent arrière","Heal","AllAllies","Heal",
            17,0,2,tags:tags,category:"Magic",emotionalRegister:"Wind",cooldown:3,
            tacticalAreaShape:TacticalAreaShape.Map,statusEffects:[CampaignStatusCatalog.Haste]);
    }
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        Slash=>"Taillade un ennemi avec des bourrasques de vent."
            +(skill.Tags.Contains(Wind(3))?" Inflige également Saignement.":""),
        Haste=>"Offre l’état Célérité à un allié.",
        Tailwind=>"Fait souffler le vent sur tous les alliés, leur offrant Célérité et les soignant légèrement.",
        _=>null
    };
}
