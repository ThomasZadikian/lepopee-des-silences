using Godot;

internal static class NoOoluthResidentArt
{
    static readonly string[] Names=["althea","selane","iridia","arthur","illia","moteno","liora","chef"];
    internal static string Name(int id)=>Names[id];
    internal static Sprite2D Sprite(int id)=>Sprite(Names[id]);
    internal static Sprite2D Sprite(string key)
    {
        var path=$"res://assets/noooluth-hotel/residents/{key}-walk.png";
        var sheet=GD.Load<Texture2D>(path)??throw new InvalidOperationException($"Missing resident charset {key}");
        var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=sheet,Region=new Rect2(0,0,128,128),FilterClip=true}};
        ExplorationCharsets.Configure(sprite);return sprite;
    }
    internal static Texture2D Portrait(int id)=>Portrait(Names[id]);
    internal static Texture2D Portrait(string key)=>GD.Load<Texture2D>($"res://assets/noooluth-hotel/residents/{key}-portrait.webp")??throw new InvalidOperationException($"Missing portrait {key}");
    internal static int Facing(Vector2 d)=>new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi)];
    internal static void Place(Sprite2D sprite,Vector2 foot,Vector2 direction,float travelled=0,bool moving=false)
    {
        ExplorationCharsets.Place(sprite,foot,NoOoluthHotelProps.ActorCell,Facing(direction),ExplorationCharsets.Frame(travelled,moving),direction.X<0);
        sprite.ZIndex=(int)foot.Y+120;sprite.Modulate=new Color(.91f,.83f,.73f);
    }
}
