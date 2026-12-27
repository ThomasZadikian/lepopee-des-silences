using Godot;
using Leds.Catalog.Domain.Items;

// Four permanent, specialised shops; the stall is a real two-plane prop,
// never a sticker baked into a climate plate. Coordinates are world feet.
internal static class NoOoluthTownShops
{
    internal sealed record Stall(string Key,string Name,string Sign,ForestShop Shop,Vector2 Foot,string Asset)
    {
        internal Rect2 BackLeft=>new(Foot+new Vector2(-79,-29),new(19,37));
        internal Rect2 BackRight=>new(Foot+new Vector2(60,-29),new(19,37));
        internal Rect2 FrontCollision=>new(Foot+new Vector2(-70,9),new(140,17));
        internal Rect2 Hit=>new(Foot-new Vector2(88,156),new(176,190));
        internal bool Blocks(Vector2 p)=>BackLeft.HasPoint(p)||BackRight.HasPoint(p)||FrontCollision.HasPoint(p);
        internal NoOoluthCartography.EventMarker Marker()=>new("shop-"+Key,Name,Foot,true,"city");
    }
    // The four booths surround the fountain diagonally in the lower square,
    // leaving the north/south aisle and circulation on both banks open.
    internal static readonly Vector2[] MarketLoop=[new(9200,9510),new(9620,9740),new(9200,10010),new(8825,9740)];
    internal static readonly Stall[] All=[
        new("vera","Épicerie de Véra","Vivres et remèdes",ForestShop.Consumables,new(8700,9685),"supplies"),
        new("amani","Atelier d’Amani","Armures et vêtements",ForestShop.Armor,new(9910,9770),"armor"),
        new("jorvan","Forge de Jorvan","Armes et instruments",ForestShop.Weapons,new(8750,9975),"weapons"),
        new("odran","Comptoir d’Odran","Accessoires et bijoux",ForestShop.Accessories,new(9670,9975),"accessories")
    ];
    internal static Stall? For(string? key)=>All.FirstOrDefault(x=>x.Key==key);
    internal static bool Blocks(Vector2 p){foreach(var s in All)if(s.Blocks(p))return true;return false;}
}

public partial class NoOoluth
{
    readonly List<(Sprite2D Sprite,Vector2 Foot)> townShopSprites=[];
    NativeTownShopOverlay? townShop;
    bool ShopOpen=>townShop?.Visible==true;
    void MountTownShops()
    {
        foreach(var stall in NoOoluthTownShops.All)
        {
            // Same canvas for both planes. The counter sorts at its own
            // contact line, so the merchant appears behind it but a customer
            // walking in front correctly occludes the counter.
            foreach(var (suffix,depth) in new[]{("back",-12f),("front",14f)})
            {
                var path=$"res://assets/noooluth-shops/{stall.Asset}-{suffix}.png";
                var tex=GD.Load<Texture2D>(path)??throw new InvalidOperationException("Échoppe sans couche : "+path);
                // Counter height is scaled to the current 104-unit charset: the
                // painted furniture must not reach the merchant’s shoulders.
                float heightScale=suffix=="front"?.78f:1f;
                var sprite=new Sprite2D { Name=$"Shop-{stall.Key}-{suffix}",Texture=tex,Centered=false,
                    Position=stall.Foot+new Vector2(-88,14-170*heightScale),Scale=new(176f/tex.GetWidth(),176f*heightScale/tex.GetHeight()),
                    TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
                sprite.ZIndex=NoOoluthScenery.ActorDepth(new(stall.Foot+new Vector2(0,depth),NoOoluthTerrain.Ground));
                scenery.AddActor(sprite);townShopSprites.Add((sprite,stall.Foot));
            }
        }
    }
    void RemoveTownShops()
    {
        foreach(var (sprite,_) in townShopSprites){sprite.GetParent()?.RemoveChild(sprite);sprite.QueueFree();}
        townShopSprites.Clear();
        CloseTownShop();
    }
    void LightTownShops()
    {
        foreach(var (sprite,foot) in townShopSprites)sprite.Modulate=scenery.Tint(foot);
    }
    void OpenTownShop(NoOoluthTownShops.Stall stall)
    {
        if(!TownActive||ShopOpen)return;
        StopMovement();StopTownExchange();arts.CancelContext();if(veil.Active)veil.Toggle();
        townShop=new NativeTownShopOverlay(stall,inventory,TryCheckpoint,CloseTownShop,Party().Select(p=>p.Key).ToHashSet(StringComparer.Ordinal));
        hud.AddChild(townShop);cartography.HideForCinematic(true);hud.QueueRedraw();
    }
    void CloseTownShop()
    {
        if(townShop==null)return;
        townShop.Hide();townShop.QueueFree();townShop=null;hud?.QueueRedraw();
    }
}
