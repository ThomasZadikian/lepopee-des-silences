using Godot;
using Leds.GameEngine.Domain.Runs;
using Leds.Catalog.Domain.Items;
using static ExpeditionUi;

internal sealed partial class NativeTownShopOverlay : Control
{
    readonly NoOoluthTownShops.Stall stall;
    readonly NativePrologueInventory bag;
    readonly Func<bool> persist;
    readonly Action close;
    readonly ExplorerNotebook.Entry[] party;
    readonly Dictionary<ForestShopProduct,(Button Button,Label Owned)> stock=[];
    Label wallet=null!,notice=null!,amount=null!,balance=null!;
    Control detail=null!,comparison=null!;
    Button buy=null!,minus=null!,plus=null!;
    ForestShopProduct product=null!;
    int quantity;
    string? recipient;
    public NativeTownShopOverlay(NoOoluthTownShops.Stall stall,NativePrologueInventory bag,Func<bool> persist,Action close,ExplorerNotebook.Entry[] party)
    {
        this.stall=stall;this.bag=bag;this.persist=persist;this.close=close;this.party=party;
    }
    public override void _Ready()
    {
        ZIndex=100;MouseFilter=MouseFilterEnum.Stop;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Indigo(this);
        L(this,stall.Name,80,28,578,76,47,Brass);
        L(this,stall.Sign,644,40,377,59,25,Mute);
        wallet=L(this,"",1007,41,390,56,22,Brass,true);
        B(this,"Fermer  ×",1450,39,145,54,close).Name="CloseShop";
        L(this,"MARCHANDISES",84,146,354,39,18,Brass);
        L(this,"Possédé",525,146,119,39,18,Mute,true);
        L(this,"Prix unitaire",666,146,163,39,18,Mute,true);
        var (_,grid)=Grid(this,1,80,199,787,640);
        foreach(var p in NoOoluthShopCatalog.Stock(stall.Shop))
        {
            var b=B(grid,"",0,0,752,88,()=>{if(product!=p)Select(p);});
            b.TooltipText=p.Name+" · "+p.Description;
            b.FocusEntered+=()=>{if(product!=p)Select(p);};
            Pic(b,Icon(p.Key),10,6,75,75);
            L(b,p.Name,103,7,345,42,26);
            L(b,p.Description,103,47,360,32,17,Mute);
            var owned=L(b,"",445,13,119,59,21,Ivory,true);
            L(b,p.Price+" éclats",586,13,163,59,20,Brass,true);
            stock.Add(p,(b,owned));
        }
        Panel(this,887,148,709,698);
        detail=Region(this,921,176,638,448);
        minus=B(this,"−",921,646,53,51,()=>Adjust(-1),23);
        plus=B(this,"+",1050,646,53,51,()=>Adjust(1),23);
        plus.Name="IncreaseQuantity";minus.Name="DecreaseQuantity";
        amount=L(this,"",978,646,70,51,23,Ivory,true);
        balance=L(this,"",1112,646,446,51,21,Brass,true);
        buy=B(this,"",922,714,635,65,Purchase,29);
        Paint(buy,false,primary:true);
        notice=L(this,"",918,780,643,58,18,Mute,true,true);
        L(this,"Les achats rejoignent le sac. Votre équipement reste en place.",82,879,1040,45,19,Mute);
        L(this,"Échap    Quitter la boutique",1240,880,370,44,19,Brass,true);
        stock.First().Value.Button.GrabFocus();
        if(product==null)Select(stock.First().Key);
    }
    void Select(ForestShopProduct p)
    {
        product=p;quantity=1;Clear(detail);
        foreach(var (entry,row) in stock)Paint(row.Button,entry==p);
        Pic(detail,Icon(p.Key),0,0,128,128);
        L(detail,p.Name,151,1,482,58,37);
        L(detail,p.Description,151,58,473,63,21,Brass,false,true);
        if(p.Equipment is {} d)
        {
            L(detail,EquipmentDetail(d,party.Select(e=>e.Key).ToHashSet()),0,134,637,42,19,Mute);
            var candidates=party.Where(e=>d.Fits(e.Key)).ToArray();
            comparison=Region(detail,0,254,635,191);
            var heroes=new Dictionary<ExplorerNotebook.Entry,Button>();
            void For(ExplorerNotebook.Entry hero)
            {
                recipient=hero.Key;
                foreach(var (e,b) in heroes)Paint(b,hero==e);
                Clear(comparison);
                var fit=bag.CompareGear(hero.Key,d.Slot,d);
                L(comparison,"Actuellement · "+(fit.Replaces??"Emplacement libre"),0,0,630,35,19,Mute);
                Compare(comparison,fit,hero.Name,0,42,628);
            }
            foreach(var e in candidates)
            {
                var b=B(detail,e.Name.Split(' ')[0],heroes.Count*158,182,151,58,()=>For(e),18);
                b.Icon=GD.Load<Texture2D>($"res://assets/notebook/{e.Key}-face.webp");
                b.ExpandIcon=true;b.AddThemeConstantOverride("icon_max_width",41);b.TooltipText=e.Name;
                heroes.Add(e,b);
            }
            if(candidates.Length>0)For(candidates.FirstOrDefault(e=>e.Key==recipient)??candidates[0]);
            else L(comparison,"Cet équipement restera dans le sac en attendant le retour de son propriétaire.",0,0,620,113,22,Mute,false,true);
        }
        else
        {
            var item=NoOoluthShopCatalog.SupplyDefinition(p.Key);
            L(detail,"SOIN POSSIBLE APRÈS ACHAT",0,154,600,42,18,Brass);
            int i=0;
            foreach(var e in party)
            {
                var r=bag.PreviewRecovery(item,e.Key);int y=205+58*i++;
                Pic(detail,GD.Load<Texture2D>($"res://assets/notebook/{e.Key}-face.webp"),0,y,52,52);
                L(detail,e.Name,67,y,320,52,22);
                L(detail,e.Vitality==0?"K.O.":r.Summary,394,y,234,52,20,r.Useful?Gain:Mute,true);
            }
        }
        Refresh();
    }
    void Adjust(int change)
    {
        if(bag.CanPurchase(stall.Shop,product.Key,quantity+change,out _)||change<0&&quantity>1)quantity+=change;
        Refresh();
    }
    void Refresh(string? message=null)
    {
        wallet.Text=$"{bag.PalaceShards} éclats du Palais";
        foreach(var (p,row) in stock)row.Owned.Text="×"+bag.OwnedCount(p.Key);
        amount.Text=quantity.ToString();minus.Disabled=quantity==1;
        plus.Disabled=!bag.CanPurchase(stall.Shop,product.Key,quantity+1,out _);
        int cost=product.Price*quantity;
        balance.Text=cost>bag.PalaceShards?$"Il manque {cost-bag.PalaceShards} éclat(s)":$"Solde après achat   ·   {bag.PalaceShards-cost} éclats";
        buy.Name="Buy-"+product.Key.Replace('.','-');
        buy.Text=$"Acheter   ·   {cost} éclats";
        buy.Disabled=!bag.CanPurchase(stall.Shop,product.Key,quantity,out var reason);
        notice.Text=message??reason;
    }
    internal Button? PurchaseButton(string key)=>product.Key==key?buy:null;
    void Purchase()
    {
        if(!Visible||buy.Disabled)return;
        var ok=bag.TryPurchase(stall.Shop,product.Key,quantity,out var reason,persist);
        string text=ok?$"{product.Name} ×{quantity} ajouté au sac.":reason;
        if(ok)quantity=1;
        Refresh(text);
        if(buy.Disabled)stock[product].Button.GrabFocus();
    }
    internal static string EquipmentDetail(ForestEquipmentDefinition item,IReadOnlySet<string> activeHeroes)
    {
        string slot=item.Slot switch
        {
            ForestSlot.MainWeapon when item.Owner=="mina"=>"Arme d’Ourson",
            ForestSlot.Ring=>"Anneau (accessoire)",
            _=>SlotName(item.Slot)
        };
        string? owner=item.Owner switch {"porteur"=>"Porteur","mina"=>"Mina","thomas"=>"Satyr","mane"=>"Hizumi",_=>null};
        string availability=owner==null?"Tous les alliés":$"{owner} uniquement{(activeHeroes.Contains(item.Owner!)?"":" (hors du groupe)")}";
        string rarity=item.Rarity=="Common"?"Commun":item.Rarity;
        return $"{slot} · {rarity} · {availability}";
    }
    public override void _Input(InputEvent e)
    {
        if(!Visible)return;
        if(e is InputEventKey{Pressed:true,Echo:false}&&e.IsActionPressed(GameControls.Cancel)){close();GetViewport().SetInputAsHandled();}
    }
}
