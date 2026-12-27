using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;
using Godot;

internal static class NativeForestCommerceProof
{
    internal static void Verify()
    {
        void Require(bool pass,string why){if(!pass)throw new InvalidOperationException("Commerce : "+why);}
        var stocks=Enum.GetValues<ForestShop>().SelectMany(NoOoluthShopCatalog.Stock).ToArray();
        var present=new HashSet<string>{"porteur","mina","thomas"};
        Require(NativeTownShopOverlay.EquipmentDetail(NoOoluthEquipment.Find("shop-mina")!,present).Contains("Arme d’Ourson")&&
            NativeTownShopOverlay.EquipmentDetail(NoOoluthEquipment.Find("shop-mane")!,present).Contains("hors du groupe")&&
            NativeTownShopOverlay.EquipmentDetail(NoOoluthEquipment.Find("shop-ring")!,present).Contains("Anneau (accessoire)"),"armes personnelles, accessoires communs et disponibilité affichés");
        Require(stocks.Length==23&&stocks.Select(s=>s.Key).Distinct().Count()==23&&stocks.All(s=>s.Price>0&&s.Price<=15),"catalogue commun et prix accessibles");
        Require(NoOoluthShopCatalog.Stock(ForestShop.Weapons).Count==4&&NoOoluthShopCatalog.Stock(ForestShop.Armor).Count==6&&
            NoOoluthShopCatalog.Stock(ForestShop.Accessories).Count==11&&NoOoluthShopCatalog.Stock(ForestShop.Consumables).Count==2,"quatre stocks fixes");
        Require(stocks.Where(s=>s.Equipment!=null).All(s=>s.Equipment is {Starter:false,Rarity:"Common"})&&
            NoOoluthShopCatalog.Find(ForestShop.Consumables,FernFinds.OldRingKey)==null&&
            NoOoluthShopCatalog.Find(ForestShop.Consumables,FolieFinds.OldKey)==null,"aucun objet rare ni clé");

        var completed=NoOoluthSaveProof.CompletedFixture();
        var bag=NativePrologueInventory.Restore(completed.Bag);
        Require(!new NativePrologueInventory().TryPurchase(ForestShop.Consumables,HotelFinds.AppleKey,1,out _),"achat trop tôt");
        Require(bag.CollectHotelCrystal()&&bag.PalaceShards==15&&!bag.ExplorerEquipmentIntroduced,"premiers éclats réels");
        var before=bag.Export();
        Require(!bag.TryPurchase(ForestShop.Weapons,"shop-head",1,out _)&&!bag.TryPurchase(ForestShop.Weapons,"starter-mina",1,out _)&&
            !bag.TryPurchase(ForestShop.Weapons,"shop-mina",0,out _)&&!bag.TryPurchase(ForestShop.Weapons,"shop-mina",int.MaxValue,out _)&&
            !bag.TryPurchase(ForestShop.Weapons,"shop-mina",2,out _)&&NativePrologueInventory.Equivalent(before,bag.Export()),"refus sans effet");
        Require(!bag.TryPurchase(ForestShop.Weapons,"shop-mina",1,out _,()=>false)&&NativePrologueInventory.Equivalent(before,bag.Export()),"échec du checkpoint sans débit ni instance");
        Require(bag.TryPurchase(ForestShop.Weapons,"shop-mina",1,out _)&&bag.PalaceShards==3&&bag.OwnedCount("shop-mina")==1,"arme avant kit");
        var weapon=bag.ForestGearItems.Single();
        Require(!bag.EquipForest(weapon.Id,"porteur")&&bag.EquipForest(weapon.Id,"mina"),"restriction personnelle avant kit");
        var bought=bag.Export();
        Require(NativePrologueInventory.Valid(bought),"sauvegarde sans kit mais avec arme");
        bag=NativePrologueInventory.Restore(bought);
        Require(bag.EquippedForest("mina",ForestSlot.MainWeapon)?.Id==weapon.Id&&bag.GrantExplorerKit(["porteur","mina","thomas"])&&
            !bag.GrantExplorerKit(["porteur","mina","thomas"])&&bag.EquippedForest("mina",ForestSlot.MainWeapon)?.Id==weapon.Id&&bag.OwnedCount("starter-mina")==1,"kit futur sans remplacement ni duplicata");
        Require(bag.GrantExplorerKit(["mane"])&&!bag.GrantExplorerKit(["mane"]),"kit de réunion indépendant");
        Require(NativePrologueInventory.Valid(bag.Export()),"sauvegarde kit mixte");

        // Repeat purchases in separate transactions, and a failed checkpoint
        // must never mark or exhaust the original authored herb sites.
        var herbs=NativePrologueInventory.Restore(completed.Bag);
        herbs.CollectHotelCrystal();
        int existingHerbs=herbs.OwnedCount(ClearingEncounter.HerbKey);
        Require(herbs.TryPurchase(ForestShop.Consumables,ClearingEncounter.HerbKey,1,out _)&&
            herbs.TryPurchase(ForestShop.Consumables,ClearingEncounter.HerbKey,2,out _)&&herbs.PalaceShards==3&&
            herbs.OwnedCount(ClearingEncounter.HerbKey)==existingHerbs+3&&NativePrologueInventory.HerbSites.All(s=>!herbs.Collected(s)),
            "réachat de la même herbe, sans fausse collecte");
        Require(!herbs.TryPurchase(ForestShop.Consumables,ClearingEncounter.HerbKey,1,out _)&&herbs.PalaceShards==3&&
            herbs.OwnedCount(ClearingEncounter.HerbKey)==existingHerbs+3,"insolvabilité sans gain");

        // Fresh, real hotel income: two supplies are independent of apples found in the hotel.
        bag=NativePrologueInventory.Restore(completed.Bag);
        bag.CollectHotelCrystal();
        var root=Path.Combine(Path.GetTempPath(),"iw-commerce-proof-"+Guid.NewGuid().ToString("N"));
        try
        {
            var archive=new NativeSaveArchive(root);
            var arrival=NativePrologueTravel.ContinueCompletedCorridor(completed,new Vector2(600,3500))!;
            Require(bag.TryPurchase(ForestShop.Consumables,HotelFinds.AppleKey,2,out _,()=>archive.WriteAutomatic(arrival with {Bag=bag.Export()},900))&&
                bag.PalaceShards==3&&bag.OwnedCount(HotelFinds.AppleKey)==2&&!bag.Collected(NativePrologueInventory.HotelAppleSite),"achat répétable sans fausse collecte");
            var saved=archive.Automatic().Entry!.Snapshot.Bag;
            Require(NativePrologueInventory.Equivalent(bag.Export(),saved),"checkpoint avec débit et deux objets");
            bag=NativePrologueInventory.Restore(saved);
            Require(bag.Items.Where(i=>i.DefinitionKey==HotelFinds.AppleKey).All(i=>i.Origin?.Kind==RunItemOriginKind.Merchant),"origine métier");
            var apples=bag.Items.Where(i=>i.DefinitionKey==HotelFinds.AppleKey).ToArray();
            Require(apples[0].Id!=apples[1].Id&&bag.CanUseApple("porteur"),"instances distinctes");
            Require(bag.UseApple("porteur").Mana>0&&bag.OwnedCount(HotelFinds.AppleKey)==1,"usage menu d’une des deux instances");
            bag.MarkCombatItemsConsumed([bag.Items.Single(i=>i.DefinitionKey==HotelFinds.AppleKey).Id.Value]);
            Require(bag.OwnedCount(HotelFinds.AppleKey)==0&&!bag.Collected(NativePrologueInventory.HotelAppleSite),"usage combat du solde");
            Require(bag.Collect(NativePrologueInventory.HotelAppleSite)!=null&&bag.Collected(NativePrologueInventory.HotelAppleSite),"collecte réelle encore possible");
            Require(archive.WriteAutomatic(arrival with{Bag=bag.Export()})&&NativePrologueInventory.Equivalent(bag.Export(),archive.Automatic().Entry!.Snapshot.Bag),"sauvegarde après usage");
            Require(!NativePrologueInventory.Valid(saved! with{MerchantSupplies=[saved!.MerchantSupplies![0],saved.MerchantSupplies[0]]})&&
                !NativePrologueInventory.Valid(saved with{MerchantSupplies=[saved.MerchantSupplies![0] with{DefinitionKey=FolieFinds.OldKey}]}),"reprise invalide refusée");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        GD.Print("NOOOLUTH_COMMERCE_OK : stocks, prix, débit, rejet, transaction de sauvegarde, achats répétés, usage, kit et reprise.");
    }
}
