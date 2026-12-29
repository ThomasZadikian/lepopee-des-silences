using Godot;

internal static class NoOoluthResidentArt
{
    static readonly string[] Names=["althea","selane","iridia","arthur","illia","moteno","liora","chef"];
    internal static string Name(int id)=>Names[id];
    internal static string WalkPath(string key)=>$"res://assets/noooluth-hotel/residents/{key}-walk.png";
    internal static Sprite2D Sprite(int id)=>Sprite(Names[id]);
    internal static Sprite2D Sprite(string key)
    {
        var path=WalkPath(key);
        var sheet=GD.Load<Texture2D>(path)??throw new InvalidOperationException($"Missing resident charset {key}");
        var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=sheet,Region=new Rect2(0,0,128,128),FilterClip=true}};
        ExplorationCharsets.Configure(sprite);return sprite;
    }
    internal static Texture2D Portrait(int id)=>Portrait(Names[id]);
    internal static Texture2D Portrait(string key)=>GD.Load<Texture2D>($"res://assets/noooluth-hotel/residents/{key}-portrait.webp")??throw new InvalidOperationException($"Missing portrait {key}");
    // The complete set is discovered from the actual story, town, shop and lab rosters.
    // Shared use by hotel, city and lab validates one physical identity, not copies.
    internal static string[] ResidentKeys()=>Names.Concat(NoOoluthTownConversations.All.Select(n=>n.Key))
        .Concat(NoOoluthLabLayout.Residents.Select(n=>n.Key)).Distinct(StringComparer.Ordinal).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
    internal static void VerifyAll()
    {
        var keys=ResidentKeys();var distinct=new HashSet<string>();
        foreach(var key in keys)
        {
            var hash=ExplorationCharsets.VerifyWalkingSheet(key,WalkPath(key));
            if(!distinct.Add(hash))throw new Exception("Deux PNJ utilisent exactement le même dessin : "+key);
            if(Portrait(key).GetSize().X<=1)throw new Exception("Portrait PNJ invalide : "+key);
        }
        GD.Print($"NOOOLUTH_RESIDENT_CHARSETS_OK : {keys.Length} identités, atlas et portraits contrôlés.");
    }
    internal static int Facing(Vector2 d)=>new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi)];
    internal static void Place(Sprite2D sprite,Vector2 foot,Vector2 direction,float travelled=0,bool moving=false)
    {
        ExplorationCharsets.Place(sprite,foot,NoOoluthHotelProps.ActorCell,Facing(direction),ExplorationCharsets.Frame(travelled,moving),direction.X<0);
        sprite.ZIndex=(int)foot.Y+120;sprite.Modulate=new Color(.91f,.83f,.73f);
    }
}
