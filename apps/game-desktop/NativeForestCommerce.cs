using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

internal sealed partial class NativePrologueInventory
{
    // Merchants do not create or mark one-time PickupRecord sites. Purchased
    // supplies use individually addressable instances for the existing item
    // actions in exploration and combat. Consumed purchases need no history.
    internal sealed record MerchantSupply(string DefinitionKey,Guid ItemId,DateTime CreatedAtUtc);
    readonly List<RunItem> purchasedSupplies=[];
    const int PurchaseCapacity=200; // retains room for the kit and the save envelope
    internal int OwnedCount(string productKey)=>Count(productKey)+forestGear.Count(g=>g.DefinitionKey==productKey);

    static RunItem CreateMerchantSupply(MerchantSupply record)
    {
        // A persisted merchant entry must still belong to the authorized stock.
        if(NoOoluthShopCatalog.Find(ForestShop.Consumables,record.DefinitionKey)==null)
            throw new InvalidDataException("Objet marchand inconnu : "+record.DefinitionKey);
        return CampaignItemCatalog.Restore(record.DefinitionKey,record.ItemId,record.CreatedAtUtc,
            new RunItemOrigin(RunItemOriginKind.Merchant,"No’Ooluth","Marchand de consommables"));
    }

    internal bool CanPurchase(ForestShop shop,string productKey,int quantity,out string reason)
    {
        reason="";
        if(!ArtsIntroduced){reason="Le commerce n’est pas encore accessible.";return false;}
        if(NoOoluthShopCatalog.Find(shop,productKey) is not {} p){reason="Cet article n’est pas en vente ici.";return false;}
        if(quantity<=0||quantity>PurchaseCapacity){reason="Quantité invalide.";return false;}
        if((long)p.Price*quantity>PalaceShards){reason="Éclats du Palais insuffisants.";return false;}
        if(forestGear.Count(g=>NoOoluthEquipment.Find(g.DefinitionKey) is {Starter:false,PrologueStarter:false})+purchasedSupplies.Count(i=>i.Quantity>0)+quantity>PurchaseCapacity)
        {reason="Inventaire plein.";return false;}

        return true;
    }

    internal bool TryPurchase(ForestShop shop,string productKey,int quantity,out string reason,Func<bool>? persist=null)
    {
        if(!CanPurchase(shop,productKey,quantity,out reason))return false;
        var p=NoOoluthShopCatalog.Find(shop,productKey)!;
        // Stage every instance and any allocation before touching the wallet.
        // On the Godot game thread, the only remaining operation after the
        // debit is appending the already validated instances (no async gap).
        if(p.Equipment!=null)
        {
            var gear=Enumerable.Range(0,quantity).Select(_=>new ForestGear(Guid.NewGuid(),p.Key)).ToArray();
            forestGear.EnsureCapacity(forestGear.Count+gear.Length);
            return CommitPurchase(forestGear,gear,p.Price*quantity,persist,out reason);
        }
        else
        {
            var now=DateTime.UtcNow;
            var supplies=Enumerable.Range(0,quantity).Select(_=>CreateMerchantSupply(new(p.Key,Guid.NewGuid(),now))).ToArray();
            purchasedSupplies.RemoveAll(i=>i.Quantity==0);
            purchasedSupplies.EnsureCapacity(purchasedSupplies.Count+supplies.Length);
            return CommitPurchase(purchasedSupplies,supplies,p.Price*quantity,persist,out reason);
        }
    }

    // The optional native checkpoint sees both changes at once. If it refuses
    // to commit, retain neither the new items nor the debit.
    bool CommitPurchase<T>(List<T> inventory,T[] additions,int price,Func<bool>? persist,out string reason)
    {
        reason="";
        if(!wallet.TrySpendCurrency(price)){reason="Éclats du Palais insuffisants.";return false;}
        int start=inventory.Count;
        inventory.AddRange(additions);
        bool committed=false;
        try
        {
            committed=persist?.Invoke()??true;
            if(!committed)reason="Achat annulé : sauvegarde impossible.";
            else NotifyItemsAcquired(additions[0] switch
            {
                RunItem item=>$"{item.DisplayName} ×{additions.Length}",
                ForestGear gear=>$"{NoOoluthEquipment.Find(gear.DefinitionKey)!.Name} ×{additions.Length}",
                _=>"Achat effectué"
            });
            return committed;
        }
        finally
        {
            if(!committed){inventory.RemoveRange(start,additions.Length);wallet.AwardCurrency(price);}
        }
    }

    MerchantSupply[] ExportMerchantSupplies()=>purchasedSupplies.Where(i=>i.Quantity>0)
        .Select(i=>new MerchantSupply(i.DefinitionKey,i.Id.Value,i.CreatedAtUtc)).OrderBy(i=>i.ItemId).ToArray();

    static bool ValidMerchantSupplies(Snapshot s)
    {
        var supplies=s.MerchantSupplies??[];
        if(supplies.Length==0)return true;
        if(!s.ArtsIntroduced||supplies.Length>PurchaseCapacity||supplies.Any(p=>p==null||p.ItemId==Guid.Empty||
            NoOoluthShopCatalog.Find(ForestShop.Consumables,p.DefinitionKey)==null))return false;
        var ids=supplies.Select(p=>p.ItemId).ToHashSet();
        return ids.Count==supplies.Length&&!(s.Pickups??[]).Any(p=>p!=null&&ids.Contains(p.ItemId))&&
            !(s.ForestEquipment??[]).Any(g=>g!=null&&ids.Contains(g.Id));
    }
}
