using Godot;

// Every movable object has its own transparent painted texture, ground anchor,
// physical footprint and depth relation. Its painted silhouette is not a collider.
internal static class NoOoluthHotelProps
{
    internal const float ActorCell=104;
    internal sealed record Prop(int Floor,string Asset,Vector2 Foot,float Height,float Width,float Depth,int Layer)
    {
        internal Rect2 Footprint=>new(Foot-new Vector2(Width/2,Depth),new Vector2(Width,Depth));
    }
    static Prop P(int floor,string asset,float x,float y,float height,float width,float depth,int layer=9)=>new(floor,asset,new(x,y),height,width,depth,layer);
    internal static readonly Prop[] All=[
        P(0,"counter",438,314,58,150,25,11),
        P(0,"sofa",350,488,62,78,24),P(0,"armchair",254,613,55,33,22),P(0,"tea-table",350,570,35,28,21),
        P(0,"armchair",445,591,55,33,22),P(0,"bench",825,305,32,69,18),P(0,"chest",1022,305,35,40,18),
        P(0,"vase",715,303,29,25,18),P(0,"plant",950,303,64,26,17),P(0,"plant",574,742,68,28,20),P(0,"plant",1050,742,68,28,20),
        P(0,"dining-table",1195,482,70,72,30,10),P(0,"dining-table",1214,620,70,72,30,10),
        P(0,"stool",1141,475,29,20,16),P(0,"stool",1257,475,29,20,16),P(0,"stool",1156,613,29,20,16),P(0,"stool",1276,613,29,20,16),
        P(0,"barrel",1332,404,42,27,19),P(0,"bench",1112,305,32,69,18),
        P(1,"bed-n-red",312,321,103,63,69),P(1,"bed-n-blue",1005,321,103,63,69),
        P(1,"bed-s-green",244,747,103,63,69),P(1,"bed-s-red",664,747,103,63,69),
        P(1,"bed-s-red",1050,747,103,63,69),P(1,"bed-s-blue",1230,747,103,63,69),P(1,"bed-s-green",1415,747,103,63,69),
        P(1,"lamp",362,308,49,20,14),P(1,"lamp",1060,311,49,20,14),P(1,"lamp",321,734,49,20,14),P(1,"lamp",742,734,49,20,14),
        P(1,"lamp",1125,734,49,20,14),P(1,"lamp",1305,734,49,20,14),P(1,"chest",1520,742,35,38,18)
    ];
    internal static bool Blocks(int floor,Vector2 p)=>All.Any(o=>o.Floor==floor&&o.Footprint.Grow(7).HasPoint(p));
    internal static Sprite2D Build(Prop p)
    {
        var tex=GD.Load<Texture2D>($"res://assets/noooluth-hotel/rework/{p.Asset}.png")??throw new InvalidOperationException($"Missing hotel prop {p.Asset}");
        var scale=p.Height/tex.GetHeight();
        return new Sprite2D{Name=p.Asset,Texture=tex,Centered=false,Scale=Vector2.One*scale,Position=p.Foot-new Vector2(tex.GetWidth()*scale/2,p.Height),ZIndex=(int)p.Foot.Y+120,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,Modulate=new Color(.92f,.85f,.77f)};
    }
}
