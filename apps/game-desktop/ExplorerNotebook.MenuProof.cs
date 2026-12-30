using Godot;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

// Exercise the same controls and callbacks as a real notebook on isolated saves.
internal sealed partial class ExplorerNotebook
{
    static void VerifyMenuActions(Control host)
    {
        static void Check(bool ok,string reason)
        {
            if(!ok)throw new InvalidOperationException("Menus · "+reason);
        }
        static void Press(Button b)
        {
            Check(!b.Disabled&&b.IsVisibleInTree(),"commande inaccessible "+b.Name);
            b.EmitSignal(Button.SignalName.Pressed);
        }
        const string herb=ClearingEncounter.HerbKey;
        var bag=new NativePrologueInventory();
        bag.IntroduceArtsFromStory();
        bag.CollectHotelCrystal();
        bag.Collect(NativePrologueInventory.HerbSites[0]);
        var snapshot=bag.Export();
        int max=bag.MaxVitalityFor("mina");
        bag=NativePrologueInventory.Restore(snapshot with{Companions=snapshot.Companions!.Select(c=>c.Key switch
        {
            "mina"=>c with {Vitality=max-7},"mane"=>c with {Vitality=0},"thomas"=>c with{Vitality=15},_=>c
        }).ToArray()});
        Entry[] Present()=>Party("Porteur",4,bag).Where(e=>e.Key!="thomas").ToArray();
        var party=Present().Select(e=>e.Key).ToArray();
        Check(!bag.ApplyRemedy(herb,"thomas",party).Useful&&!bag.ApplyRemedy(herb,"mane",party).Useful&&
            !bag.ApplyRemedy(herb,"porteur",party).Useful&&bag.Count(herb)==1,"absent, K.O. ou PV pleins");
        int writes=0;
        var launcher=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        host.AddChild(launcher);
        var book=new ExplorerNotebook(launcher,Present,()=>writes++,()=>true,inventory:()=>bag);
        host.AddChild(book);
        var pause=new NativeConversationOverlay(host.GetViewportRect().Size);host.AddChild(pause);
        pause.AddChoice("Reprendre",pause.Hide);pause.PresentPause(book,pause.Hide);launcher.Hide();
        Press((Button)pause.FindChild("Pause-3",true,false)!);
        Check(book.IsOpen&&!pause.Visible&&book.page==3,"accès à l’inventaire depuis la pause");
        launcher.Show();
        Press(book.tiles[herb]);
        book.ToggleFavorite(herb);
        Check(PlayerPreferences.Current.FavoriteItems?.Contains(herb)==true,"favori de l’appareil");
        book.ToggleFavorite(herb);
        Check(book.inspector.FindChild("Remedy-thomas",true,false)==null&&
            book.inspector.FindChild("Remedy-mane",true,false) is Button{Disabled:true},"ciblage du groupe actif");
        Press((Button)book.inspector.FindChild("Remedy-mina",true,false)!);
        Check(bag.VitalityFor("mina")==max&&bag.Count(herb)==0&&bag.Vitality==bag.MaxVitality&&
            !book.tiles.ContainsKey(herb)&&writes==1,"soin individuel plafonné sur Mina");
        bag=NativePrologueInventory.Restore(bag.Export());
        Check(bag.Count(herb)==0&&bag.VitalityFor("mina")==max,"reprise du soin");
        book.motion?.Kill();book.FinishClose();
        var shop=new NativeTownShopOverlay(NoOoluthTownShops.All.Single(s=>s.Shop==ForestShop.Consumables),
            bag,()=>true,()=>{},Present());
        host.AddChild(shop);
        Press((Button)shop.FindChild("IncreaseQuantity",true,false)!);
        Press(shop.PurchaseButton(herb)!);
        Check(bag.Count(herb)==2&&bag.PalaceShards==7,"achat groupé");
        Check(bag.ApplyRemedy(herb,"thomas",["thomas"]).Vitality==20&&bag.VitalityFor("thomas")==35&&
            NativePrologueInventory.Restore(bag.Export()).Count(herb)==1,"herbe achetée utilisée sur Satyr");
        shop.Hide();shop.QueueFree();
        bag.GrantExplorerKit(party);
        var ring=bag.GrantForestReward("alt-force");
        Check(bag.EquipForest(ring.Id,"mina"),"préparation du transfert");
        var before=bag.Export();
        book.OpenTo(3);
        book.bagSearch.Text="force";
        book.bagSearch.EmitSignal(LineEdit.SignalName.TextChanged,"force");
        Press(book.tiles["alt-force"]);
        Press((Button)book.inspector.FindChild("CompareGear",true,false)!);
        Check(book.page==2&&book.candidate?.Id==ring.Id&&book.equipmentSlot==ForestSlot.Ring,"comparaison depuis la grille");
        var predicted=bag.CompareGear("porteur",ForestSlot.Ring,book.candidate!.Definition);
        Press((Button)book.preview.FindChild("ApplyGear",true,false)!);
        Check(book.confirming&&NativePrologueInventory.Equivalent(before,bag.Export()),"aucun transfert avant accord");
        Press((Button)book.preview.FindChild("CancelGear",true,false)!);
        Check(!book.confirming&&NativePrologueInventory.Equivalent(before,bag.Export()),"annulation sans mutation");
        book.PressGear();
        Check(bag.Worn("porteur",ForestSlot.Ring)?.Id==ring.Id&&bag.Worn("mina",ForestSlot.Ring)==null&&
            predicted.Changes.Single(s=>s.Name=="Attaque").After==bag.EffectiveStatsFor("porteur").AttackPower&&
            writes==2,"projection et application identiques");
        book.Turn(3);
        Check(book.bagSelected=="alt-force"&&book.bagSearch.Text=="force","retour à la même recherche");
        book.motion?.Kill();book.FinishClose();book.QueueFree();pause.QueueFree();launcher.QueueFree();
        GD.Print("NOTEBOOK_ACTIONS_OK");
    }
}
