using Godot;

// Names are the file stems. Cache only the small cutouts actually visited.
internal enum FieldPiece
{
    Bell, Basket, Ring, Horns, Organ, Restored, Bollard, Drift, Scope,
    Pump, Flowing, Hands, Slab, Opened, Pool, Leaf, Imprint, Lantern,
    Fan, Heart, Blade, FanBud, HeartBud, BladeBud, Shed, Snout, Fork,
    Fissure, Gouges, Vents, Pipe, Tread, Wake, Rope, Ruler, Pods,
    Sketch, Palms, Steps, Staff, Moth, Pollen,
    Bridge, Knots, Vein, Float, Glint, Dew,
    Foliage, Print, Reeds, Antler, Alidade, Stake, Ammonite, Tuff, Stump, Stairs
}

internal static class FieldArt
{
    static readonly Dictionary<FieldPiece,Texture2D> loaded=[];
    internal static Texture2D Texture(FieldPiece piece)
    {
        if(loaded.TryGetValue(piece,out var art)&&GodotObject.IsInstanceValid(art))return art;
        var name=piece.ToString().Replace("Bud","-bud").ToLowerInvariant();
        var path=piece==FieldPiece.Foliage?"res://assets/noooluth/props/forest-flowers.webp":$"res://assets/noooluth/fieldwork/{name}.webp";
        return loaded[piece]=GD.Load<Texture2D>(path)
            ??throw new InvalidOperationException($"Illustration manquante : {name}");
    }

    // Centre by default. Upright props pivot at the contact point of their painted base.
    internal static void Paint(CanvasItem c,FieldPiece piece,Vector2 at,float w,float h,
        float pivot=.5f,float angle=0,Color? tint=null)
    {
        var art=Texture(piece);
        var size=art.GetSize();
        size*=Mathf.Min(w/size.X,h/size.Y);
        c.DrawSetTransform(at,angle);
        c.DrawTextureRect(art,new Rect2(-size*new Vector2(.5f,pivot),size),false,tint??Colors.White);
        c.DrawSetTransform(Vector2.Zero);
    }

    internal static void Cord(CanvasItem c,Vector2 start,Vector2 end,float thickness,Color tint)
    {
        var segment=end-start;
        c.DrawSetTransform(start,segment.Angle());
        c.DrawTextureRect(Texture(FieldPiece.Rope),new Rect2(0,-thickness*.5f,segment.Length(),thickness),false,tint);
        c.DrawSetTransform(Vector2.Zero);
    }
}
