using Godot;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

// Exercise the same controls and callbacks as a real notebook on isolated saves.
internal sealed partial class ExplorerNotebook
{
    static async Task VerifyMenuActions(Control host)
    {
        async Task Frame()=>await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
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
        int artActivations=0;
        var artLauncher=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>artActivations++);
        host.AddChild(artLauncher);
        var book=new ExplorerNotebook(launcher,Present,()=>writes++,()=>true,inventory:()=>bag);
        host.AddChild(book);
        var pause=new NativeConversationOverlay(host.GetViewportRect().Size);host.AddChild(pause);
        pause.AddChoice("Reprendre",pause.Hide);pause.PresentPause(book,pause.Hide);
        Press((Button)pause.FindChild("Pause-Arts",true,false)!);
        await Frame();await Frame();
        Check(artActivations==1&&!pause.Visible,"la palette d’Arts demeure accessible à la souris depuis Menu");
        pause.PresentPause(book,pause.Hide);launcher.Hide();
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
        Check(book.GetChildren().OfType<FieldRecoveryBurst>().Count(b=>b.Health&&!b.Mana)==1,
            "étoiles communes sur le portrait du bénéficiaire, même au dernier objet consommé");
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
        Check(bag.ApplyRemedy(herb,"thomas",["thomas"]).Vitality==180&&bag.VitalityFor("thomas")==195&&
            NativePrologueInventory.Restore(bag.Export()).Count(herb)==1,"herbe achetée utilisée sur Satyr");
        shop.Hide();shop.QueueFree();
        await Frame();await Frame();
        bag.GrantExplorerKit(party);
        var ring=bag.GrantForestReward("alt-force");
        Check(bag.EquipForest(ring.Id,"mina"),"préparation du transfert");
        // A shared equipment compatibility display must distinguish allowed and forbidden heroes.
        bag.GrantForestReward("shop-porteur");
        book.OpenTo(3);
        book.bagSearch.Text="lanterne des crêtes";
        book.bagSearch.EmitSignal(LineEdit.SignalName.TextChanged,"lanterne des crêtes");
        Press(book.tiles["shop-porteur"]);
        void CheckPortrait(Control container,string key,bool allowed)
        {
            var face=container.FindChild("EquipmentFace-"+key,true,false) as TextureRect;
            Check(face!=null&&face.Texture!=null&&face.IsVisibleInTree()&&
                (face.Material==null)==allowed,"portrait de compatibilité "+key);
            Check(((Control)face!.GetParent()).GetGlobalRect().Encloses(face.GetGlobalRect()),"portrait dans sa carte "+key);
        }
        CheckPortrait(book.inspector,"porteur",true);
        CheckPortrait(book.inspector,"mina",false);
        CheckPortrait(book.inspector,"mane",false);
        Check(book.inspector.FindChild("EquipmentFace-thomas",true,false)==null,"allié absent non révélé");
        Press((Button)book.inspector.FindChild("CompareGear",true,false)!);
        Check(book.page==2&&book.candidate?.Key=="shop-porteur","pièce personnelle sélectionnée");
        CheckPortrait(book.wearer,"porteur",true);
        CheckPortrait(book.wearer,"mina",false);
        CheckPortrait(book.wearer,"mane",false);
        Check(book.wearer.FindChild("Wearer-mina",true,false) is Button{Disabled:false},"navigation entre héros préservée");
        book.motion?.Kill();book.FinishClose();
        await Frame();await Frame();
        var arms=new NativeTownShopOverlay(NoOoluthTownShops.All.Single(s=>s.Shop==ForestShop.Weapons),bag,()=>true,()=>{},Present());
        host.AddChild(arms);
        CheckPortrait(arms,"porteur",true);
        CheckPortrait(arms,"mina",false);
        CheckPortrait(arms,"mane",false);
        Check(arms.FindChild("EquipmentCompatibility-mina",true,false) is Button{Disabled:true},"comparaison incompatible bloquée");
        var satyrOffer=arms.FindChildren("*","Button",true,false).OfType<Button>()
            .Single(b=>b.TooltipText.StartsWith("Livre de terrain relié ·"));
        Press(satyrOffer);
        foreach(var hero in party)CheckPortrait(arms,hero,false);
        Check(arms.FindChild("EquipmentCompatibility-porteur",true,false) is Button{Disabled:true},"aucune comparaison pour le propriétaire absent");
        arms.Hide();arms.QueueFree();
        await Frame();await Frame();
        var accessories=new NativeTownShopOverlay(NoOoluthTownShops.All.Single(s=>s.Shop==ForestShop.Accessories),bag,()=>true,()=>{},Present());
        host.AddChild(accessories);
        foreach(var hero in party)CheckPortrait(accessories,hero,true);
        Press((Button)accessories.FindChild("EquipmentCompatibility-mina",true,false)!);
        accessories.Hide();accessories.QueueFree();
        await Frame();await Frame();
        // All four known allies fit a common item, without hiding a K.O. ally.
        var quartet=new Control{Size=new(550,70)};host.AddChild(quartet);
        ExpeditionUi.EquipmentCompatibilityStrip(quartet,NoOoluthEquipment.Find("shop-ring")!,
            Party("Porteur",4,bag),0,0,550,70);
        foreach(var hero in Party("Porteur",4,bag))CheckPortrait(quartet,hero.Key,true);
        quartet.QueueFree();await Frame();await Frame();
        var before=bag.Export();
        book.OpenTo(3);
        book.bagSearch.Text="force";
        book.bagSearch.EmitSignal(LineEdit.SignalName.TextChanged,"force");
        Press(book.tiles["alt-force"]);
        foreach(var hero in party)CheckPortrait(book.inspector,hero,true);
        Press((Button)book.inspector.FindChild("CompareGear",true,false)!);
        Check(book.page==2&&book.candidate?.Id==ring.Id&&book.equipmentSlot==ForestSlot.Ring,"comparaison depuis la grille");
        foreach(var hero in party)CheckPortrait(book.wearer,hero,true);
        GD.Print("EQUIPMENT_COMPATIBILITY_UI_OK");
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
        book.motion?.Kill();book.FinishClose();book.QueueFree();pause.QueueFree();launcher.QueueFree();artLauncher.QueueFree();
        await Frame();await Frame();
        GD.Print("NOTEBOOK_ACTIONS_OK");
    }
}
