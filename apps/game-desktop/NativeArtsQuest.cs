internal sealed partial class NativePrologueInventory
{
    internal const string ArtsQuest="temple-discover-arts";
    internal static readonly string[] ArtsQuestRewards=["lentilles-arts-herb-1","lentilles-arts-herb-2"];
    internal bool LensRatHealed {get;private set;}
    internal bool ArtsQuestCompleted=>Experience.HasDiscovery(ArtsQuest);
    internal string[] ArtsDiscoveries=>new (bool Done,string Text)[]
    {
        (LensHiddenSites.Any(Collected),"Voile : retrouver un objet dissimulé"),
        (LensNoteTranslated,"Analyse : déchiffrer la tablette"),
        (LensRockMoved,"Télékinésie : dégager le passage"),
        (LensRatHealed,"Apaisement : soigner le petit rat")
    }.Where(x=>x.Done).Select(x=>x.Text).ToArray();

    internal bool HealLensRat()
    {
        if(LensRatHealed||FernIntroComplete||!TryApplyContextualArt("mane","calm-presence",()=>{LensRatHealed=true;return true;}))return false;
        CompleteArtsQuest();return true;
    }
    void CompleteArtsQuest()
    {
        if(!ArtsIntroduced||ArtsQuestCompleted||ArtsDiscoveries.Length!=4)return;
        if(!AwardQuestXp(ArtsQuest,"Découvrir les Arts",3))return;
        foreach(var site in ArtsQuestRewards)collected.Add(site,CreatePickup(new(site,Guid.NewGuid(),DateTime.UtcNow)));
    }
    static bool ValidArtsQuest(Snapshot s)
    {
        bool done=(s.Experience?.Receipts??[]).Contains("find/"+ArtsQuest,StringComparer.Ordinal);
        var pickups=s.Pickups??[];
        bool found=pickups.Any(p=>p!=null&&LensHiddenSites.Contains(p.Site));
        int gifts=pickups.Count(p=>p!=null&&ArtsQuestRewards.Contains(p.Site));
        return (!s.LensRatHealed||s.ArtsIntroduced)&&(!done||s.ArtsIntroduced&&s.LensRatHealed&&found&&s.LensNoteTranslated&&s.LensRockMoved)
            &&gifts==(done?2:0)&&(!s.LensRatHealed||!found||!s.LensNoteTranslated||!s.LensRockMoved||done);
    }
}
