using Leds.GameEngine.Domain.Runs;
using Godot;

internal sealed partial class NativePrologueInventory
{
    internal const string CampTeamQuest="camp-team",TempleSecretsQuest="temple-secrets";
    internal static readonly string[] CampTeamRewards=["basile-team-herb-1","basile-team-herb-2","basile-team-mana-1","basile-team-mana-2"];
    internal bool CampTeamCompleted=>CampTeamRewards.All(Collected);
    internal bool TempleSecretsRewarded=>Experience.HasDiscovery(TempleSecretsQuest);
    internal bool VisitedTempleRoom(string room)=>templeRooms.Contains(room);
    internal bool CompleteCampTeam()
    {
        if(CampTeamCompleted||CampTeamRewards.Any(Collected))return false;
        if(!ClaimReward(CampaignRewards.Team))return false;
        return true;
    }
    // Preserve the historical XP receipt as a one-off story lesson milestone, not a quest.
    internal bool CompleteTempleSecrets()=>ArtsIntroduced&&ClaimReward(CampaignRewards.Secrets);
    static bool ValidExpeditionRewards(Snapshot s)
    {
        var pickup=(s.Pickups??[]).Where(p=>p!=null&&CampTeamRewards.Contains(p.Site)).ToArray();
        var receipts=s.Experience?.Receipts??[];
        bool camp=receipts.Contains("find/"+CampTeamQuest,StringComparer.Ordinal);
        return pickup.Length==(camp?CampaignRewards.Team.PickupSites.Length:0)&&(!receipts.Contains("find/"+TempleSecretsQuest,StringComparer.Ordinal)||s.ArtsIntroduced);
    }
}
