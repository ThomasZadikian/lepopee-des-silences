using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.Progression;
using static NativePrologueInventory;

// Data, not a second inventory: site IDs are stable save receipts; item IDs
// are independent instances. Restriction, origin and permitted consumption
// are declared once here for both acquisition and snapshot validation.
internal static class CampaignPickupCatalog
{
    internal enum Gate { None, Arts, Fern, ExplorerKit }
    internal sealed record Pickup(string Site,string ItemKey,RunItemOrigin Origin,
        bool CanConsume=true,Gate Requirement=Gate.None,bool GrantOnly=false,DiscoveryKind? Discovery=null,bool CompletesArt=false,string? StartsQuest=null);
    static RunItemOrigin At(string place)=>new(RunItemOriginKind.Exploration,place);
    static RunItemOrigin Gift(string place,string actor)=>new(RunItemOriginKind.Gift,place,actor);
    static readonly IReadOnlyDictionary<string,Pickup> definitions=Build();
    internal static IReadOnlyCollection<Pickup> All=>definitions.Values.ToArray();
    internal static int Count=>definitions.Count;
    internal static Pickup? Find(string? site)=>site==null?null:definitions.GetValueOrDefault(site);
    internal static Pickup Require(string site)=>Find(site)??throw new InvalidDataException("Site de campagne inconnu : "+site);

    static IReadOnlyDictionary<string,Pickup> Build()
    {
        Dictionary<string,Pickup> sites=new(StringComparer.Ordinal);
        void Add(IEnumerable<string> keys,string item,RunItemOrigin origin,bool consumable=true,Gate gate=Gate.None,
            bool grant=false,DiscoveryKind? discovery=null,bool art=false,string? quest=null)
        {
            if(!CampaignItemCatalog.Contains(item))throw new InvalidDataException("Définition de trouvaille inconnue : "+item);
            foreach(var key in keys)
                if(!sites.TryAdd(key,new(key,item,origin,consumable,gate,grant,discovery,art,quest)))
                    throw new InvalidDataException("Site de trouvaille dupliqué : "+key);
        }
        var camp=At("Camp des fouilles");var basile=Gift("Camp des fouilles","Maître d’œuvre Basile");
        var vestibule=At("Vestibule du temple");var lens=At("Chambre des lentilles");var folie=At("Chambre de la Folie");
        var fern=At("Faille des fougères");
        Add(CrystalSites,TrinketKey,camp,false,discovery:DiscoveryKind.Veil);
        Add(HerbSites,ClearingEncounter.HerbKey,camp,discovery:DiscoveryKind.Veil);
        Add([PencilSite],PencilKey,vestibule,discovery:DiscoveryKind.Veil,quest:"alex");
        Add([BlueSite],EngravedStones.BlueKey,vestibule,discovery:DiscoveryKind.Veil);
        Add([LensRedSite],EngravedStones.RedKey,lens);
        Add([LensHiddenRedSite],EngravedStones.RedKey,lens,gate:Gate.Arts,discovery:DiscoveryKind.Veil,art:true);
        Add([LensHiddenBlueSite],EngravedStones.BlueKey,lens,gate:Gate.Arts,discovery:DiscoveryKind.Veil,art:true);
        Add([LensHiddenGreenSite],EngravedStones.GreenKey,lens,gate:Gate.Arts,discovery:DiscoveryKind.Veil,art:true);
        Add(AlexRewardSites.Take(2),ClearingEncounter.HerbKey,basile,grant:true);
        Add(AlexRewardSites.Skip(2),EngravedStones.RedKey,basile,grant:true);
        Add(CampTeamRewards.Take(2),ClearingEncounter.HerbKey,basile,grant:true);
        Add(CampTeamRewards.Skip(2),ExpeditionFinds.ManaHerbKey,basile,grant:true);
        Add(ArtsQuestRewards,ClearingEncounter.HerbKey,Gift("Chambre des lentilles","Découvrir les Arts"),grant:true);
        Add([LibraryHemlockSite],TempleLibraryFinds.HemlockKey,At("Bibliothèque du temple"),grant:true);
        Add(FolieHerbSites,ClearingEncounter.HerbKey,folie,gate:Gate.Arts);
        Add([FolieFragmentSite],FolieFinds.FragmentKey,folie,gate:Gate.Arts);
        Add([FolieKeySite],FolieFinds.OldKey,folie,gate:Gate.Arts);
        Add(FernRedSites,EngravedStones.RedKey,fern,gate:Gate.Fern,discovery:DiscoveryKind.Veil);
        Add([FernChestSite],FernFinds.OldRingKey,fern,false,grant:true);
        Add(FernMushroomSites,LuminescentMushroom.Key,At("Grotte des lueurs"),gate:Gate.Fern);
        Add([HotelAppleSite],HotelFinds.AppleKey,At("Hôtel de No’Ooluth"));
        Add([ScoutCache],ClearingEncounter.HerbKey,At("Le Premier toit"),gate:Gate.ExplorerKit);
        Add([LamplighterCache],ClearingEncounter.HerbKey,At("Les Lanternes"),gate:Gate.ExplorerKit);
        Add([MaintenanceSite],PinKey,At("Les Pilotis"),false,Gate.ExplorerKit);
        Add([HuskSite],NoOoluthEquipment.HuskKey,At("Clairière écarlate"),gate:Gate.ExplorerKit);
        foreach(var chest in TempleChestLoot.All)
            foreach(var reward in chest.Rewards)
                Add([reward.Site],reward.ItemKey,At(chest.Place),grant:true);
        return sites;
    }
}
