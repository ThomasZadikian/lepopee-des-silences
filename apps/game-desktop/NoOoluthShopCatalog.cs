using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

internal sealed record ForestShopProduct(string Key,string Name,int Price,string Description,ForestEquipmentDefinition? Equipment=null);

// Only authored common equipment and repeatable ordinary supplies. Prices are
// provisional, in Palace shards; no random rolls, rarity variants or restocks.
internal static class NoOoluthShopCatalog
{
    static int EquipmentPrice(ForestEquipmentDefinition d)=>d.Slot switch
    {
        ForestSlot.MainWeapon=>12,
        ForestSlot.Head or ForestSlot.Cape or ForestSlot.Wrist or ForestSlot.Hand=>8,
        ForestSlot.Legs or ForestSlot.Feet=>10,
        ForestSlot.Neck=>8,
        ForestSlot.Ring=>d.Key=="shop-ring"?12:10,
        ForestSlot.Relic=>d.Key=="shop-relic"?12:10,
        _=>throw new ArgumentOutOfRangeException(nameof(d))
    };
    static ForestShopProduct Supply(RunItem item,int price,string description)=>new(item.DefinitionKey,item.DisplayName,price,description);
    static readonly IReadOnlyDictionary<ForestShop,IReadOnlyList<ForestShopProduct>> Stocks=
        Enum.GetValues<ForestShop>().ToDictionary(shop=>shop,shop=>(IReadOnlyList<ForestShopProduct>)Array.AsReadOnly(
            shop==ForestShop.Consumables
                ?new[]{Supply(CampaignItemCatalog.Create(ClearingEncounter.HerbKey),4,$"Restaure {CampaignConsumableBalance.MedicalHerb} PV."),Supply(CampaignItemCatalog.Create(HotelFinds.AppleKey),6,HotelFinds.AppleEffect)}
                :NoOoluthEquipment.Stock(shop).Where(d=>d.Rarity=="Common")
                    .Select(d=>new ForestShopProduct(d.Key,d.Name,EquipmentPrice(d),d.Bonuses.Label,d)).ToArray()));
    internal static IReadOnlyList<ForestShopProduct> Stock(ForestShop shop)=>Stocks.GetValueOrDefault(shop)??[];
    internal static ForestShopProduct? Find(ForestShop shop,string? key)=>Stock(shop).SingleOrDefault(p=>p.Key==key);
    internal static RunItem SupplyDefinition(string key)=>Find(ForestShop.Consumables,key)!=null
        ?CampaignItemCatalog.Create(key):throw new ArgumentOutOfRangeException(nameof(key));
}
