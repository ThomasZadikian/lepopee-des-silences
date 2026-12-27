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
        ForestSlot.Ring=>d.Bonuses.Pv>=7?12:10,
        ForestSlot.Relic=>d.Bonuses.Pm>=8?12:10,
        _=>throw new ArgumentOutOfRangeException(nameof(d))
    };
    static ForestShopProduct Supply(RunItem item,int price,string description)=>new(item.DefinitionKey,item.DisplayName,price,description);
    static readonly IReadOnlyDictionary<ForestShop,IReadOnlyList<ForestShopProduct>> Stocks=
        Enum.GetValues<ForestShop>().ToDictionary(shop=>shop,shop=>(IReadOnlyList<ForestShopProduct>)Array.AsReadOnly(
            shop==ForestShop.Consumables
                ?new[]{Supply(ClearingEncounter.CreateHerb(),4,"Restaure 20 PV."),Supply(HotelFinds.CreateApple(),6,HotelFinds.AppleEffect)}
                :NoOoluthEquipment.Stock(shop).Where(d=>d.Rarity=="Common")
                    .Select(d=>new ForestShopProduct(d.Key,d.Name,EquipmentPrice(d),d.Bonuses.Label,d)).ToArray()));
    internal static IReadOnlyList<ForestShopProduct> Stock(ForestShop shop)=>Stocks.GetValueOrDefault(shop)??[];
    internal static ForestShopProduct? Find(ForestShop shop,string? key)=>Stock(shop).SingleOrDefault(p=>p.Key==key);
    internal static RunItem SupplyDefinition(string key)=>key switch
    {
        ClearingEncounter.HerbKey=>ClearingEncounter.CreateHerb(),
        HotelFinds.AppleKey=>HotelFinds.CreateApple(),
        _=>throw new ArgumentOutOfRangeException(nameof(key))
    };
}
