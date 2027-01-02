using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Domain.Runs;
using static NativePrologueInventory;

// Reward definitions are independent of their trigger and geometry. Existing
// narrative predicates call the same transaction, and journal views read the
// same definition. Stable receipt IDs retain their old save semantics.
internal sealed record CampaignReward(string Id,string Title,int Percent,string[] PickupSites,
    CampaignReward.GearGrant[] Gear, int FixedExperience=0,string? NoticeTitle=null)
{
    internal sealed record GearGrant(string Key,int Count);
    string? description;
    internal string Description=>description??=FormatDescription();
    string FormatDescription()
    {
        List<string> parts=[];
        if(Percent>0)parts.Add($"{Percent} % de la barre d’XP de chaque allié");
        else if(FixedExperience>0)parts.Add($"{FixedExperience} XP");
        foreach(var group in PickupSites.Select(s=>CampaignPickupCatalog.Require(s).ItemKey).GroupBy(k=>k))
        {
            var (one,many)=group.Key switch
            {
                ClearingEncounter.HerbKey=>("herbe médicinale","herbes médicinales"),
                ExpeditionFinds.ManaHerbKey=>("herbe de mana","herbes de mana"),
                EngravedStones.BlueKey=>("pierre gravée bleue","pierres gravées bleues"),
                EngravedStones.RedKey=>("pierre gravée rouge","pierres gravées rouges"),
                TempleLibraryFinds.HemlockKey=>("feuilles de ciguë","feuilles de ciguë"),
                _=>(CampaignItemCatalog.Create(group.Key).DisplayName.ToLowerInvariant(),
                    CampaignItemCatalog.Create(group.Key).DisplayName.ToLowerInvariant())
            };
            parts.Add(group.Key==TempleLibraryFinds.HemlockKey&&group.Count()==1?"des "+one:Quantity(group.Count(),one,many));
        }
        foreach(var gear in Gear)
        {
            var definition=NoOoluthEquipment.Find(gear.Key)??throw new InvalidDataException("Équipement de récompense inconnu : "+gear.Key);
            var (one,many)=gear.Key switch
            {
                NoOoluthEquipment.SeasonedCape=>("cape d’explorateur aguerri","capes d’explorateur aguerri"),
                NoOoluthEquipment.EmperorTrinket=>("breloque de l’empereur","breloques de l’empereur"),
                _=>(definition.Name.ToLowerInvariant(),definition.Name.ToLowerInvariant())
            };
            parts.Add(Quantity(gear.Count,one,many));
        }
        return parts.Count switch {0=>"",1=>parts[0]+".",_=>string.Join(", ",parts.Take(parts.Count-1))+" et "+parts[^1]+"."};
    }
    static string Quantity(int count,string one,string many)=>count switch
    {
        1=>one,2=>"deux "+many,3=>"trois "+many,4=>"quatre "+many,_=>$"{count} {many}"
    };
}

internal static class CampaignRewards
{
    internal static readonly CampaignReward Team=new(CampTeamQuest,"L’équipe d’expédition",2,CampTeamRewards,[]);
    internal static readonly CampaignReward Secrets=new(TempleSecretsQuest,"Présentation des Arts",3,[],[]);
    internal static readonly CampaignReward ExpeditionChapter=new(ExpeditionStoryQuest,"L’expédition du temple",6,[],[]);
    internal static readonly CampaignReward DepthsChapter=new(DepthsStoryQuest,"Les profondeurs du temple",6,[],[]);
    internal static readonly CampaignReward Temple=new(TempleExplorationQuest,"Explorer le temple",10,[],[new(NoOoluthEquipment.SeasonedCape,4)]);
    internal static readonly CampaignReward Arts=new(ArtsQuest,"Découvrir les Arts",3,ArtsQuestRewards,[]);
    internal static readonly CampaignReward Library=new(LibraryQuest,"Le monde d’autrefois ?",3,[LibraryHemlockSite],[]);
    internal static readonly CampaignReward Relic=new(LibraryRelicQuest,"Trouver la breloque",4,[],[new(NoOoluthEquipment.EmperorTrinket,1)]);
    internal static readonly CampaignReward Alex=new("basile.alex","Le crayon oublié",0,AlexRewardSites,[],ExperienceRules.AlexQuest,"Le crayon d’Alex");
    internal static IEnumerable<CampaignReward> All=>new[]{Team,Secrets,ExpeditionChapter,DepthsChapter,Temple,Arts,Library,Relic,Alex}
        .Concat(TempleChestLoot.All.Select(c=>c.Bundle));
}

internal sealed partial class NativePrologueInventory
{
    // One staged reward transaction. Preconditions (e.g. actual battle
    // victory, 4th Art, third book or chapter) belong to the triggering
    // domain. No UI can issue an arbitrary reward.
    bool ClaimReward(CampaignReward reward)=>ClaimReward(reward,out _);
    bool ClaimReward(CampaignReward reward,out RunItem[] items,IEnumerable<string>? present=null)
    {
        items=[];
        if(Experience.HasDiscovery(reward.Id)||reward.PickupSites.Any(Collected))return false;
        if(reward.PickupSites.Distinct(StringComparer.Ordinal).Count()!=reward.PickupSites.Length||
            reward.PickupSites.Any(s=>!CampaignPickupCatalog.Require(s).GrantOnly)||
            (reward.Percent is <0 or >100||reward.FixedExperience<0||(reward.Percent==0)==(reward.FixedExperience==0))||
            reward.Gear.Any(g=>g.Count<=0||NoOoluthEquipment.Find(g.Key) is not {Starter:false,PrologueStarter:false}))
            throw new InvalidDataException("Définition de récompense invalide : "+reward.Id);
        var now=DateTime.UtcNow;
        var pickups=reward.PickupSites.Select(site=>(Site:site,Item:CreatePickup(new(site,Guid.NewGuid(),now)))).ToArray();
        var gear=reward.Gear.SelectMany(g=>Enumerable.Range(0,g.Count).Select(_=>new ForestGear(Guid.NewGuid(),g.Key))).ToArray();
        var party=(present??Expedition).Distinct(StringComparer.Ordinal).ToArray();
        if(party.Length==0)return false;
        collected.EnsureCapacity(collected.Count+pickups.Length);
        forestGear.EnsureCapacity(forestGear.Count+gear.Length);
        // JourneyExperience atomically computes the entire party award before
        // applying it and records the existing unique receipt.
        LastGains=reward.Percent>0?Experience.DiscoverQuestPercentage(reward.Id,reward.Percent,party):
            Experience.Discover(reward.Id,DiscoveryKind.Quest,party,reward.FixedExperience);
        if(LastGains.Count==0)return false;
        foreach(var gift in pickups)collected.Add(gift.Site,gift.Item);
        forestGear.AddRange(gear);
        LatestDiscovery=new(reward.NoticeTitle??reward.Title,reward.Percent>0?reward.Percent:null,LastGains,reward.Id);
        items=pickups.Select(p=>p.Item).ToArray();
        if(items.Length>0||gear.Length>0)NotifyItemsAcquired([
            ..items.GroupBy(i=>i.DisplayName).Select(g=>$"{g.Key} ×{g.Count()}"),
            ..gear.GroupBy(g=>g.DefinitionKey).Select(g=>$"{NoOoluthEquipment.Find(g.Key)!.Name} ×{g.Count()}")]);
        return true;
    }
}
