internal sealed partial class NativePrologueInventory
{
    internal const string ArtsQuest="temple-discover-arts";
    internal static readonly string[] ArtsQuestRewards=["lentilles-arts-herb-1","lentilles-arts-herb-2"];
    internal bool LensRatHealed {get;private set;}
    internal bool ArtsQuestCompleted=>Experience.HasDiscovery(ArtsQuest);
    internal string[] ArtsDiscoveries=>CampaignQuestGoals.CompletedArts(this);

    internal bool HealLensRat()
    {
        if(LensRatHealed||FernIntroComplete||!TryApplyContextualArt("mane","calm-presence",()=>{LensRatHealed=true;return true;}))return false;
        CompleteArtsQuest();return true;
    }
    void CompleteArtsQuest()
    {
        if(!ArtsIntroduced||ArtsQuestCompleted||!CampaignQuestGoals.Arts.Satisfied(this))return;
        ClaimReward(CampaignRewards.Arts);
    }
    static bool ValidArtsQuest(Snapshot s)
    {
        bool done=(s.Experience?.Receipts??[]).Contains("find/"+ArtsQuest,StringComparer.Ordinal);
        var pickups=s.Pickups??[];
        bool satisfied=CampaignQuestGoals.ArtsSatisfied(s);
        int gifts=pickups.Count(p=>p!=null&&ArtsQuestRewards.Contains(p.Site));
        return (!s.LensRatHealed||s.ArtsIntroduced)&&(!done||s.ArtsIntroduced&&satisfied)
            &&gifts==(done?CampaignRewards.Arts.PickupSites.Length:0)&&(!satisfied||done);
    }
}
