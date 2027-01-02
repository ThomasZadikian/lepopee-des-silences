using Godot;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;

public partial class Camp
{
    sealed record MapPickup(Site Site,Sprite2D Sprite);
    readonly Dictionary<string,MapPickup> pickups=new(StringComparer.Ordinal);
    bool PickupAvailable(string id)=>VeilVisible&&pickups.TryGetValue(id,out var pickup)&&
        ExplorationVeil.Contains(pos,pickup.Site.At)&&!NativeProfile.Inventory.Collected(id);

    void CreatePickups()
    {
        var crystal=CampItemArt.Crystal();
        var herb=Tex("res://assets/clairiere/medicinale-violette.webp");
        foreach(var g in data.GetProperty("crystals").EnumerateArray())
            AddPickup(Str(g,"id"),Str(g,"label"),P(g),crystal,new(23,17),17);
        foreach(var h in data.GetProperty("herbs").EnumerateArray())
            AddPickup(Str(h,"id"),Str(h,"label"),P(h),herb,new(40,40*herb.GetHeight()/herb.GetWidth()),40*herb.GetHeight()/herb.GetWidth());
        if(pickups.Count!=5)throw new InvalidDataException("Le Camp doit contenir deux cristaux et trois herbes.");
    }

    void AddPickup(string id,string label,Vector2 point,Texture2D texture,Vector2 size,float baseline)
    {
        if(!NativePrologueInventory.IsSite(id)||!grid.Can(point))throw new InvalidDataException($"Trouvaille inaccessible : {id}");
        var sprite=ImageSprite(texture,point-new Vector2(size.X/2,baseline),size);
        Register(sprite,Order(point.Y));sprite.Hide();
        var site=new Site(id,label,point,point);sites.Add(id,site);pickups.Add(id,new(site,sprite));
    }

    void CollectPickup(MapPickup pickup)
    {
        if(!PickupAvailable(pickup.Site.Id)||!InteractionApproach.Reaches(pos,pickup.Site.Stand,grid))return;
        var item=NativeProfile.Inventory.Collect(pickup.Site.Id,ExplorerNotebook.Party(NativeProfile.DisplayName,phase).Select(e=>e.Key));
        if(item==null)return;
        NativeProfile.Inventory.AnchorDiscovery(pickup.Site.Id,pickup.Site.At);
        pickup.Sprite.Hide();
        Save(showNotice:false);hud.QueueRedraw();
    }

