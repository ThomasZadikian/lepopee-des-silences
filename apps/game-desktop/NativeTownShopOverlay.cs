using Godot;
using Leds.GameEngine.Domain.Runs;
using Leds.Catalog.Domain.Items;

// Native modal shop, styled with the same painted frame, typography and
// buttons used by the Carnet. All purchase validation lives in inventory.
internal sealed partial class NativeTownShopOverlay : Control
{
    readonly NoOoluthTownShops.Stall stall;
    readonly NativePrologueInventory bag;
    readonly Func<bool> persist;
    readonly Action close;
    readonly IReadOnlySet<string> activeHeroes;
    readonly List<(ForestShopProduct Product,Label Owned,Button Buy)> entries=[];
    Label wallet=null!,notice=null!;
    Rect2 panel;
    public NativeTownShopOverlay(NoOoluthTownShops.Stall stall,NativePrologueInventory bag,Func<bool> persist,Action close,IReadOnlySet<string> activeHeroes)
    {this.stall=stall;this.bag=bag;this.persist=persist;this.close=close;this.activeHeroes=activeHeroes;}
    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Stop;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var span=GetViewportRect().Size;
        var size=new Vector2(Mathf.Min(1170,span.X-80),Mathf.Min(720,span.Y-88));
        panel=new Rect2((span-size)/2,size);
        var box=new VBoxContainer{Position=panel.Position+new Vector2(32,26),Size=panel.Size-new Vector2(64,52)};
        box.AddThemeConstantOverride("separation",10);AddChild(box);
        var header=new HBoxContainer();box.AddChild(header);
        var left=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};header.AddChild(left);
        left.AddChild(LabelFor(stall.Name,40,true,true));left.AddChild(LabelFor(stall.Sign,22));
        var right=new VBoxContainer{Alignment=BoxContainer.AlignmentMode.Center};header.AddChild(right);
        wallet=LabelFor("",25,true);wallet.HorizontalAlignment=HorizontalAlignment.Right;right.AddChild(wallet);
        var exit=ButtonFor("Fermer  ×",145,44);exit.Name="CloseShop";exit.Pressed+=close;right.AddChild(exit);
        var divider=new HSeparator();box.AddChild(divider);
        var cap=new HBoxContainer();box.AddChild(cap);
        var products=LabelFor("Marchandises",20,true);products.SizeFlagsHorizontal=SizeFlags.ExpandFill;cap.AddChild(products);
        var price=LabelFor("Prix en éclats du Palais",18,true);price.HorizontalAlignment=HorizontalAlignment.Right;cap.AddChild(price);
        var scroller=new ScrollContainer{SizeFlagsVertical=SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,FollowFocus=true};box.AddChild(scroller);
        var list=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};list.AddThemeConstantOverride("separation",7);scroller.AddChild(list);
        foreach(var product in NoOoluthShopCatalog.Stock(stall.Shop))
        {
            var row=new HBoxContainer{CustomMinimumSize=new(0,82)};row.AddThemeConstantOverride("separation",13);list.AddChild(row);
            row.AddChild(Icon(product));
            var words=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(words);
            words.AddChild(LabelFor(product.Name,24,true));
            var desc=LabelFor(product.Description,18);desc.AutowrapMode=TextServer.AutowrapMode.WordSmart;words.AddChild(desc);
            if(product.Equipment is {} equipment)words.AddChild(LabelFor(EquipmentDetail(equipment,activeHeroes),16));
            var owned=LabelFor("",17);owned.HorizontalAlignment=HorizontalAlignment.Right;owned.CustomMinimumSize=new(113,0);owned.VerticalAlignment=VerticalAlignment.Center;row.AddChild(owned);
            var buy=ButtonFor($"{product.Price}  ◇   Acheter",205,64);buy.Name="Buy-"+product.Key.Replace('.','-');row.AddChild(buy);
            buy.Pressed+=()=>Purchase(product,buy);entries.Add((product,owned,buy));
        }
        notice=LabelFor("Les achats rejoignent votre inventaire. Vous pourrez équiper les pièces dans le Carnet.",18);notice.AutowrapMode=TextServer.AutowrapMode.WordSmart;notice.CustomMinimumSize=new(0,48);box.AddChild(notice);
        Refresh();exit.GrabFocus();
    }
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero,Size),new Color(.015f,.012f,.026f,.62f));
        Veilles.ArchivePanel(this,panel,new Color(new Color("171527"),.97f),new Color(NativeUi.Gold,.84f));
    }
    internal static string EquipmentDetail(ForestEquipmentDefinition item,IReadOnlySet<string> activeHeroes)
    {
        string slot=item.Slot switch {ForestSlot.MainWeapon=>item.Owner=="mina"?"Arme d’Ourson":"Arme",ForestSlot.Head=>"Tête",ForestSlot.Neck=>"Collier",ForestSlot.Cape=>"Cape",ForestSlot.Wrist=>"Brassards",ForestSlot.Hand=>"Gants",ForestSlot.Legs=>"Jambes",ForestSlot.Feet=>"Pieds",ForestSlot.Ring=>"Anneau (accessoire)",_=>"Bijou"};
        string? owner=item.Owner switch {"porteur"=>"Porteur","mina"=>"Mina","thomas"=>"Satyr","mane"=>"Hizumi",_=>null};
        string availability=owner==null?"Tous les alliés":$"{owner} uniquement{(activeHeroes.Contains(item.Owner!)?"":" (hors du groupe)")}";
        string rarity=item.Rarity=="Common"?"Commun":item.Rarity;
        return $"{slot} · {rarity} · {availability}";
    }
    static Label LabelFor(string value,int font,bool gold=false,bool heading=false)
    {
        var label=new Label{Text=value};label.AddThemeFontSizeOverride("font_size",font);label.AddThemeColorOverride("font_color",gold?NativeUi.Gold:NativeUi.Text);
        if(heading)label.AddThemeFontOverride("font",Veilles.Title);return label;
    }
    static Button ButtonFor(string value,int width,int height)
    {
        var b=new Button{Text=value,CustomMinimumSize=new(width,height)};NativeUi.StyleButton(b);b.AddThemeFontSizeOverride("font_size",20);return b;
    }
    static Control Icon(ForestShopProduct p)
    {
        var icon=new PanelContainer{CustomMinimumSize=new(74,74),MouseFilter=MouseFilterEnum.Ignore};
        var style=new StyleBoxFlat{BgColor=new Color("17141e"),BorderColor=new Color("b8afbb")};style.SetBorderWidthAll(2);style.SetCornerRadiusAll(3);
        style.ContentMarginTop=style.ContentMarginBottom=style.ContentMarginLeft=style.ContentMarginRight=3;icon.AddThemeStyleboxOverride("panel",style);
        var path=p.Equipment!=null?$"res://assets/noooluth-equipment/{p.Key}.png":p.Key==HotelFinds.AppleKey?"res://assets/noooluth-hotel/apple.png":"res://assets/clairiere/medicinale-violette.webp";
        if(ResourceLoader.Exists(path))icon.AddChild(new TextureRect{Texture=GD.Load<Texture2D>(path),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
        return icon;
    }
    internal Button? PurchaseButton(string key)=>entries.FirstOrDefault(e=>e.Product.Key==key).Buy;
    void Refresh()
    {
        wallet.Text=$"Éclats du Palais : {bag.PalaceShards}";
        foreach(var (product,owned,buy) in entries){owned.Text=$"Possédé : {bag.OwnedCount(product.Key)}";buy.Disabled=bag.PalaceShards<product.Price;buy.TooltipText=buy.Disabled?"Pas assez d’éclats du Palais.":$"Acheter {product.Name} pour {product.Price} éclats.";}
    }
    void Purchase(ForestShopProduct item,Button buy)
    {
        if(!Visible)return;
        if(bag.TryPurchase(stall.Shop,item.Key,1,out var reason,persist)) {notice.Text=$"{item.Name} obtenu !";}
        else notice.Text=reason;
        Refresh();
        if(!buy.Disabled)buy.GrabFocus();else (FindChild("CloseShop",true,false) as Button)?.GrabFocus();
    }
    public override void _Input(InputEvent e)
    {
        if(!Visible)return;
        if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape}){close();GetViewport().SetInputAsHandled();}
    }
}
