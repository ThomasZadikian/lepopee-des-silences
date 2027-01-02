namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>First revised branch. The stable innate skill carries the chosen talent keys, like Satyr.</summary>
public static class PorteurFireTalents
{
    public const string Gerbes="skill.porteur.gerbes", Veille="skill.porteur.veille";
    public const string GerbesVisual="porteur-gerbes", EclatVisual="porteur-eclat";
    public const int GuardBypass=10;
    public static string Fire(int rank)=>FormattableString.Invariant($"porteur.fire.{rank}");
    private static readonly HashSet<string> Keys=Enumerable.Range(1,5).Select(Fire).ToHashSet(StringComparer.Ordinal);
    public static bool IsTalent(string key)=>Keys.Contains(key);
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(rank=>key==$"porteur.effroi.{rank}");
    public static bool Has(Combatant actor,int rank)=>actor.Side==CombatantSide.Player&&
        actor.PermanentSkills.Any(s=>s.Key==PorteurInnate.Key&&s.Tags.Contains(Fire(rank)));
    public static int Points(Combatant? actor)=>actor is null?0:Enumerable.Range(1,5).Count(rank=>Has(actor,rank));
    public static int IgnoreGuard(Combatant actor,CombatantSkill skill,bool campaignBalance=false)=>skill.Key==PorteurInnate.Key&&Has(actor,2)?(campaignBalance?CampaignCombatBalance.GuardBypass:GuardBypass):0;
    public static bool AppliesDazzled(Combatant actor,CombatantSkill skill,int actualVitalityLost,double roll)=>
        skill.Key==Gerbes&&Has(actor,4)&&actualVitalityLost>0&&roll<.10;
    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> selected)
    {
        var tags=selected.Where(key=>IsTalent(key)||PorteurEarthTalents.IsTalent(key)||PorteurWindTalents.IsTalent(key)).Distinct(StringComparer.Ordinal).ToArray();
        List<CombatantSkill> skills=[PorteurInnate.Skill(tags)];
        if(tags.Contains(Fire(1)))skills.Add(CombatantSkill.Create(Gerbes,"Gerbes de flammes","Damage","AllEnemies","Damage",
            11,0,10,tags:tags,category:"Magic",emotionalRegister:"Fire",tacticalAreaShape:TacticalAreaShape.Map));
        if(tags.Contains(Fire(5)))skills.Add(CombatantSkill.Create(Veille,"Veille du porteur","Buff","AllAllies","Buff",
            15,0,0,tags:tags,category:"Magic",emotionalRegister:"Fire",tacticalAreaShape:TacticalAreaShape.Map,
            statusEffects:[CampaignStatusCatalog.Galvanized]));
        skills.AddRange(PorteurEarthTalents.Skills(tags));
        skills.AddRange(PorteurWindTalents.Skills(tags));
        return skills;
    }
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        PorteurInnate.Key=> (PorteurWindTalents.Sweeping(skill)
            ?(skill.Tags.Contains(PorteurEarthTalents.Earth(2))?"La lanterne projette des éclats de terre portés par le vent sur tous les ennemis.":"La lanterne projette une gerbe de flammes portée par le vent sur tous les ennemis.")
                +" Inflige des dégâts, sans soigner le lanceur. Toutes ses techniques offensives utilisent sa statistique d’attaque la plus élevée."
            :skill.Tags.Contains(PorteurEarthTalents.Earth(2))?PorteurInnate.EarthDescription:PorteurInnate.Description)
            +(skill.Tags.Contains(PorteurEarthTalents.Earth(2))?" Inflige également Faiblesse.":"")
            +(skill.Tags.Contains(Fire(2))?" Ignore jusqu’à 10 points de garde.":"")
            +(skill.Tags.Contains(Fire(3))?" Inflige également Embrasement.":""),
        Gerbes=>"Lance une gerbe de flammes sur tous les ennemis."
            +(skill.Tags.Contains(Fire(4))?" Chaque ennemi qui perd des PV a 10 % de chances de subir Ébloui.":""),
        Veille=>"Éclaire le groupe d’une chaleur réconfortante, offrant l’état Galvanisé.",
        _=>null
    };
}
