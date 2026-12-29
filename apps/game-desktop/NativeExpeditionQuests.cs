using Leds.GameEngine.Domain.Runs;
using Godot;

internal sealed partial class NativePrologueInventory
{
    internal const string CampTeamQuest="camp-team",TempleSecretsQuest="temple-secrets";
    internal static readonly string[] CampTeamRewards=["basile-team-herb-1","basile-team-herb-2","basile-team-mana-1","basile-team-mana-2"];
    internal bool CampTeamCompleted=>CampTeamRewards.All(Collected);
    internal bool TempleSecretsRewarded=>Experience.HasDiscovery(TempleSecretsQuest);
    internal bool VisitedTempleRoom(string room)=>templeRooms.Contains(room);
    bool AwardQuestXp(string id,string title,int percent)
    {
        LastGains=Experience.DiscoverQuestPercentage(id,percent,Expedition);
        if(LastGains.Count==0)return false;
        LatestDiscovery=new(title,percent,LastGains,id);
        return true;
    }
    internal bool CompleteCampTeam()
    {
        if(CampTeamCompleted||CampTeamRewards.Any(Collected))return false;
        var gifts=CampTeamRewards.Select(site=>(site,item:CreatePickup(new(site,Guid.NewGuid(),DateTime.UtcNow)))).ToArray();
        if(!AwardQuestXp(CampTeamQuest,"L’équipe d’expédition",2))return false;
        foreach(var gift in gifts)collected.Add(gift.site,gift.item);
        Quests.Discover(TempleSecretsQuest);
        return true;
    }
    internal bool CompleteTempleSecrets()=>ArtsIntroduced&&AwardQuestXp(TempleSecretsQuest,"Les secrets du temple",3);
    static bool ValidExpeditionRewards(Snapshot s)
    {
        var pickup=(s.Pickups??[]).Where(p=>p!=null&&CampTeamRewards.Contains(p.Site)).ToArray();
        var receipts=s.Experience?.Receipts??[];
        bool camp=receipts.Contains("find/"+CampTeamQuest,StringComparer.Ordinal);
        return pickup.Length==(camp?4:0)&&(!receipts.Contains("find/"+TempleSecretsQuest,StringComparer.Ordinal)||s.ArtsIntroduced);
    }
    internal bool CanUseManaHerb(string key)=>Count(ExpeditionFinds.ManaHerbKey)>0&&Resource(key) is {} target&&!target.IsDefeated&&target.Mana<target.MaxMana;
    internal int UseManaHerb(string key)
    {
        if(!CanUseManaHerb(key))return 0;
        var target=Resource(key)!;
        var item=Items.First(i=>i.DefinitionKey==ExpeditionFinds.ManaHerbKey);
        int before=target.Mana;target.GainMana(item.EffectAmount);item.ConsumeOne();
        return target.Mana-before;
    }
}
