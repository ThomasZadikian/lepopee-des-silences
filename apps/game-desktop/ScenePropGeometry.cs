using Godot;
using System.Text.Json;

/// <summary>Reusable ground-space geometry, independent of painted sprite height,
/// camera and parallax. Profiles are normalized relative to the sprite's bottom
/// centre; a placement can override the geometry for a bespoke composite.
/// Terrain describes only the ground; moving a prop moves its obstruction.</summary>
internal sealed class ScenePropGeometry
{
    internal sealed record Placement(string Id, Vector2 At,Vector2 Size, bool Flip, long Depth, float Foot, Shape? Collision);
    internal sealed class Shape
    {
        internal readonly Vector2[] Points;
        internal readonly Rect2 Bounds;
        internal readonly float Margin;
        internal Shape(Vector2[] points,float margin)
        {
            if(points.Length<2||points.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y))||margin<0)
                throw new InvalidDataException("Empreinte de décor invalide.");
            Points=points;Margin=margin;
            var lo=new Vector2(points.Min(p=>p.X),points.Min(p=>p.Y));
            var hi=new Vector2(points.Max(p=>p.X),points.Max(p=>p.Y));
            Bounds=new Rect2(lo,hi-lo).Grow(margin);
        }
        internal bool Blocks(Vector2 point)
        {
            if(!Bounds.HasPoint(point))return false;
            if(Points.Length>=3&&Geometry2D.IsPointInPolygon(point,Points))return true;
            if(Margin<=0)return false;
            int edges=Points.Length==2?1:Points.Length;
            for(int i=0;i<edges;i++)
                if(Geometry2D.GetClosestPointToSegment(point,Points[i],Points[(i+1)%Points.Length]).DistanceSquaredTo(point)<=Margin*Margin)
                    return true;
            return false;
        }
    }
    readonly Dictionary<string,Placement> placements=new(StringComparer.Ordinal);
    readonly Shape[] solids;
    readonly Vector2[][] ground;
    internal IReadOnlyDictionary<string,Placement> Placements=>placements;
    static Vector2 P(JsonElement p)=>new(p[0].GetSingle(),p[1].GetSingle());
    static Vector2[] Poly(JsonElement p)=>p.EnumerateArray().Select(P).ToArray();
    static float F(JsonElement p,string key,float fallback=0)=>p.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number?v.GetSingle():fallback;
    static string S(JsonElement p,string key,string fallback="")=>p.TryGetProperty(key,out var v)?v.GetString()??fallback:fallback;
    static bool B(JsonElement p,string key)=>p.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.True;
    internal static long DepthAt(float y)=>(long)Math.Round(y*10);
    internal ScenePropGeometry(JsonElement map,JsonElement catalog)
    {
        ground=map.GetProperty("ground").EnumerateArray().Select(Poly).ToArray();
        if(ground.Length==0||ground.Any(p=>p.Length<3))throw new InvalidDataException("Sol du décor invalide.");
        foreach(var p in map.GetProperty("pieces").EnumerateArray())
        {
            string id=S(p,"id"),art=S(p,"art");
            var at=new Vector2(F(p,"x"),F(p,"y"));var size=new Vector2(F(p,"w"),F(p,"h"));bool flip=B(p,"flip");
            if(!MapContentContract.PositiveSize(size))throw new InvalidDataException("Dimension de décor invalide : "+id);
            bool hasProfile=catalog.TryGetProperty(art,out var profile);
            bool custom=p.TryGetProperty("geometry",out var ov);
            JsonElement spec=custom?ov:profile;
            Shape? shape=null;
            if((custom||hasProfile)&&!B(p,"attached")&&spec.TryGetProperty("points",out var points))
            {
                var painted=Poly(points).Select(v=>at+new Vector2(v.X*size.X*(flip?-1:1),v.Y*size.Y)).ToArray();
                shape=new Shape(painted,F(spec,"margin",5));
            }
            else if(!B(p,"attached")&&p.TryGetProperty("footprint",out var legacy))
            {
                // Older custom composite anchors stay valid; all new reusable
                // objects should use the normalized profile or placement override.
                Vector2[] pts;
                if(legacy.TryGetProperty("ellipse",out var e))
                {
                    var center=new Vector2(e[0].GetSingle()*(flip?-1:1),e[1].GetSingle());
                    var radius=new Vector2(e[2].GetSingle(),e[3].GetSingle());
                    pts=Enumerable.Range(0,20).Select(i=>at+center+new Vector2(Mathf.Cos(i*Mathf.Tau/20),Mathf.Sin(i*Mathf.Tau/20))*radius).ToArray();
                }
                else
                {
                    var a=legacy.GetProperty("polygon").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                    pts=Enumerable.Range(0,a.Length/2).Select(i=>at+new Vector2(a[i*2]*(flip?-1:1),a[i*2+1])).ToArray();
                }
                shape=new Shape(pts,0);
            }
            string depth=custom?S(spec,"depth",hasProfile?S(profile,"depth","ground"):"ground"):hasProfile?S(profile,"depth","ground"):"authored";
            if(B(p,"attached"))depth="authored";
            float foot=depth=="ground"?shape?.Points.Max(v=>v.Y)??at.Y:F(p,"foot",at.Y);
            long key=depth switch{"ground"=>DepthAt(foot),"back"=>-10,_=>p.GetProperty("key").GetInt64()};
            if(!placements.TryAdd(id,new(id,at,size,flip,key,foot,shape)))throw new InvalidDataException("Décor dupliqué : "+id);
        }
        // Closed fabric structures are one physical object with several
        // painted slices. Do not let their component sort orders cut a hero.
        foreach(var p in map.GetProperty("pieces").EnumerateArray())
        {
            string id=S(p,"id");
            if(!p.TryGetProperty("depthParent",out var parent))continue;
            var anchor=placements[parent.GetString()!];
            placements[id]=placements[id] with{Depth=anchor.Depth,Foot=anchor.Foot};
        }
        solids=placements.Values.Select(p=>p.Collision).OfType<Shape>().ToArray();
    }
    internal static ScenePropGeometry Read(JsonElement map)
    {
        using var catalog=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/prop-geometry.json"));
        return new(map,catalog.RootElement);
    }
    internal bool IsGround(Vector2 foot)
    {
        foreach(var polygon in ground)if(Geometry2D.IsPointInPolygon(foot,polygon))return true;
        return false;
    }
    internal bool Can(Vector2 foot)
    {
        if(!IsGround(foot))return false;
        foreach(var shape in solids)if(shape.Blocks(foot))return false;
        return true;
    }
    // Talk to someone sitting ON a named furnishing, without allowing the
    // player to walk through it or talk through other unrelated furniture.
    internal bool CanContact(Vector2 foot,string seat)
    {
        if(!IsGround(foot))return false;
        var excluded=placements[seat].Collision;
        return solids.All(shape=>shape==excluded||!shape.Blocks(foot));
    }
    internal CampGrid Grid(JsonElement map)
    {
        var g=map.GetProperty("grid");int cols=g.GetProperty("col").GetInt32(),rows=g.GetProperty("row").GetInt32(),unit=g.GetProperty("unit").GetInt32();
        var mask=new bool[cols*rows];
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)mask[y*cols+x]=Can(new(x*unit,y*unit));
        return new(cols,rows,unit,mask,Can);
    }
}
