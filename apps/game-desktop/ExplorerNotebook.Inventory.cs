using Godot;
using Leds.GameEngine.Domain.Runs;
using Leds.Catalog.Domain.Items;
using static ExpeditionUi;

internal sealed partial class ExplorerNotebook
{
    sealed record Row(string Key,string Name,int Quantity,string Rarity,RunItem? Item,ForestEquipmentDefinition? Gear,bool Worn)
    {
        internal bool Remedy=>Item!=null&&NativePrologueInventory.IsRemedy(Key);
        internal int Kind=>Gear!=null?3:Remedy?1:Item?.CanConsumeInCombat==true?2:4;
        internal string Effect=>Gear?.EffectLabel??ExpeditionUi.Effect(Item!);
    }
    static readonly string[] Filters=["Tout","Soins","Combat","Équipement","Autres","★ Favoris"];
    static readonly string[] Orders=["Catégorie","Nom","Quantité"];
    readonly Dictionary<string,Button> tiles=[];
    readonly List<Button> filters=[];
    readonly HashSet<string> favorites=new(PlayerPreferences.Current.FavoriteItems??[],StringComparer.Ordinal);
    string? bagSelected;
    string query="";
    int filter,order,offset;
    bool listView;
    Control inspector=null!,shelf=null!;
    LineEdit bagSearch=null!;
    ScrollContainer? shelfScroll;
    IEnumerable<Row> Contents()
    {
        var bag=inventory();
        foreach(var group in bag.Items.Where(x=>x.DefinitionKey!=FernFinds.OldRingKey).GroupBy(x=>x.DefinitionKey))
        {
            var item=group.First();
            yield return new(group.Key,item.DisplayName,group.Sum(i=>i.Quantity),item.Rarity.ToString(),item,null,false);
        }
        foreach(var group in bag.Wardrobe().GroupBy(x=>x.Key))
        {
            var d=group.First().Definition;
            yield return new(d.Key,d.Name,group.Count(),d.Rarity,null,d,group.Any(p=>p.Owner!=null));
        }
    }
    void InventoryView()
    {
        L(content,"Inventaire",72,133,362,65,46);
        L(content,"Éclats du Palais : "+inventory().PalaceShards,75,810,463,41,20,Brass);
        bagSearch=new LineEdit{Text=query,Position=new(468,150),Size=new(268,47),PlaceholderText="Rechercher…   Ctrl + F",ClearButtonEnabled=true};
        bagSearch.AddThemeFontSizeOverride("font_size",NativeTypography.Body);
        content.AddChild(bagSearch);
        bagSearch.TextChanged+=s=>{query=s;Populate();};
        var sort=B(content,"Tri · "+Orders[order],749,150,210,47,null,19);
        sort.Pressed+=()=>{order=(order+1)%Orders.Length;sort.Text="Tri · "+Orders[order];Populate();};
        filters.Clear();int x=74;
        for(int i=0;i<Filters.Length;i++)
        {
            int target=i,w=Filters[i].Length*11+38;
            filters.Add(B(content,Filters[i],x,218,w,47,()=>{filter=target;Populate();},19));x+=w+5;
        }
        var mode=B(content,listView?"Grille":"Liste",853,218,106,47,null,19);
        mode.Pressed+=()=>{listView=!listView;mode.Text=listView?"Grille":"Liste";Populate();};
        shelf=Region(content,74,286,914,526);
        Panel(content,996,145,611,700);
        inspector=Region(content,1024,168,554,650);
        Populate(offset);
    }
    void Populate(int scroll=0)
    {
        Clear(shelf);tiles.Clear();Clear(inspector);
        for(int i=0;i<filters.Count;i++)Paint(filters[i],i==filter);
        var items=Contents().Where(r=>(filter switch{0=>true,5=>favorites.Contains(r.Key),2=>r.Item?.CanConsumeInCombat==true,_=>filter==r.Kind})
            &&r.Name.Contains(query.Trim(),StringComparison.CurrentCultureIgnoreCase));
        var rows=items.OrderBy(r=>order switch{0=>r.Kind,2=>-r.Quantity,_=>0}).ThenBy(r=>r.Name).ToArray();
        if(rows.All(r=>r.Key!=bagSelected))bagSelected=rows.FirstOrDefault()?.Key;
        if(rows.Length==0)
        {
            shelfScroll=null;
            L(shelf,filter==5?"Aucun favori dans cette sélection.":"Aucun objet dans cette sélection.",0,84,885,55,29,Mute,true);
            L(inspector,"Les objets marqués d’une étoile apparaissent dans les favoris.",15,196,506,136,24,Mute,true,true);
            return;
        }
        var (sc,grid)=Grid(shelf,listView?1:7,0,0,908,505,10);shelfScroll=sc;
        foreach(var r in rows)
        {
            var b=B(grid,"",0,0,listView?873:117,listView?72:117,()=>Inspect(r));
            b.TooltipText=r.Name+" ×"+r.Quantity+" · "+r.Effect;
            tiles.Add(r.Key,b);b.SetMeta("rarity",r.Rarity);
            var art=Pic(b,Icon(r.Key),7,5,listView?62:103,listView?62:101);
            if(r.Key==ExpeditionFinds.ManaHerbKey)art.Modulate=new Color(.58f,.92f,1);
            if(listView)
            {
                L(b,r.Name,97,1,347,68,24);
                L(b,r.Effect,450,1,342,68,17,Mute,false,true);
            }
            if(favorites.Contains(r.Key))L(b,"★",5,0,35,34,22,Brass);
            if(r.Worn)L(b,"✓",6,listView?39:83,40,30,20,Gain);
            L(b,"×"+r.Quantity,listView?800:66,listView?18:82,50,33,19,Ivory,true);
            Paint(b,false,EquipmentRarity(r.Rarity));
            b.FocusEntered+=()=>{if(bagSelected!=r.Key)Inspect(r);};
        }
        Inspect(rows.First(r=>r.Key==bagSelected));
        sc.SetDeferred(ScrollContainer.PropertyName.ScrollVertical,scroll);
        L(shelf,$"{rows.Length} {(rows.Length==1?"objet":"objets")}       ★  Favori       ✓  Équipé",446,522,442,41,18,Mute,true);
    }
    void FocusItem()
    {
        if(bagSelected!=null&&tiles.TryGetValue(bagSelected,out var tile))tile.GrabFocus();
        else filters[0].GrabFocus();
    }
    void ToggleFavorite(string key)
    {
        if(!favorites.Add(key))favorites.Remove(key);
        bool saved=(PlayerPreferences.Current with{FavoriteItems=favorites.Order(StringComparer.Ordinal).ToArray()}).Save();
        Populate(shelfScroll?.ScrollVertical??0);FocusItem();
        if(!saved)L(inspector,"Favoris non enregistrés",0,46,325,27,17,Loss);
    }
    void Inspect(Row row)
    {
        if(bagSelected!=null&&tiles.TryGetValue(bagSelected,out var old)&&old!=tiles[row.Key])
            Paint(old,false,EquipmentRarity(old.GetMeta("rarity").AsString()));
        bagSelected=row.Key;Paint(tiles[row.Key],true);Clear(inspector);
        var c=inspector;
        L(c,Filters[row.Kind].ToUpperInvariant()+"   ·   "+EquipmentRarityName(row.Rarity).ToUpperInvariant(),0,0,456,46,18,Brass);
        B(c,favorites.Contains(row.Key)?"★":"☆",483,1,56,48,()=>ToggleFavorite(row.Key),23).TooltipText=$"Favori [{GameControls.FavoriteKey}]";
        Pic(c,Icon(row.Key),0,59,135,138);
        L(c,row.Name+" ×"+row.Quantity,152,55,399,98,35,Ivory,false,true);
        L(c,EquipmentRarityName(row.Rarity)+" · "+row.Effect,152,150,393,67,18,Brass,false,true);
        if(row.Gear is {} d)
        {
            var owners=inventory().Wardrobe().Where(p=>p.Key==row.Key&&p.Owner!=null).Select(p=>Person(p.Owner)).ToArray();
            L(c,SlotName(d.Slot)+"   ·   "+(owners.Length==0?"Dans le sac":"Porté par "+string.Join(", ",owners)),0,235,543,80,21,Ivory,false,true);
            L(c,d.Description??(d.Owner==null?"Compatible avec tous les membres du groupe.":"Réservé à "+Person(d.Owner)+"."),0,314,542,105,21,Mute,false,true);
            L(c,"PEUT ÊTRE ÉQUIPÉ PAR",0,430,542,30,18,Brass);
            EquipmentCompatibilityStrip(c,d,current,0,466,550,70);
            var compare=B(c,"Comparer et équiper  →",0,582,550,64,()=>
            {
                if(!d.Fits(current[selected].Key))selected=Array.FindIndex(current,e=>d.Fits(e.Key));
                offset=shelfScroll?.ScrollVertical??0;equipmentSlot=d.Slot;fromBag=true;Turn(2);
            },27);
            compare.Name="CompareGear";compare.Disabled=!current.Any(e=>d.Fits(e.Key));Paint(compare,false,primary:true);
            if(compare.Disabled)compare.Text="Personnage absent";
            return;
        }
        var item=row.Item!;
        if(!row.Remedy)
        {
            L(c,item.Description,0,230,539,210,22,Ivory,false,true);
            L(c,item.IsUsableInCombat?"Utilisable en combat":"À conserver dans le sac",0,531,546,60,24,Brass,true);
            return;
        }
        var bag=inventory();
        bool group=item.IsGroupHeal;
        L(c,group?"SOIN DE GROUPE":"CHOISIR UN ALLIÉ",0,226,543,45,18,Brass);
        void Consume(string key)
        {
            if(closing||page!=3||bagSelected!=row.Key)return;
            var party=entries().Select(e=>e.Key).ToArray();
            var visuals=party.Where(hero=>group||hero==key).Select(hero=>(Gain:bag.PreviewRecovery(item,hero),
                Button:c.GetNodeOrNull<Button>("Remedy-"+hero))).Where(v=>v.Gain.Useful&&v.Button!=null)
                .Select(v=>(Gain:v.Gain,At:GetGlobalTransform().AffineInverse()*(v.Button!.GetGlobalRect().Position+new Vector2(36,34)))).ToArray();
            var restored=bag.ApplyRemedy(row.Key,key,party);
            if(!restored.Useful)return;
            inventoryChanged();current=entries();Populate(shelfScroll?.ScrollVertical??0);FocusItem();
            foreach(var visual in visuals)AddChild(new FieldRecoveryBurst(visual.At,visual.Gain.Vitality>0,visual.Gain.Mana>0));
        }
        bool useful=false;
        for(int i=0;i<current.Length;i++)
        {
            var e=current[i];var gain=bag.PreviewRecovery(item,e.Key);
            useful|=gain.Useful;
            var b=B(c,"",0,277+i*75,548,68,()=>{if(!group)Consume(e.Key);});
            b.Name="Remedy-"+e.Key;b.Disabled=group||!gain.Useful;
            Pic(b,Portrait(e,"face"),5,3,62,62);
            L(b,e.Name,78,2,298,32,21);
            L(b,$"{e.Vitality}/{e.Stats.MaxVitality} PV    {e.Mana}/{e.Stats.Mana} PM",78,34,298,29,17,Mute);
            string effect=e.Vitality==0?"K.O.":gain.Summary;
            L(b,effect,367,1,175,65,18,gain.Useful?Gain:Mute,true);
        }
        if(group)
        {
            var all=B(c,"Soigner le groupe",0,586,548,59,()=>Consume(current[0].Key),26);
            all.Name="UseGreenStone";all.Disabled=!useful;Paint(all,false,primary:true);
        }
        else L(c,useful?"Sélectionner un allié pour utiliser l’objet.":"Aucun allié ne peut bénéficier de cet objet.",0,587,550,52,19,Mute,true);
    }
}
