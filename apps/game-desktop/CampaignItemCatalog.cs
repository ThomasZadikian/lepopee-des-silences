using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

// The native campaign resolves every ordinary item by its stable definition key.
// Existing domain factories keep the effect rules; locations and shops do not
// redefine them. A fresh instance is created on every acquisition.
internal static class CampaignItemCatalog
{
    static readonly IReadOnlyDictionary<string,Func<RunItem>> definitions=
        new Dictionary<string,Func<RunItem>>(StringComparer.Ordinal)
        {
            [ClearingEncounter.HerbKey]=ClearingEncounter.CreateHerb,
            [ExpeditionFinds.ManaHerbKey]=ExpeditionFinds.CreateManaHerb,
            [EngravedStones.BlueKey]=EngravedStones.CreateBlue,
            [EngravedStones.RedKey]=EngravedStones.CreateRed,
            [EngravedStones.GreenKey]=EngravedStones.CreateGreen,
            [FolieFinds.FragmentKey]=FolieFinds.CreateFragment,
            [LuminescentMushroom.Key]=LuminescentMushroom.Create,
            [FolieFinds.OldKey]=FolieFinds.CreateKey,
            [FernFinds.OldRingKey]=FernFinds.CreateOldRing,
            [HotelFinds.AppleKey]=HotelFinds.CreateApple,
            [TempleLibraryFinds.HemlockKey]=TempleLibraryFinds.CreateHemlock,
            [NativePrologueInventory.PinKey]=()=>RunItem.Create(NativePrologueInventory.PinKey,"Goupille de treuil",
                "Dans la trousse des Pilotis, cette cheville d’arrêt était enveloppée dans le dessin de la plateforme.",
                RunItemType.Passive,RunItemRarity.Rare,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false),
            [NoOoluthEquipment.HuskKey]=()=>RunItem.Create(NoOoluthEquipment.HuskKey,NoOoluthEquipment.HuskName,NoOoluthEquipment.HuskDescription,
                RunItemType.Consumable,RunItemRarity.Rare,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false),
            [NativePrologueInventory.PencilKey]=()=>RunItem.Create(NativePrologueInventory.PencilKey,"Crayon","Un crayon de bois usé, oublié au milieu des fouilles.",
                RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false),
            [NativePrologueInventory.TrinketKey]=()=>RunItem.Create(NativePrologueInventory.TrinketKey,"Babiole du camp","Un petit objet trouvé dans le camp.",
                RunItemType.Passive,RunItemRarity.Common,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false)
        };
    internal static bool Contains(string key)=>definitions.ContainsKey(key);
    internal static RunItem Create(string key)
    {
        if(!definitions.TryGetValue(key,out var factory))throw new InvalidDataException("Objet de campagne inconnu : "+key);
        var item=factory();
        if(item.DefinitionKey!=key)throw new InvalidDataException("Identifiant de définition incohérent : "+key);
        return item;
    }

    // One instance materialization for pickup, quest reward and merchant.
    internal static RunItem Restore(string key,Guid id,DateTime created,RunItemOrigin origin,bool consumed=false)
    {
        var d=Create(key);
        var item=RunItem.Rehydrate(new(id),d.DefinitionKey,d.DisplayName,d.Description,d.Type,d.Rarity,1,
            d.EffectType,d.EffectAmount,created,category:d.Category,usageMode:d.UsageMode,lifecycle:d.Lifecycle,
            maxStack:d.MaxStack,isUsableInCombat:d.IsUsableInCombat,isUsableOutsideCombat:d.IsUsableOutsideCombat,
            tacticalRange:d.TacticalRange,tacticalAreaShape:d.TacticalAreaShape,requiresLineOfSight:d.RequiresLineOfSight,origin:origin);
        if(consumed)item.ConsumeOne();
        return item;
    }
}