    void VerifyCampPickups()
    {
        var original=pos;
        follow=false;zoom=1;Layout();
        if(pickups.Count!=5||pickups.Values.Any(p=>p.Sprite.Visible||Available(p.Site)))
            throw new Exception("Les cinq trouvailles doivent être invisibles et non interactives en vue d’ensemble.");
        var first=pickups[NativePrologueInventory.CrystalSites[0]];
        pos=first.Site.Stand;Interact(first.Site);
        if(NativeProfile.Inventory.Collected(first.Site.Id))throw new Exception("Un objet invisible ne peut pas être ramassé.");
        pos=original;follow=true;zoom=1.48f;Layout();
        if(veil.Toggle()||pickups.Values.Any(p=>p.Sprite.Visible||Available(p.Site)))
            throw new Exception("Le zoom et une activation verrouillée ne révèlent rien.");
        // This method is called only by the smoke; the real authored unlock
        // does not exist yet. Use its saved flag, and restore the lock at the end.
        NativeProfile.Inventory.IntroduceArtsFromStory();
        if(!NativePrologueInventory.Restore(NativeProfile.Inventory.Export()).ArtsIntroduced)
            throw new Exception("Le futur déverrouillage doit survivre à la reprise.");
        follow=false;zoom=1;Layout();
        if(pickups.Values.Any(p=>p.Sprite.Visible||Available(p.Site)))
            throw new Exception("Déverrouiller sans activer ne révèle rien.");
        veil.Advance(10);notebook.VerifyVeilCommand();Layout();
        var distant=pickups[NativePrologueInventory.CrystalSites[1]];
        pos=first.Site.Stand;Layout();
        if(!first.Sprite.Visible||!Available(first.Site)||distant.Sprite.Visible||Available(distant.Site)||
            !veil.Active||!veilOverlay.Visible||!veilGround.Visible||veilGround.ZIndex>=player.Art.Sprite.ZIndex||
            (veilGround.Position+VeilGroundSize*.5f).DistanceTo(pos)>.01f)
            throw new Exception("Le Voile doit révéler uniquement à portée et rester ancré au sol sous le Porteur.");
        var radius=ExplorationVeil.GroundRadius;
        if(!ExplorationVeil.Contains(pos,pos+new Vector2(radius.X,0))||
            !ExplorationVeil.Contains(pos,pos+new Vector2(0,radius.Y))||
            ExplorationVeil.Contains(pos,pos+new Vector2(radius.X+1,0))||
            ExplorationVeil.Contains(pos,pos+new Vector2(0,radius.Y+1)))
            throw new Exception("La portée elliptique doit correspondre à la projection du cercle doré.");
        var farSprite=distant.Sprite.Position+distant.Sprite.Texture.GetSize()*distant.Sprite.Scale/2;
        if(InteractiveAt(farSprite)==distant.Site)throw new Exception("Une trouvaille hors portée ne doit pas être cliquable.");
        // Walk between two real pickup positions, without targeting either.
        var trail=grid.Path(pos,distant.Site.Stand);
        if(trail.Length==0)throw new Exception("Parcours de recherche impraticable.");
        Go(distant.Site.Stand,null);
        bool lostFirst=false;
        for(int i=0;i<800&&route.Count>0;i++)
        {
            _Process(.05);
            if(!ExplorationVeil.Contains(pos,first.Site.At))
            {
                if(first.Sprite.Visible||Available(first.Site))throw new Exception("Sortir du halo doit masquer l’objet.");
                lostFirst=true;
            }
            if(ExplorationVeil.Contains(pos,distant.Site.At))
            {
                if(veil.Active&&(!distant.Sprite.Visible||!Available(distant.Site)))throw new Exception("Entrer dans le halo actif doit révéler l’objet.");
                if(!veil.Active&&(distant.Sprite.Visible||Available(distant.Site)))throw new Exception("Le Voile expiré ne révèle pas l’objet.");
            }
            if(veil.Active&&(veilGround.Position+VeilGroundSize*.5f).DistanceTo(pos)>.01f)
                throw new Exception("Le halo doit suivre les appuis du Porteur pendant la marche.");
        }
        if(!lostFirst||pos.DistanceTo(distant.Site.At)>14)throw new Exception("La portée doit évoluer pendant une vraie marche.");
        // The distant site is more than five seconds of walking away: don't
        // require one cast to survive the whole map. The actual cooldown must
        // finish before a second cast can reveal the destination.
        if(!veil.Active){veil.Advance(10);notebook.VerifyVeilCommand();Layout();}
        if(!distant.Sprite.Visible||!Available(distant.Site)||first.Sprite.Visible)
            throw new Exception("La seconde trouvaille ne se révèle qu’avec un nouveau Voile local.");
        notebook.VerifyVeilCommand();Layout();
        if(veil.Active||veilOverlay.Visible||veilGround.Visible||pickups.Values.Any(p=>p.Sprite.Visible||Available(p.Site)))
            throw new Exception("Désactiver le voile doit masquer la zone et les objets non ramassés.");
        // Return within sight of the first pickup before casting, then use its actual click site.
        var near=grid.Path(pos,first.Site.Stand).FirstOrDefault(p=>ExplorationVeil.Contains(p,first.Site.At)&&p.DistanceTo(first.Site.At)>70);
        if(near==Vector2.Zero)throw new Exception("Aucun appui proche de la trouvaille.");
        Go(near,null);for(int i=0;i<800&&route.Count>0;i++)_Process(.05);
        veil.Advance(10);notebook.VerifyVeilCommand();Layout();
        var at=first.Sprite.Position+first.Sprite.Texture.GetSize()*first.Sprite.Scale/2;
        if(!first.Sprite.Visible||InteractiveAt(at)!=first.Site)throw new Exception("Le cristal à portée doit répondre au clic sur son sprite.");
        Go(first.Site.Stand,first.Site);
        for(int i=0;i<300&&pending!=null;i++)_Process(.05);
        if(!NativeProfile.Inventory.Collected(first.Site.Id)||first.Sprite.Visible)
            throw new Exception("La marche vers le cristal doit déclencher son ramassage.");
        foreach(var pickup in pickups.Values.Where(p=>p!=first))
        {
            pos=pickup.Site.Stand;Layout();
            _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
            if(!NativeProfile.Inventory.Collected(pickup.Site.Id)||pickup.Sprite.Visible||Available(pickup.Site))
                throw new Exception($"Ramassage non confirmé : {pickup.Site.Id}");
            Interact(pickup.Site); // duplicate must have no effect
        }
        var bag=NativeProfile.Inventory;
        if(bag.Count(NativePrologueInventory.TrinketKey)!=2||bag.Count(ClearingEncounter.HerbKey)!=3+(bag.CampTeamCompleted?2:0)||bag.Count(ExpeditionFinds.ManaHerbKey)!=(bag.CampTeamCompleted?2:0)||
            bag.Items.Any(item=>item.Rarity!=RunItemRarity.Common||MerchantTrade.SalePrice(item)!=0)||
            bag.Items.Where(item=>item.DefinitionKey==NativePrologueInventory.TrinketKey).Any(item=>item.EffectType!=RunItemEffectType.None||item.IsUsableInCombat||item.IsUsableOutsideCombat)||
            bag.Items.Where(item=>item.DefinitionKey==ClearingEncounter.HerbKey).Any(item=>item.EffectType!=RunItemEffectType.Heal||item.EffectAmount!=180||!item.IsUsableInCombat||!item.IsUsableOutsideCombat))
            throw new Exception("Métadonnées, quantité ou prix des objets incorrects.");
        var saved=bag.Export();
        string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"camp-pickups-{Guid.NewGuid():N}.json");
        try
        {
            var checkpoint=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"camp",NativeProfile.Name,
                pos.X,pos.Y,follow,phase,CampArrival:arrivalStage,Bag:saved);
            if(!NativePrologueSave.Write(checkpoint,path))throw new Exception("Inventaire non enregistré.");
            var loaded=NativePrologueSave.Read(path);
            if(loaded?.Bag==null||!NativePrologueInventory.Equivalent(saved,loaded.Bag)||
                NativePrologueSave.Write(checkpoint with{Bag=saved with{Pickups=[..saved.Pickups,saved.Pickups[0]]}},path))
                throw new Exception("Les identifiants des trouvailles doivent être persistants et uniques.");
            NativeProfile.Inventory=NativePrologueInventory.Restore(loaded.Bag);
        }
        finally{System.IO.File.Delete(path);}
        Layout();
        if(!NativePrologueInventory.Equivalent(saved,NativeProfile.Inventory.Export())||pickups.Values.Any(p=>p.Sprite.Visible))
            throw new Exception("Une reprise ne doit pas faire réapparaître les objets.");
        NativeProfile.Inventory=NativePrologueInventory.Restore(NativeProfile.Inventory.Export() with{ArtsIntroduced=false});
        veil=new ExplorationVeil(()=>NativeProfile.ArtsIntroduced);Layout();
        notebook.VerifyInventory(3+(NativeProfile.Inventory.CampTeamCompleted?2:0),2);
        // Exercise the existing player-domain heal with a large deficit, then a smaller deficit and at full life.
        var healing=new NativePrologueInventory(450,85);
        foreach(var id in NativePrologueInventory.HerbSites)healing.Collect(id);
        if(healing.UseHerb()!=180||healing.Vitality!=630||healing.UseHerb()!=180||healing.Vitality!=810||
            healing.UseHerb()!=40||healing.Vitality!=850||healing.Count(ClearingEncounter.HerbKey)!=0||healing.UseHerb()!=0)
            throw new Exception("Les herbes doivent restaurer 180 PV, plafonnés au maximum, et être consommées.");
        if(healing.Collect(NativePrologueInventory.HerbSites[0])!=null)throw new Exception("Une herbe consommée ne doit pas repousser.");
        var full=new NativePrologueInventory();full.Collect(NativePrologueInventory.HerbSites[0]);
        if(full.UseHerb()!=0||full.Count(ClearingEncounter.HerbKey)!=1)throw new Exception("Un soin à vitalité maximale ne doit pas gaspiller l’herbe.");
        pos=original;Layout();
        GetTree().Root.SetMeta("camp_inventory_verified",System.Text.Json.JsonSerializer.Serialize(NativeProfile.Inventory.Export()));
        GD.Print("CAMP_PICKUPS_OK : 5 trouvailles uniques, verrou narratif, halo ancré, portée locale, sortie/entrée de portée, chemin, clic/E, inventaire commun, soin 180 PV et reprise.");
    }
}

// The node atlas frame includes a large transparent margin. The visible crystal
// is cropped identically on the painted map and in the inventory, without editing the atlas.
internal static class CampItemArt
{
    internal static AtlasTexture Crystal()
    {
        using var doc=System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/noeuds.json"));
        var f=doc.RootElement.GetProperty("frames").GetProperty("eclats-palais").GetProperty("rect");
        return new AtlasTexture{Atlas=GD.Load<Texture2D>("res://assets/noeuds.png"),
            Region=new Rect2(f[0].GetSingle()+53,f[1].GetSingle()+104,23,17),FilterClip=true};
    }
}
