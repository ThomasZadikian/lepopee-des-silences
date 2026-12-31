using Godot;
using System.Text.Json;

/// <summary>Stable world coordinates, authored silhouettes and independent altitude lanes.
/// The painting never determines the collision mask; both share the same source coordinates.
/// Only the sectors intersecting a padded camera viewport are instantiated.</summary>
internal sealed class NoOoluthTerrain
{
    internal const string Manifest="res://assets/noooluth/world.json";
    internal const string Ground="ground", Upper="upper";
    internal static readonly string[] LayerNames=["Lointains","CanopéeLointaine","SolPeint","Liaisons","Eau","DétailsSol","SousBois","RochesRacines","Ombres","FloreBasse","OcclusionTroncs","Porteur","FloreHaute","PremierPlan","Lumières","Particules"];
    internal sealed record Cut(int Layer,Vector2[] Poly,Vector2 Anchor,string Height,bool Deck);
    internal sealed record Prop(int Layer,string Texture,Vector2 Foot,Vector2 Size,float BlockingRadius,string Height,bool Breeze,Vector2? DepthAnchor=null)
    {
        internal Vector2 Contact=>DepthAnchor??Foot;
    }
    internal sealed record Route(string Id,Vector2[] Points,NoOoluthCartography.Access State=NoOoluthCartography.Access.Open);
    internal sealed record Discovery(string Id,string Name,Vector2 At,string Height,string Climate,string Kind,float Radius,string? Note=null);
    internal sealed record Connection(string From,string To,Vector2 Start,Vector2 End);
    internal sealed class Sector
    {
        internal readonly string Id,RegionId,Name,Plate,ClimateKey;
        internal readonly Vector2 Origin,Size;
        internal readonly Vector2[][] Walkable,Obstacles,Water,VisualWater,UpperWalkable,UpperObstacles,Ramps;
        // Avoid allocating closures and marshalling every distant polygon on
        // every A* sample. Exact polygon testing remains authoritative at the boundary.
        readonly record struct Area(Rect2 Bounds,Vector2[] Poly);
        readonly Area[] floors,walls,upperFloors,upperWalls,ramps;
        readonly Prop[] solids;
        static Area[] Index(Vector2[][] polygons)=>polygons.Select(p=>new Area(PolyBounds(p),p)).ToArray();
        static bool Contains(Area[] areas,Vector2 q)
        {
            foreach(var a in areas)if(a.Bounds.HasPoint(q)&&In(q,a.Poly))return true;
            return false;
        }
        internal readonly Cut[] Cuts;
        internal readonly Prop[] Props;
        internal readonly Vector2? Belvedere,AtlasUv;
        internal readonly string? Panorama;
        internal readonly string BelvedereHeight;
        internal readonly int Order;
        internal readonly bool Decorative,BakedClimate,Technical,TechnicalOverlay;
        internal readonly Discovery[] Discoveries;
        internal Rect2 Bounds=>new(Origin,Size);
        internal Vector2 Center=>Origin+Size*.5f;
        internal Sector(JsonElement e,int n)
        {
            Order=n;Technical=e.TryGetProperty("technical",out var tech)&&tech.ValueKind==JsonValueKind.True;TechnicalOverlay=e.TryGetProperty("overlay",out var over)&&over.ValueKind==JsonValueKind.True;Decorative=e.TryGetProperty("decorative",out var deco)&&deco.GetBoolean();BakedClimate=e.TryGetProperty("bakedClimate",out var baked)&&baked.GetBoolean();Id=RequiredString(e,"id");RegionId=String(e,"regionId")??String(e,"region")??(Id switch{"northpass"=>"crags","rednorth"=>"red",_=>Id});Name=String(e,"name")??Id;
            ClimateKey=String(e,"climateKey")??"calm";Plate=RequiredString(e,"plate");Origin=Point(e.GetProperty("origin"));Size=Point(e.GetProperty("size"));
            MapContentContract.RequireExtent(Size,Id);
            Walkable=Polygons(e,"walkable");Obstacles=Polygons(e,"obstacles");Water=Polygons(e,"water");VisualWater=[..Water,..Polygons(e,"visualWater")];Ramps=Polygons(e,"ramps");
            UpperWalkable=Polygons(e,"upper");UpperObstacles=Polygons(e,"upperObstacles");
            if(e.TryGetProperty("levels",out var levels))
                foreach(var level in levels.EnumerateArray())
                {
                    if(!level.TryGetProperty("id",out var lid))continue;
                    bool upper=lid.ValueKind==JsonValueKind.String?lid.GetString()==Upper:lid.ValueKind==JsonValueKind.Number&&lid.GetInt32()==1;
                    if(upper){UpperWalkable=Polygons(level,"walkable");UpperObstacles=Polygons(level,"obstacles");}
                }
            Cuts=e.TryGetProperty("cuts",out var cuts)?cuts.EnumerateArray().Select(c=>new Cut(c.GetProperty("layer").GetInt32(),Polygon(c.GetProperty("poly")),Point(c.GetProperty("anchor")),Height(c),c.TryGetProperty("deck",out var deck)&&deck.GetBoolean())).ToArray():[];
            Props=e.TryGetProperty("props",out var props)?props.EnumerateArray().Select(p=>new Prop(p.GetProperty("layer").GetInt32(),RequiredString(p,"texture"),Point(p.GetProperty("foot")),Point(p.GetProperty("size")),p.TryGetProperty("blockingRadius",out var radius)?Mathf.Max(0,radius.GetSingle()):0,Height(p),p.TryGetProperty("breeze",out var wind)?wind.GetBoolean():p.GetProperty("layer").GetInt32() is 6 or 9 or 12,p.TryGetProperty("depthAnchor",out var anchor)?Point(anchor):null)).ToArray():[];
            // The old generic market props were unstaffed decorations. The four
            // authored two-plane shops replace them in every climate. Remove
            // their matching authored rectangle too, but never other obstacles.
            if(RegionId=="city")
            {
                var legacy=Props.Where(p=>p.Texture.EndsWith("/city-stall.webp",StringComparison.Ordinal)).ToArray();
                Props=Props.Where(p=>!legacy.Contains(p)).ToArray();
                Obstacles=Obstacles.Where(poly=>!legacy.Any(p=>
                {
                    var bounds=PolyBounds(poly).Grow(-1f); // Remove the spatial index padding.
                    return Mathf.Abs(bounds.Size.X-98)<.15f&&Mathf.Abs(bounds.Size.Y-34)<.15f&&bounds.GetCenter().DistanceTo(p.Foot-new Vector2(0,15))<.2f;
                })).ToArray();
            }
            // Painted water can also be a shallow ford. Only explicit flood
            // masks close the ground floor. The raised deck stays independent.
            if(e.TryGetProperty("waterBlocksGround",out var flood)&&flood.GetBoolean())
                Obstacles=[..Obstacles,..Water];
            floors=Index(Walkable);walls=Index(Obstacles);ramps=Index(Ramps);
            upperFloors=Index(UpperWalkable);upperWalls=Index(UpperObstacles);
            solids=Props.Where(p=>p.BlockingRadius>0).ToArray();
            stride=Mathf.CeilToInt(Size.X/Pitch);
            ground=Decorative?[]:new Support[checked(stride*Mathf.CeilToInt(Size.Y/Pitch))];
            if(!Decorative)
            {
                foreach(var polygon in Walkable.Concat(Obstacles))
                    for(int i=0;i<polygon.Length;i++)ExcludeBoundary(polygon[i],polygon[(i+1)%polygon.Length]);
                foreach(var prop in solids)
                    ExcludeBoundary(prop.Contact-Vector2.One*prop.BlockingRadius,prop.Contact+Vector2.One*prop.BlockingRadius);
            }
            if(Cuts.Any(c=>c.Deck&&c.Height!=Upper))throw new InvalidDataException("Tablier sans hauteur : "+Id);
            if(Cuts.Any(c=>!MapContentContract.ValidLayer(c.Layer,LayerNames.Length))||Props.Any(p=>!MapContentContract.ValidLayer(p.Layer,LayerNames.Length)||!MapContentContract.PositiveSize(p.Size)))throw new InvalidDataException("Calque ou taille invalide : "+Id);
            Belvedere=e.TryGetProperty("belvedere",out var b)&&b.ValueKind==JsonValueKind.Array?Point(b):null;
            string? forced=String(e,"belvedereHeight");
            BelvedereHeight=forced==Upper||forced==Ground?forced:
                Belvedere is {} look&&UpperWalkable.Any(p=>In(look,p))&&!Walkable.Any(p=>In(look,p))?Upper:Ground;
            AtlasUv=e.TryGetProperty("atlasUv",out var uv)&&uv.ValueKind==JsonValueKind.Array?Point(uv):null;
            Panorama=String(e,"panorama");
            Discoveries=e.TryGetProperty("discoveries",out var discoveries)?discoveries.EnumerateArray().Select(c=>new Discovery(
                RequiredString(c,"id"),RequiredString(c,"name"),Origin+Point(c.GetProperty("at")),Height(c),
                RequiredString(c,"climate"),String(c,"kind")??"terrain",c.TryGetProperty("radius",out var radius)?Mathf.Clamp(radius.GetSingle(),20,200):90,String(c,"note"))).ToArray():[];

        }
        // A cell containing no polygon edge has constant support. Only memoize
        // such interiors, never infer walkability from the centre of a shore.
        const int Pitch=32;
        enum Support:byte { Unknown,Boundary,Land,Void }
        readonly Support[] ground;
        readonly int stride;
        void ExcludeBoundary(Vector2 a,Vector2 b)
        {
            var min=(a.Min(b)-Vector2.One)/Pitch;
            var max=(a.Max(b)+Vector2.One)/Pitch;
            for(int y=Math.Max(0,(int)min.Y);y<=Math.Min(ground.Length/stride-1,(int)max.Y);y++)
                for(int x=Math.Max(0,(int)min.X);x<=Math.Min(stride-1,(int)max.X);x++)
                    ground[y*stride+x]=Support.Boundary;
        }
        internal bool Can(Vector2 p,string level)
        {
            if(Decorative)return false;
            Vector2 q=p-Origin;
            if(level!=Ground||q.X<0||q.Y<0||q.X>=Size.X||q.Y>=Size.Y)return Exact(p,level);
            ref var cell=ref ground[(int)q.Y/Pitch*stride+(int)q.X/Pitch];
            if(cell==Support.Boundary)return Exact(p,level);
            if(cell==Support.Unknown)cell=Exact(p,level)?Support.Land:Support.Void;
            return cell==Support.Land;
        }
        internal bool Exact(Vector2 p,string level)=>!Decorative&&
            Contains(level==Upper?upperFloors:floors,p-Origin)&&!Obstructs(p,level);
        internal bool OnRamp(Vector2 world)=>Contains(ramps,world-Origin);
        internal bool ContainsWater(Vector2 world)=>Water.Any(p=>In(world-Origin,p));
        internal bool Obstructs(Vector2 world,string level)
        {
            Vector2 q=world-Origin;
            if(Contains(level==Upper?upperWalls:walls,q))return true;
            foreach(var prop in solids)
                if(prop.Height==level&&q.DistanceSquaredTo(prop.Contact)<prop.BlockingRadius*prop.BlockingRadius)return true;
            return false;
        }
    }

    internal readonly Vector2 Extent,Arrival;
    internal readonly Sector[] Sectors,PlayableSectors,NavigableSectors;
    internal readonly IReadOnlyDictionary<string,Sector> PlayableById;
    internal readonly Vector2[][] Links;
    internal readonly Route[] Routes;
    internal readonly Connection[] Connections;
    internal readonly string? ConnectorTexture;
    internal readonly string? AtlasTexture;
    readonly Rect2[] linkBounds;
    readonly Sector[] rampSectors;
    readonly Sector[][] nearby;
    readonly int columns;
    const int Bucket=512;
    Sector[] Candidates(Vector2 p)=>nearby[(int)p.Y/Bucket*columns+(int)p.X/Bucket];
    readonly Dictionary<string,Sector> business;
    internal Rect2 Bounds=>new(Vector2.Zero,Extent);
    static string? String(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
    static string RequiredString(JsonElement e,string k)=>String(e,k)??throw new InvalidDataException("Champ manquant : "+k);
    static string Height(JsonElement e)=>String(e,"height")==Upper?Upper:Ground;
    static Vector2 Point(JsonElement e)
    {
        if(e.ValueKind!=JsonValueKind.Array||e.GetArrayLength()!=2)throw new InvalidDataException("Coordonnée à 2 composantes requise.");
        Vector2 p=new(e[0].GetSingle(),e[1].GetSingle());
        if(!float.IsFinite(p.X)||!float.IsFinite(p.Y))throw new InvalidDataException("Coordonnée non finie.");
        return p;
    }
    static Vector2[] Polygon(JsonElement e)=>e.EnumerateArray().Select(Point).ToArray();
    static Vector2[][] Polygons(JsonElement e,string name)=>e.TryGetProperty(name,out var p)&&p.ValueKind==JsonValueKind.Array?
        p.EnumerateArray().Select(x=>x.ValueKind==JsonValueKind.Object?Polygon(x.GetProperty("poly")):Polygon(x)).Where(x=>x.Length>=3).ToArray():[];
    // Half-open crossing in double precision. Godot's ray test can flip at
    // a ray aligned with a distant vertex (observed on a perfectly clear
    // basin path >20 units from its nearest edge), making an isolated pixel
    // impassable even though both adjacent samples and the A* route agree.
    // Treat actual segment boundaries as supported; obstacle boundaries
    // remain blocked because the same predicate is used there.
    static bool In(Vector2 p,Vector2[] polygon)
    {
        bool inside=false;double x=p.X,y=p.Y;
        const double eps=.0001;
        for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
        {
            double ax=polygon[j].X,ay=polygon[j].Y,bx=polygon[i].X,by=polygon[i].Y;
            double dx=bx-ax,dy=by-ay;
            if(Math.Abs(dx)+Math.Abs(dy)<eps)continue;
            if(x>=Math.Min(ax,bx)-eps&&x<=Math.Max(ax,bx)+eps&&y>=Math.Min(ay,by)-eps&&y<=Math.Max(ay,by)+eps&&
                Math.Abs((x-ax)*dy-(y-ay)*dx)<=eps*(Math.Abs(dx)+Math.Abs(dy)))return true;
            if((ay>y)!=(by>y)&&x<ax+(y-ay)*dx/dy)inside=!inside;
        }
        return inside;
    }
    internal static Rect2 PolyBounds(Vector2[] p)
    {
        Vector2 min=p[0],max=p[0];foreach(var q in p){min=min.Min(q);max=max.Max(q);}
        return new Rect2(min,max-min).Grow(1f);
    }

    internal NoOoluthTerrain(JsonElement d)
    {
        Extent=new(d.GetProperty("width").GetSingle(),d.GetProperty("height").GetSingle());
        Arrival=Point(d.GetProperty("arrival"));
        MapContentContract.RequireExtent(Extent,"No’Ooluth");
        Sectors=d.GetProperty("sectors").EnumerateArray().Select((x,i)=>new Sector(x,i)).ToArray();
        MapContentContract.RequireIds(Sectors.Select(s=>s.Id),"secteurs de No’Ooluth");
        Links=Polygons(d,"links");linkBounds=Links.Select(PolyBounds).ToArray();
        ConnectorTexture=String(d,"connectorTexture");AtlasTexture=String(d,"atlasTexture")??String(d,"atlas");
        NavigableSectors=Sectors.Where(s=>!s.Decorative).ToArray();
        PlayableSectors=NavigableSectors.Where(s=>!s.Technical).ToArray();
        PlayableById=PlayableSectors.ToDictionary(s=>s.Id);
        if(PlayableSectors.Length==0)throw new InvalidDataException("Aucun secteur d’exploration.");
        columns=Mathf.CeilToInt(Extent.X/Bucket);
        nearby=new Sector[checked(columns*Mathf.CeilToInt(Extent.Y/Bucket))][];
        for(int i=0;i<nearby.Length;i++)
        {
            var cell=new Rect2((i%columns)*Bucket,(i/columns)*Bucket,Bucket,Bucket);
            nearby[i]=NavigableSectors.Where(s=>s.Bounds.Grow(1).Intersects(cell)).ToArray();
        }
        rampSectors=NavigableSectors.Where(s=>s.Ramps.Length!=0).ToArray();
        business=PlayableSectors.GroupBy(s=>s.RegionId).ToDictionary(g=>g.Key,g=>g.FirstOrDefault(s=>s.Id==s.RegionId)??g.First());
        Regions=Array.AsReadOnly(business.Values.ToArray());
        Routes=d.TryGetProperty("routes",out var routes)?routes.EnumerateArray().Select((r,i)=>new Route(String(r,"id")??"route-"+i,Polygon(r.GetProperty("points")),Enum.TryParse<NoOoluthCartography.Access>(String(r,"state"),true,out var access)?access:NoOoluthCartography.Access.Open)).Where(r=>r.Points.Length>=2).ToArray():[];
        Connections=d.TryGetProperty("connections",out var connections)?connections.EnumerateArray().Select(c=>new Connection(RequiredString(c,"from"),RequiredString(c,"to"),Point(c.GetProperty("start")),Point(c.GetProperty("end")))).ToArray():[];
        if(Connections.Any(c=>!PlayableSectors.Any(s=>s.Id==c.From)||!PlayableSectors.Any(s=>s.Id==c.To)))throw new InvalidDataException("Raccord vers un secteur inconnu.");
        if(!Can(Arrival))throw new InvalidDataException("L'arrivée à No’Ooluth n'est pas praticable : "+Arrival);
    }
    internal IReadOnlyList<Sector> Regions{get;}
    internal Sector? FindBusinessRegion(string id)=>business.GetValueOrDefault(id);
    internal Sector Region(Vector2 p)
    {
        // Weather grains, ecological sampling and cartography call this
        // frequently. Reuse the collision buckets; no allocation or full
        // map LINQ sort on every particle. Only a genuine technical appui
        // owns a traversal, never the rectangle surrounding its alpha art.
        Sector? best=null,technical=null;float dBest=float.PositiveInfinity,dTech=float.PositiveInfinity;
        if(Bounds.HasPoint(p))
            foreach(var s in Candidates(p))
            {
                if(!s.Bounds.HasPoint(p))continue;float d=s.Center.DistanceSquaredTo(p);
                if(s.Technical)
                {
                    if(d<dTech&&(s.Can(p,Ground)||s.Can(p,Upper))){technical=s;dTech=d;}
                }
                else if(d<dBest){best=s;dBest=d;}
            }
        if(technical!=null)return technical;
        if(best!=null)return best;
        foreach(var s in PlayableSectors){float d=s.Center.DistanceSquaredTo(p);if(d<dBest){best=s;dBest=d;}}
        return best!;
    }
    internal Sector BusinessRegion(Vector2 p)=>business[Region(p).RegionId];
    internal bool StoryBarriersEnabled {get;set;}
    internal bool SleepingAnimalEnabled {get;set;}
    internal bool CityExitGuardsEnabled {get;set;}
    internal Vector2[] CityResidentFootprints {get;set;}=[];
    internal bool Can(Vector2 p)=>Can(p,Ground);
    internal bool Can(Vector2 p,string level)=>Can(p,level,null,null);
    internal bool CanResidentContact(Vector2 p,Vector2 resident,string? merchant)=>Can(p,Ground,resident,merchant);
    bool Can(Vector2 p,string level,Vector2? contactResident,string? contactMerchant)
    {
        if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!Bounds.HasPoint(p))return false;
        if(NoOoluthStoryBarriers.Blocks(p,this))return false;
        if(CityExitGuardsEnabled&&NoOoluthCityGates.Blocks(p))return false;
        // The booths stand here before the merchants open, and their solid
        // footprint must also be present before recovering a saved position.
        if(level==Ground&&NoOoluthCityGates.InCity(p)&&(contactMerchant==null?NoOoluthTownShops.Blocks(p):NoOoluthTownShops.All.Any(s=>
            s.Key==contactMerchant?(s.BackLeft.HasPoint(p)||s.BackRight.HasPoint(p)):s.Blocks(p))))return false;
        if(level==Ground&&CityResidentFootprints.Any(f=>f!=contactResident&&f.DistanceSquaredTo(p)<18*18))return false;
        foreach(var s in Candidates(p))
            if(s.Bounds.Grow(1).HasPoint(p)&&s.Can(p,level))return true;
        if(level!=Ground)return false;
        for(int i=0;i<Links.Length;i++)
            if(linkBounds[i].HasPoint(p)&&In(p,Links[i]))
            {
                foreach(var s in Candidates(p))if(s.Bounds.Grow(1).HasPoint(p)&&s.Obstructs(p,Ground))return false;
                return true;
            }
        return false;
    }
    internal bool Ramp(Vector2 p)
    {
        foreach(var s in rampSectors)if(s.Bounds.Grow(1).HasPoint(p)&&s.OnRamp(p))return true;
        return false;
    }
    internal readonly record struct Pose(Vector2 Foot,string Height);
    internal bool Step(Pose from,Vector2 to,out Pose result)
    {
        var other=from.Height==Upper?Ground:Upper;
        // May change level ONLY inside an authored ramp. A bridge does not
        // become traversable just because its pixels overlap a lower path.
        bool valid=Can(to,from.Height);
        bool ramp=Ramp(from.Foot)||Ramp(to);
        string dest=valid?from.Height:(ramp&&Can(to,other)?other:"");
        if(valid&&ramp&&Can(to,other)&&from.Foot.DistanceSquaredTo(to)>.00001f)
        {
            // At a painted ramp both masks may overlap before the bridge and
            // ground separate. Follow the projected heading to the first
            // exclusive continuation, rather than waiting until far outside
            // the ramp before noticing that the old lane has ended.
            var heading=(to-from.Foot).Normalized();
            for(float ahead=8;ahead<=200;ahead+=8)
            {
                var q=to+heading*ahead;
                bool prior=Can(q,from.Height),alternate=Can(q,other);
                if(!alternate)break;
                if(!prior){dest=other;break;}
            }
        }
        result=new Pose(to,dest);
        return dest.Length>0;
    }
    internal bool Segment(Pose from,Vector2 to,out Pose result,float step=7)
    {
        result=from;int n=Math.Max(1,Mathf.CeilToInt(from.Foot.DistanceTo(to)/step));
        for(int i=1;i<=n;i++)
        {
            if(!Step(result,from.Foot.Lerp(to,i/(float)n),out var next))return false;
            result=next;
        }
        return true;
    }
    static readonly float[] SlideAngles=[.30f,.58f,.85f,1.10f];
    internal Pose Move(Pose start,Vector2 direction,float distance)
    {
        if(direction.LengthSquared()<.0001f||distance<=0)return start;
        Vector2 forward=direction.Normalized();var pos=start;
        int n=Math.Max(1,Mathf.CeilToInt(distance/2));float step=distance/n;
        for(int i=0;i<n;i++)
        {
            if(Segment(pos,pos.Foot+forward*step,out var next,1)){pos=next;continue;}
            bool advanced=false;
            foreach(float a in SlideAngles)
            {
                bool right=Segment(pos,pos.Foot+forward.Rotated(a)*step,out var r,1);
                bool left=Segment(pos,pos.Foot+forward.Rotated(-a)*step,out var l,1);
                if(!right&&!left)continue;
                // Do not choose an arbitrary side at the nose of a symmetric obstruction.
                if(right&&left)
                {
                    bool rFree=Segment(r,r.Foot+forward*step,out _,1);
                    bool lFree=Segment(l,l.Foot+forward*step,out _,1);
                    if(rFree==lFree)break;
                    right=rFree;
                }
                pos=right?r:l;
                advanced=true;break;
            }
            if(!advanced&&Segment(pos,pos.Foot+forward*step*.5f,out next,1)){pos=next;advanced=true;}
            if(!advanced)break;
        }
        return pos;
    }
    internal Pose RecoverPose(Pose p,Vector2 fallback)
    {
        if(Can(p.Foot,p.Height))return p;
        for(int ring=1;ring<=10;ring++)
            for(int i=0;i<16;i++)
            {
                var q=p.Foot+Vector2.FromAngle(i*Mathf.Tau/16)*(ring*8);
                if(Can(q,p.Height))return new Pose(q,p.Height);
            }
        // Old saves may be in the middle of a newly corrected flood.
        // Recover on the same plate before falling back to the world entrance.
        if(Bounds.HasPoint(p.Foot))
        {
            var local=Region(p.Foot);
            for(int ring=11;ring<=80;ring++)
                for(int i=0;i<48;i++)
                {
                    var q=p.Foot+Vector2.FromAngle(i*Mathf.Tau/48)*(ring*8);
                    if(local.Bounds.HasPoint(q)&&local.Can(q,p.Height)&&Can(q,p.Height))return new(q,p.Height);
                }
        }
        return new Pose(Can(fallback)?fallback:Arrival,Ground);
    }
    internal Vector2 Recover(Vector2 p,Vector2 fallback)=>RecoverPose(new Pose(p,Ground),fallback).Foot;

    // A mathematically legal point can be tangent to a painted polygon.
    // Avoid such grazing waypoints on automatic travel: the actual fixed
    // movement ticks subdivide a line at different positions than A*.
    // A small clearance on both sides keeps both samplings on the same
    // visible ground. Very short endpoint connectors may legitimately hug
    // a border; keyboard movement retains ordinary point collision.
    bool PathSegment(Pose from,Vector2 to,out Pose result,bool endpoint=false)
    {
        result=from;float distance=from.Foot.DistanceTo(to);
        int n=Math.Max(1,Mathf.CeilToInt(distance/1.2f));
        Vector2 side=(to-from.Foot).Normalized().Orthogonal()*4f;
        for(int i=1;i<=n;i++)
        {
            var p=from.Foot.Lerp(to,i/(float)n);
            if(!Step(result,p,out var next))return false;
            result=next;
            if((endpoint&&(i<=5||n-i<=5))||Ramp(p))continue;
            // Keep the planned path well within the painted support.
            if(!Can(p+side,next.Height)||!Can(p-side,next.Height))return false;
        }
        return true;
    }

    // Lazy A* around the player's clicked destination. A swept segment is
    // authoritative even on narrow passages, and a node carries its height.
    readonly record struct Key(int X,int Y,string Height);
    internal Pose[] Path(Pose from,Vector2 target)
    {
        if(!Can(from.Foot,from.Height)||(!Can(target,Ground)&&!Can(target,Upper)))return [];
        if(PathSegment(from,target,out var direct,true))return [direct];
        const float unit=18;
        Key At(Vector2 p,string h)=>new(Mathf.RoundToInt(p.X/unit),Mathf.RoundToInt(p.Y/unit),h);
        Vector2 Pos(Key k)=>new(k.X*unit,k.Y*unit);
        var start=At(from.Foot,from.Height);
        // Connect to the nearest grid samples without jumping through a wall.
        var candidates=Enumerable.Range(-2,5).SelectMany(dx=>Enumerable.Range(-2,5).Select(dy=>new Key(start.X+dx,start.Y+dy,from.Height)))
            .OrderBy(k=>Pos(k).DistanceSquaredTo(from.Foot));
        // The nearest valid grid sample may be on the wrong side of a
        // thin clearance or on an isolated sliver beside a natural obstacle.
        // Seed all reachable samples with their actual connector cost. This
        // keeps a reversible route reversible even at irregular shorelines.
        var d=new Dictionary<Key,float>();var prev=new Dictionary<Key,Key>();var open=new PriorityQueue<Key,float>();
        foreach(var k in candidates)
            if(PathSegment(from,Pos(k),out var hit,true)&&hit.Height==from.Height)
            {
                float cost=from.Foot.DistanceTo(Pos(k));
                d[k]=cost;open.Enqueue(k,cost+Pos(k).DistanceTo(target));
            }
        if(d.Count==0)return [];
        var closed=new HashSet<Key>();int budget=24000;
        while(open.TryDequeue(out var here,out _)&&budget-->0)
        {
            if(!closed.Add(here))continue;
            Vector2 at=Pos(here);Pose current=new(at,here.Height);
            if(at.DistanceTo(target)<unit*2.7f&&PathSegment(current,target,out var end,true))
            {
                var list=new List<Pose>{end};
                for(var back=here;;){list.Add(new Pose(Pos(back),back.Height));if(!prev.TryGetValue(back,out var prior))break;back=prior;}
                list.Reverse();
                // Greedily combine nodes when there is a direct legal segment.
                var compact=new List<Pose>();var cursor=from;
                for(int i=0;i<list.Count;)
                {
                    int next=i;
                    for(int j=Math.Min(list.Count-1,i+15);j>i;j--)
                        if(PathSegment(cursor,list[j].Foot,out var reached,j==list.Count-1||i==0)&&reached.Height==list[j].Height){next=j;break;}
                    compact.Add(list[next]);cursor=list[next];i=next+1;
                }
                return compact.ToArray();
            }
            for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
            {
                if(dx==0&&dy==0)continue;
                Vector2 next=at+new Vector2(dx,dy)*unit;
                if(!PathSegment(current,next,out var step))continue;
                var key=At(next,step.Height);if(closed.Contains(key))continue;
                float cost=d[here]+at.DistanceTo(next);
                if(d.TryGetValue(key,out var old)&&cost>=old)continue;
                d[key]=cost;prev[key]=here;open.Enqueue(key,cost+next.DistanceTo(target));
            }
        }
        return [];
    }
}

/// <summary>Camera-local painted chunks. All visible geometry comes from the
/// authored plates and alpha props; cuts use registered plate UVs and sort at
/// their true foot. The renderer does not own collision or progression.</summary>
internal sealed partial class NoOoluthScenery
{
    NoOoluthTerrain terrain;
    readonly Node2D world;
    readonly bool reduced;
    readonly Node2D[] groups;
    readonly Dictionary<string,Chunk> chunks=[];
    readonly Dictionary<string,Texture2D> textureCache=[];
    readonly HashSet<string> pending=[];
    readonly HashSet<string> failed=[];
    readonly NoOoluthWeather weather;
    readonly Dictionary<NoOoluthWeather.Climate,NoOoluthWeather> localWeather=[];
    NoOoluthWeather WeatherFor(NoOoluthTerrain.Sector sector)
    {
        var state=NoOoluthWeather.FromKey(sector.ClimateKey);
        if(state==weather.State)return weather;
        if(!localWeather.TryGetValue(state,out var effect)){localWeather[state]=effect=new(reduced,state);effect.AttachParticles(groups[15]);}
        return effect;
    }
    readonly NoOoluthEcologyView ecologyView;
    internal NoOoluthEcology.Simulation Ecology {get;}
    internal int EcologySprites=>ecologyView.Count;
    internal int EcologySpritesFor(string habitat)=>ecologyView.CountFor(habitat);
    internal void EcologyTestPause()=>ecologyView.Update(terrain,weather.State,new Rect2(),Vector2.Zero,.8f,false,Tint);
    readonly CanvasItemMaterial flat=new(){LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
    readonly CanvasItemMaterial glow=new(){LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
    readonly Texture2D brush;
    readonly Sprite2D shadow,lantern;
    readonly Node2D actorGroup;
    Texture2D? faunaAtlas;
    float clock;
    internal int ActiveCount=>chunks.Count;
    internal int CacheCount=>textureCache.Count;
    internal int PeakActive {get;private set;}
    internal int LayerCount=>groups.Count(g=>g.GetChildren().Any(IsPopulated));
    internal IReadOnlyList<Node2D> Groups=>groups;
    static bool IsPopulated(Node n)=>n is CanvasItem c&&c.Visible&&(n is not Node2D||n.GetChildCount()>0||n is Sprite2D or Polygon2D);
    sealed class Chunk
    {
        internal readonly NoOoluthTerrain.Sector Sector;
        internal readonly Node2D?[] Nodes=new Node2D?[16];
        internal readonly PicturalCharacterLight? Illumination;
        internal readonly List<(Sprite2D Sprite,Vector2 Anchor,float Phase)> Motes=[];
        internal readonly List<Node2D> BasinHabitat=[];
        internal readonly List<ShaderMaterial> Lake=[],Fronds=[],Canopies=[];
        internal readonly List<Leaf> Leaves=[];
        internal Node2D? Mist,Sun;
        internal readonly List<(CanvasItem Item,Rect2 Bounds)> Screens=[];
        internal Sprite2D? Animal;
        internal Sprite2D? SleepingAnimal,SleepingAnimalShadow;
        internal NoOoluthFlutter? Wings;
        internal Vector2 AnimalAnchor;
        internal float Seed;
        internal Chunk(NoOoluthTerrain.Sector sector,Texture2D plate){Sector=sector;Illumination=sector.Decorative?null:new PicturalCharacterLight(plate);}
    }
    static Texture2D Brush()
    {
        using var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)
        {
            var v=new Vector2((x-31.5f)/32,(y-31.5f)/32);
            img.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Max(0,1-v.LengthSquared()),2.8f)));
        }
        return ImageTexture.CreateFromImage(img);
    }
    static int Depth(float y,string height)=>Mathf.Clamp(Mathf.RoundToInt(y/6)-1800,-1800,0)+(height==NoOoluthTerrain.Upper?2100:0);
    static int Z(int layer,Vector2 at,string height,int order=0)=>layer switch
    {
        0=>-4090,1=>-3540,2=>-3800+order,3=>-3680,4=>-3530,5=>-3420,6=>-3310,
        7=>Depth(at.Y,height),8=>Depth(at.Y,height)-2,9=>Depth(at.Y,height),10=>Depth(at.Y,height)+1,
        11=>Depth(at.Y,height)+2,12=>Depth(at.Y,height)+1,13=>3000,14=>Depth(at.Y,height)-1,15=>3100,_=>0
    };
    // A bridge surface is above undergrowth and below the boots on the
    // raised lane. Its painted lip is not a trunk rooted on that lane.
    internal static int CutDepth(NoOoluthTerrain.Cut cut,Vector2 origin)=>
        cut.Deck?150:Z(cut.Layer,origin+cut.Anchor,cut.Height);
    internal static int ActorDepth(NoOoluthTerrain.Pose p)=>Z(11,p.Foot,p.Height);
    internal static int PropDepth(NoOoluthTerrain.Prop p,Vector2 origin)=>Z(p.Layer,origin+p.Contact,p.Height);

    internal NoOoluthScenery(Node2D world,NoOoluthTerrain terrain,bool reduced,NoOoluthWeather.Climate? climate=null,IReadOnlyDictionary<string,Texture2D>? prewarmed=null,NoOoluthEcology.Simulation? ecology=null)
    {
        this.terrain=terrain;this.world=world;this.reduced=reduced;
        parallax=!reduced&&PlayerPreferences.Current.Depth;
        weather=new NoOoluthWeather(reduced,climate);
        if(prewarmed!=null)foreach(var (key,texture) in prewarmed)textureCache[key]=texture;
        groups=NoOoluthTerrain.LayerNames.Select((s,i)=>new Node2D{Name=$"Calque{i+1:D2}_{s}"}).ToArray();
        ConfigureDepthPreview();
        foreach(var g in groups)world.AddChild(g);actorGroup=groups[11];brush=Brush();weather.AttachParticles(groups[15]);
        Ecology=ecology??new(NoOoluthEcology.Catalog.Load());
        ecologyView=new(actorGroup,Ecology,reduced,brush);
        // Continuous dark pigment beneath the plates/links, not a per-room
        // black vignette. Edge overlap another actual painted plate before
        // the region boundary; camera clamps at the extent.
        groups[0].AddChild(new Polygon2D{Polygon=[Vector2.Zero,new(terrain.Extent.X,0),terrain.Extent,new(0,terrain.Extent.Y)],Color=new(.08f,.12f,.135f),ZIndex=Z(0,Vector2.Zero,NoOoluthTerrain.Ground),Material=flat});
        if(terrain.ConnectorTexture is {} connector)
        {
            var texture=LoadTexture(connector);
            foreach(var p in terrain.Links)
            {
                var center=p.Aggregate(Vector2.Zero,(a,b)=>a+b)/p.Length;
                var blend=WeatherFor(terrain.Region(center)).LinkMaterial(p);
                groups[3].AddChild(new Polygon2D{Polygon=p,UV=p.Select(v=>v*.60f).ToArray(),Texture=texture,
                    TextureRepeat=CanvasItem.TextureRepeatEnum.Enabled,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                    ZIndex=Z(3,p[0],NoOoluthTerrain.Ground),Material=blend});
            }
        }
        else
        {
            // Links are under the paintings. Any connector polygon exposed
            // outside a plate retains a restrained ground pigment.
            foreach(var p in terrain.Links)
                groups[3].AddChild(new Polygon2D{Polygon=p,Color=new(.165f,.19f,.15f),ZIndex=-3980,Material=flat});
        }
        shadow=new Sprite2D{Name="OmbrePorteur",Texture=brush,Scale=new(.87f,.30f),Modulate=new(.015f,.024f,.035f,.68f),Material=flat};
        groups[8].AddChild(shadow);
        lantern=new Sprite2D{Name="LanternePeinte",Texture=brush,Scale=new(3.2f,1.9f),Modulate=new(1,.62f,.22f,.13f),Material=glow};
        groups[14].AddChild(lantern);
        if(!reduced&&ResourceLoader.Exists("res://assets/ambiance/faune-aquarelle.webp"))faunaAtlas=GD.Load<Texture2D>("res://assets/ambiance/faune-aquarelle.webp");
    }
    // A climate swap must not orphan outstanding texture requests. They
    // finish under the new viewport's budget, even if no longer wanted.
    readonly HashSet<string> forecastPaths=new(StringComparer.Ordinal);
    internal void Preload(string key)
    {
        forecastPaths.Add(key);
        if(textureCache.ContainsKey(key)||pending.Contains(key))return;
        if(ResourceLoader.LoadThreadedRequest(key,"Texture2D")==Error.Ok)pending.Add(key);
    }
    internal bool TryForecastTexture(string key,out Texture2D texture)
    {
        texture=null!;
        if(pending.Contains(key)&&ResourceLoader.LoadThreadedGetStatus(key)==ResourceLoader.ThreadLoadStatus.InProgress)return false;
        texture=LoadTexture(key);
        forecastPaths.Remove(key);
        return true;
    }
    internal void TransferRequests(NoOoluthScenery next)
    {
        next.pending.UnionWith(pending);next.forecastPaths.UnionWith(forecastPaths);
        pending.Clear();
    }
    internal void FinishRequests()
    {
        foreach(var key in pending)
            if(ResourceLoader.LoadThreadedGetStatus(key) is ResourceLoader.ThreadLoadStatus.InProgress or ResourceLoader.ThreadLoadStatus.Loaded)
                ResourceLoader.LoadThreadedGet(key);
        pending.Clear();
    }
    internal void AddActor(Sprite2D actor)=>actorGroup.AddChild(actor);
    Texture2D LoadTexture(string key)
    {
        if(textureCache.TryGetValue(key,out var found))return found;
        Resource? r=null;
        if(pending.Remove(key))
        {
            var status=ResourceLoader.LoadThreadedGetStatus(key);
            if(status==ResourceLoader.ThreadLoadStatus.InProgress||status==ResourceLoader.ThreadLoadStatus.Loaded)
                r=ResourceLoader.LoadThreadedGet(key);
        }
        r??=GD.Load<Texture2D>(key);
        if(r is not Texture2D t)throw new InvalidDataException("Texture de No’Ooluth absente : "+key);
        textureCache[key]=t;return t;
    }
    internal static IEnumerable<string> Paths(NoOoluthTerrain.Sector s)
    {
        return s.Props.Select(p=>p.Texture).Append(s.Plate).Concat(NoOoluthShelters.All.Any(h=>h.Sector==s.Id)?NoOoluthShelters.Props:[]).Concat(s.Id=="basin"&&s.Plate.EndsWith("/dark.webp",StringComparison.Ordinal)?
            new[]{"res://assets/noooluth-bassin/faune.webp","res://assets/noooluth-bassin/lotus.webp","res://assets/noooluth-bassin/frondes.webp"}:[]).Distinct();
    }
    Node2D Node(Chunk chunk,int layer)
    {
        if(chunk.Nodes[layer] is {} node)return node;
        node=new Node2D{Name=chunk.Sector.Id+"_"+(layer+1),Position=chunk.Sector.Origin};
        groups[layer].AddChild(node);chunk.Nodes[layer]=node;return node;
    }
    Vector4 Seam(NoOoluthTerrain.Sector s)
    {
        // Fade only the newer right/bottom plate over the older fully opaque
        // neighbour. Both plates must cover the entire seam, so no black gap
        // or double-fade to transparency appears at four-way corners.
        float left=0,top=0,right=0,bottom=0;var b=s.Bounds;
        foreach(var a in terrain.Sectors)
        {
            if(a.TechnicalOverlay||a.Order>=s.Order||!a.Bounds.Intersects(b))continue;
            var ab=a.Bounds;var meet=ab.Intersection(b);
            bool horizontal=ab.Position.X<b.Position.X-1&&meet.Size.Y>Mathf.Min(s.Size.Y,a.Size.Y)*.5f;
            bool vertical=ab.Position.Y<b.Position.Y-1&&meet.Size.X>Mathf.Min(s.Size.X,a.Size.X)*.5f;
            if(horizontal)left=Mathf.Max(left,meet.Size.X/s.Size.X);
            if(vertical)top=Mathf.Max(top,meet.Size.Y/s.Size.Y);
            if(ab.Position.X>b.Position.X+1&&meet.Size.Y>Mathf.Min(s.Size.Y,a.Size.Y)*.5f)right=Mathf.Max(right,meet.Size.X/s.Size.X);
            if(ab.Position.Y>b.Position.Y+1&&meet.Size.X>Mathf.Min(s.Size.X,a.Size.X)*.5f)bottom=Mathf.Max(bottom,meet.Size.Y/s.Size.Y);
        }
        return new Vector4(Mathf.Min(left,.25f),Mathf.Min(top,.25f),Mathf.Min(right,.25f),Mathf.Min(bottom,.25f));
    }
    // Occluders draw above the hero and therefore above adjacent plates.
    // They must feather at BOTH sides of every overlap, including an
    // older plate's right/bottom edge. Otherwise a foliage silhouette
    // can visibly re-introduce a sharp cropped edge after the floor blends.
    Vector4 CutFeather(NoOoluthTerrain.Sector s)
    {
        float left=0,top=0,right=0,bottom=0;var b=s.Bounds;
        foreach(var a in terrain.Sectors)
        {
            if(a==s||a.TechnicalOverlay||!a.Bounds.Intersects(b))continue;
            var ab=a.Bounds;var meet=ab.Intersection(b);
            if(meet.Size.Y>Mathf.Min(s.Size.Y,a.Size.Y)*.5f)
            {
                if(ab.Position.X<b.Position.X-1)left=Mathf.Max(left,meet.Size.X/s.Size.X);
                if(ab.Position.X>b.Position.X+1)right=Mathf.Max(right,meet.Size.X/s.Size.X);
            }
            if(meet.Size.X>Mathf.Min(s.Size.X,a.Size.X)*.5f)
            {
                if(ab.Position.Y<b.Position.Y-1)top=Mathf.Max(top,meet.Size.Y/s.Size.Y);
                if(ab.Position.Y>b.Position.Y+1)bottom=Mathf.Max(bottom,meet.Size.Y/s.Size.Y);
            }
        }
        return new(Mathf.Min(left,.25f),Mathf.Min(top,.25f),Mathf.Min(right,.25f),Mathf.Min(bottom,.25f));
    }
    Chunk Build(NoOoluthTerrain.Sector s)
    {
        var weather=WeatherFor(s);
        var tex=LoadTexture(s.Plate);var chunk=new Chunk(s,tex);
        var seam=weather.PlateMaterial(s.Origin,s.Size,s.TechnicalOverlay?Vector4.Zero:Seam(s),s.RegionId,s.BakedClimate);
        var cutFeather=s.TechnicalOverlay?Vector4.Zero:CutFeather(s);var foreground=weather.PlateMaterial(s.Origin,s.Size,cutFeather,s.RegionId,s.BakedClimate);
        // Active authored overlays are painted alpha sheets. Mask old
        // foreground/water over exactly their alpha footprint, not their
        // broad rectangle. New cuts retain their normal ground-foot depth.
        NoOoluthTerrain.Sector[] masks=s.TechnicalOverlay?[]:terrain.Sectors.Where(o=>o.TechnicalOverlay&&!o.Decorative&&o.Bounds.Intersects(s.Bounds)).Take(4).ToArray();
        void Mask(ShaderMaterial material)
        {
            for(int i=0;i<masks.Length;i++)NoOoluthWeather.MaskOverlay(material,i,LoadTexture(masks[i].Plate),masks[i].Bounds);
        }
        Mask(foreground);
        Node(chunk,2).AddChild(new Sprite2D{Name="Peinture",Texture=tex,Centered=false,Scale=s.Size/tex.GetSize(),
            ZIndex=s.TechnicalOverlay?-3690:Z(2,s.Origin,NoOoluthTerrain.Ground,s.Order),Material=seam,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps});
        Polygon2D Cut(int layer,Vector2[] p,Vector2 anchor,string height,Material material)
        {
            int z=Z(layer,s.Origin+anchor,height,s.Order);
            var poly=new Polygon2D{Polygon=p,UV=p.Select(v=>v/s.Size*tex.GetSize()).ToArray(),Texture=tex,ZIndex=z,Material=material,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            Node(chunk,layer).AddChild(poly);return poly;
        }
        foreach(var p in s.VisualWater)
        {
            var water=weather.WaterMaterial(s.Origin,s.Size,p,s.RegionId,cutFeather,s.BakedClimate);Mask(water);
            if(s.Id=="basin")chunk.Lake.Add(water);
            Cut(4,p,p[0],NoOoluthTerrain.Ground,water);
        }
        foreach(var c in s.Cuts)
        {
            if(c.Poly.Length<3)continue;
            var paint=foreground;
            if(parallax&&c.Layer==1&&!s.Technical&&!s.Decorative&&s.RegionId!="city")
            {
                paint=weather.CanopyMaterial(s,c.Poly,cutFeather);
                Mask(paint);chunk.Canopies.Add(paint);
            }
            var face=Cut(c.Layer,c.Poly,c.Anchor,c.Height,paint);
            face.ZIndex=CutDepth(c,s.Origin);
            if(c.Layer is 7 or 9 or 10 or 12 or 13)
                chunk.Screens.Add((face,NoOoluthTerrain.PolyBounds(c.Poly)));
        }
        AddAtmosphere(chunk);
        int floraCount=0;
        foreach(var p in s.Props)
        {
            var texture=LoadTexture(p.Texture);
            var sprite=new Sprite2D{Texture=texture,Centered=false,Position=p.Foot-new Vector2(p.Size.X*.5f,p.Size.Y),
                Scale=p.Size/texture.GetSize(),ZIndex=PropDepth(p,s.Origin),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            Node(chunk,p.Layer).AddChild(sprite);
            bool canBreeze=p.Breeze&&floraCount<12&&!p.Texture.EndsWith("fungi.webp",StringComparison.Ordinal);
            if(canBreeze)floraCount++;
            sprite.Material=weather.PropMaterial(s.Origin+sprite.Position,p.Size,s.RegionId,canBreeze,floraCount*2.399f,
                rootTop:p.Texture.EndsWith("hanging.webp",StringComparison.Ordinal),
                foliage:p.Breeze||p.Layer is 6 or 9 or 12 or 13,emissive:p.Texture.Contains("lamp",StringComparison.Ordinal));
            Mask((ShaderMaterial)sprite.Material);
            if(parallax&&canBreeze&&p.BlockingRadius==0&&p.DepthAnchor==null&&p.Layer is 9 or 12 or 13&&
                p.Texture.Contains("/forest-",StringComparison.Ordinal)&&!p.Texture.EndsWith("-tree.webp",StringComparison.Ordinal))
                chunk.Leaves.Add(new(sprite,p));
            if(s.Id=="basin"&&canBreeze)chunk.Fronds.Add((ShaderMaterial)sprite.Material);
            if(p.Layer is 7 or 9 or 10 or 12 or 13)
                chunk.Screens.Add((sprite,new Rect2(sprite.Position,p.Size)));
            // Even soft, nonblocking foliage must have a contact with the
            // painted soil; keep the small shadow independent of collision.
            float contact=p.BlockingRadius>0?p.BlockingRadius:
                p.Layer is 6 or 7 or 9 or 10 or 12?Mathf.Clamp(p.Size.X*.105f,10,42):0;
            if(contact>0&&p.Layer>=6&&p.Layer<=12&&!masks.Any(m=>m.Can(s.Origin+p.Contact,p.Height)))
            {
                var shade=new Sprite2D{Texture=brush,Position=p.Contact,Scale=new(Mathf.Clamp(contact/25,.3f,3.8f),Mathf.Clamp(contact/79,.20f,1.1f)),Modulate=new(.02f,.03f,.025f,p.BlockingRadius>0?.30f:.18f),Material=flat,ZIndex=Z(8,s.Origin+p.Contact,p.Height)};
                Node(chunk,8).AddChild(shade);
            }
        }
        if(s.Id=="canopy-3")
        {
            var at=NoOoluthStoryBarriers.SleeperFoot-s.Origin;
            var sprite=new Sprite2D{Name="CuirasseEndormi",Texture=new AtlasTexture{Atlas=LoadTexture(NoOoluthStoryBarriers.SleeperAtlas),Region=new Rect2(752,384,752,384),FilterClip=true},
                Centered=false,Position=at-new Vector2(414,395),Scale=Vector2.One*1.1f,
                ZIndex=Z(11,NoOoluthStoryBarriers.SleeperFoot,NoOoluthTerrain.Ground),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            sprite.Material=weather.PropMaterial(s.Origin+sprite.Position,new Vector2(827.2f,422.4f),s.RegionId,false);
            Node(chunk,11).AddChild(sprite);
            chunk.SleepingAnimal=sprite; sprite.Visible=terrain.SleepingAnimalEnabled;
            var shade=new Sprite2D{Name="OmbreCuirasseEndormi",Texture=brush,Position=at-new Vector2(0,18),Scale=new(10.2f,1.8f),Modulate=new(.02f,.025f,.02f,.34f),Material=flat,
                ZIndex=Z(8,NoOoluthStoryBarriers.SleeperFoot,NoOoluthTerrain.Ground)};
            Node(chunk,8).AddChild(shade);
            chunk.SleepingAnimalShadow=shade; shade.Visible=terrain.SleepingAnimalEnabled;
        }
        if(terrain.StoryBarriersEnabled&&s.Id=="canopy-4")
        {
            var at=NoOoluthStoryBarriers.IvyFoot-s.Origin;
            void Tangle(string asset,Vector2 foot,Vector2 size,bool flip=false)
            {
                var texture=LoadTexture(asset);
                var spr=new Sprite2D{Name="LierreRougeoyant",Texture=texture,Centered=false,Position=foot-new Vector2(size.X*.5f,size.Y),
                    Scale=size/texture.GetSize(),FlipH=flip,ZIndex=Z(9,s.Origin+foot,NoOoluthTerrain.Ground),
                    TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
                spr.Material=weather.PropMaterial(s.Origin+spr.Position,size,s.RegionId,false,foliage:true);
                Node(chunk,9).AddChild(spr);
            }
            Tangle(NoOoluthStoryBarriers.IvyRoots,at+new Vector2(-4,-30),new(390,245));
            Tangle(NoOoluthStoryBarriers.IvyPlant,at+new Vector2(-106,-10),new(245,220));
            Tangle(NoOoluthStoryBarriers.IvyPlant,at+new Vector2(118,2),new(260,230),true);
            Tangle(NoOoluthStoryBarriers.IvyPlant,at+new Vector2(8,16),new(260,200));
        }
        foreach(var site in NoOoluthShelters.All.Where(h=>h.Sector==s.Id))
        {
            Vector2 at=site.Local+new Vector2(30,-24);
            void CampProp(string path,Vector2 local,Vector2 size)
            {
                var texture=LoadTexture(path);
                var sprite=new Sprite2D{Texture=texture,Position=local,Scale=size/texture.GetSize(),ZIndex=Z(6,s.Origin+local,NoOoluthTerrain.Ground),
                    TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
                sprite.Material=weather.PropMaterial(s.Origin+local-size*.5f,size,s.RegionId,false);Node(chunk,6).AddChild(sprite);
            }
            CampProp(NoOoluthShelters.Props[0],at,new(64,35));
            for(int i=0;i<8;i++){float angle=i*Mathf.Tau/8;CampProp(NoOoluthShelters.Props[1],at+new Vector2(36*Mathf.Cos(angle),19*Mathf.Sin(angle)),new(19,13));}
            CampProp(NoOoluthShelters.Props[2],at-new Vector2(7,3),new(27,15));
            CampProp(NoOoluthShelters.Props[2],at+new Vector2(8,3),new(26,15));
        }
        // Noninteractive local light flecks and one small atlas animal per
        // active visible chunk. Seeded from stable order, no gameplay RNG.
        if(!reduced&&!s.Decorative&&!s.Technical)
        {
            var rng=new Random(1381+s.Order*977);
            chunk.Seed=rng.NextSingle()*13f;
            Vector2 Anchor()
            {
                for(int i=0;i<80;i++)
                {
                    var q=new Vector2(rng.NextSingle()*.84f+.08f,rng.NextSingle()*.70f+.15f)*s.Size;
                    if(s.Can(q+s.Origin,NoOoluthTerrain.Ground))return q;
                }
                return s.Walkable.FirstOrDefault()?.FirstOrDefault()??s.Size*.5f;
            }
            for(int i=0;i<5;i++)
            {
                var anchor=Anchor();var mote=new Sprite2D{Texture=brush,Position=anchor,Scale=Vector2.One*(.10f+rng.NextSingle()*.12f),Modulate=new(.93f,.81f,.46f,.28f),Material=glow,ZIndex=Z(15,s.Origin+anchor,NoOoluthTerrain.Ground)};
                Node(chunk,15).AddChild(mote);chunk.Motes.Add((mote,anchor,rng.NextSingle()*Mathf.Tau));
            }
            if(faunaAtlas is {} sheet && s.Id!="basin" && s.RegionId!="city" &&
                NoOoluthWeather.FromKey(s.ClimateKey) is (NoOoluthWeather.Climate.Calm or NoOoluthWeather.Climate.Transition) && !Ecology.Catalog.Habitats.Any(h=>h.Sector==s.Id))
            {
                int row=s.RegionId=="marsh"?0:s.RegionId=="red"?3:0;
                var wings=new NoOoluthFlutter();
                var anchor=Anchor();
                var animal=new Sprite2D{Name="Papillon",Position=anchor,Visible=false,
                    ZIndex=Depth(anchor.Y+s.Origin.Y,NoOoluthTerrain.Ground)+3,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
                Node(chunk,15).AddChild(animal);chunk.Animal=animal;animal.AddChild(wings);wings.Setup(sheet,false,row);chunk.Wings=wings;chunk.AnimalAnchor=anchor;
            }
        }
        if(s.Id=="basin"&&NoOoluthWeather.FromKey(s.ClimateKey)==NoOoluthWeather.Climate.Darkness)
        {
            var script=GD.Load<GDScript>("res://assets/noooluth-bassin/habitat.gd");
            foreach(var (role,calque,gate) in new[]{(3,4,-1),(5,9,0),(5,9,1),(5,9,2),(5,9,3),(12,12,-1),(14,14,-1)})
            {
                var node=new Node2D{Name=$"BassinHabitat_{role}_{gate}",Scale=s.Size/new Vector2(1672,941)};
                node.SetScript(script);node.Set("role",role);node.Set("gate_index",gate);
                if(role==3)foreach(var polygon in s.Water)
                    node.Call("add_water_mask",polygon.Select(p=>p/s.Size*new Vector2(1672,941)).ToArray());
                node.ZIndex=gate>=0?Depth(s.Origin.Y+new[]{456f,674f,289f,380f}[gate]*s.Size.Y/941,NoOoluthTerrain.Ground):role==3?-3500:role==12?2998:2999;
                if(role is 3 or 12)
                {
                    var fauna=LoadTexture(NoOoluthEcologyView.AtlasPath);
                    for(int i=0;i<7;i++)
                    {
                        var rig=new NoOoluthFlutter();
                        node.AddChild(rig);rig.Setup(fauna,role==3);
                    }
                }
                Node(chunk,calque).AddChild(node);chunk.BasinHabitat.Add(node);
            }
        }
        chunks[s.Id]=chunk;return chunk;
    }
    // Developer overview: the identical chunk Build path renders every
    // registered pixel and depth group at the full world coordinates. It is
    // never called in normal exploration or gameplay streaming.
    internal void BuildOverview()
    {
        foreach(var s in terrain.Sectors)
            if(!chunks.ContainsKey(s.Id))Build(s);
        shadow.Hide();lantern.Hide();
        foreach(var chunk in chunks.Values)
        {
            foreach(var (mote,_,_) in chunk.Motes)mote.Hide();
            chunk.Animal?.Hide();
        }
        weather.Update(0,terrain.Bounds,false,at=>terrain.Region(at).RegionId);
    }
    internal void Update(Vector2 focus,Vector2 viewport,float zoom,NoOoluthTerrain.Pose player,Sprite2D hero,float dt,bool ambient,float night,float dawn,float dusk)
    {
        clock+=dt;
        Vector2 span=viewport/zoom;
        Rect2 visible=new(focus-span*.5f,span);
        Rect2 near=visible.Grow(160),warm=visible.Grow(850);
        // Warm both neighbouring plates and their independent props before
        // the moving viewport arrives. Discard out-of-neighbourhood strong
        // references, including finished requests that are no longer relevant.
        var needed=terrain.Sectors.Where(s=>s.Bounds.Intersects(near)).ToArray();
        var warmed=terrain.Sectors.Where(s=>s.Bounds.Intersects(warm)).ToArray();
        var wanted=warmed.SelectMany(Paths).ToHashSet();
        wanted.UnionWith(forecastPaths);
        if(terrain.ConnectorTexture is {} connector)wanted.Add(connector);
        foreach(var key in wanted)
        {
            if(textureCache.ContainsKey(key)||pending.Contains(key)||failed.Contains(key))continue;
            if(ResourceLoader.LoadThreadedRequest(key,"Texture2D")==Error.Ok)pending.Add(key);
            else failed.Add(key); // visible path uses ordinary loader and diagnostics
        }
        foreach(string key in pending.ToArray())
        {
            var status=ResourceLoader.LoadThreadedGetStatus(key);
            if(status==ResourceLoader.ThreadLoadStatus.Loaded)
            {
                var r=ResourceLoader.LoadThreadedGet(key);
                if(wanted.Contains(key)&&r is Texture2D t)textureCache[key]=t;
                pending.Remove(key);
            }
            else if(status!=ResourceLoader.ThreadLoadStatus.InProgress){pending.Remove(key);failed.Add(key);}
        }
        foreach(var s in needed)
            if(!chunks.ContainsKey(s.Id))Build(s);
        // Retain already built neighbours beyond the activation edge to prevent repeated rebuilds.
        var retain=visible.Grow(320);
        foreach(var id in chunks.Keys.Where(k=>!chunks[k].Sector.Bounds.Intersects(retain)).ToArray())
        {
            var chunk=chunks[id];
            foreach(var n in chunk.Nodes)
                if(n is {} node){node.GetParent().RemoveChild(node);node.QueueFree();}
            chunks.Remove(id);
        }
        foreach(var path in textureCache.Keys.Where(k=>!wanted.Contains(k)).ToArray())textureCache.Remove(path);
        PeakActive=Math.Max(PeakActive,ActiveCount);
        if(chunks.TryGetValue(terrain.Region(player.Foot).Id,out var owner))
        {
            owner.Illumination?.Apply(hero,(player.Foot-owner.Sector.Origin)/owner.Sector.Size,.14f);
            WeatherFor(owner.Sector).ApplyCharacter(hero,owner.Sector.RegionId);
        }
        shadow.Position=player.Foot;shadow.ZIndex=Z(8,player.Foot,player.Height);
        lantern.Position=player.Foot+new Vector2(22,-12);lantern.ZIndex=Z(14,player.Foot,player.Height);
        lantern.Modulate=WeatherFor(terrain.Region(player.Foot)).LanternTint(new Color(1,.62f,.22f,reduced?.11f:.115f+.018f*Mathf.Sin(clock*2.7f)),terrain.Region(player.Foot).RegionId);
        NoOoluthWeather.Climate ClimateAt(Vector2 at)=>NoOoluthWeather.FromKey(terrain.Region(at).ClimateKey);
        weather.Update(dt,visible,ambient,at=>terrain.Region(at).RegionId,localWeather.Count==0?null:ClimateAt);
        foreach(var effect in localWeather.Values)effect.Update(dt,visible,ambient,at=>terrain.Region(at).RegionId,ClimateAt);
        ecologyView.Update(terrain,weather.State,visible,player.Foot,dt,ambient,Tint);
        int animalBudget=3;
        foreach(var c in chunks.Values)
        {
            // The sleeper and its independent contact shadow follow narrative progress.
            if(c.SleepingAnimal is {} sleeper)sleeper.Visible=terrain.SleepingAnimalEnabled;
            if(c.SleepingAnimalShadow is {} shade)shade.Visible=terrain.SleepingAnimalEnabled;
            UpdateDepth(c,focus,player.Foot,hero.ZIndex,dt,night,dawn,dusk);
            foreach(var (mote,anchor,phase) in c.Motes)
            {
                mote.Visible=ambient&&visible.HasPoint(c.Sector.Origin+anchor);
                if(!mote.Visible)continue;
                mote.Position=anchor+new Vector2(8*Mathf.Sin(clock*.38f+phase),6*Mathf.Cos(clock*.31f+phase)-16);
                mote.Modulate=WeatherFor(c.Sector).MoteTint(new Color(.94f,.84f,.52f,.18f+.13f*Mathf.Sin(clock*.9f+phase)),c.Sector.RegionId);
            }
            if(c.Animal is not {} a||c.Wings is not {} wings)continue;
            float t=Mathf.PosMod(clock+c.Seed,22f)/22f;
            Vector2 ground=c.AnimalAnchor+new Vector2(Mathf.Sin(t*Mathf.Tau)*58,Mathf.Cos(t*Mathf.Tau)*25);
            a.Visible=ambient&&animalBudget>0&&t<.42f&&visible.HasPoint(c.Sector.Origin+ground);
            if(!a.Visible)continue;
            animalBudget--;a.Position=ground+new Vector2(0,-29-Mathf.Sin(clock*2.8f)*7);
            a.ZIndex=Depth(c.Sector.Origin.Y+ground.Y,NoOoluthTerrain.Ground)+3;
            float beat=clock*(10+.21f*c.Seed)+c.Seed;
            wings.Animate(36,beat,reduced);
            a.Position+=new Vector2(12*Mathf.Sin(clock*1.8f+c.Seed),2*Mathf.Sin(beat));
            a.Rotation=.16f*Mathf.Cos(t*Mathf.Tau);
            a.Modulate=WeatherFor(c.Sector).Tint(new Color(1,1,1,Mathf.SmoothStep(0,.055f,t)*(1-Mathf.SmoothStep(.35f,.42f,t))),c.Sector.RegionId);
        }
    }
    internal void PassageEffects(float time,Vector2 eye,Texture2D? shell)
    {
        if(!chunks.TryGetValue("basin",out var basin))return;
        foreach(var material in basin.Fronds)material.SetShaderParameter("passage_time",time);
        foreach(var material in basin.Lake)
        {
            material.SetShaderParameter("passage",new Vector3(eye.X,eye.Y,time));
            material.SetShaderParameter("shell",shell is null?default(Variant):Variant.From(shell));
        }
    }
    internal bool PassageBound(bool active)=>chunks.TryGetValue("basin",out var basin)&&
        basin.Lake.Count>0&&basin.Fronds.Count>0&&
        basin.Fronds.All(m=>(m.GetShaderParameter("passage_time").AsSingle()>0)==active)&&
        basin.Lake.All(m=>(m.GetShaderParameter("passage").AsVector3().Z>0)==active&&
            (m.GetShaderParameter("shell").AsGodotObject() is Texture2D)==active);
    internal void UpdateBasinTerrain(NoOoluthTerrain next)=>terrain=next;
    internal void UpdateBasinHabitat(Vector2 foot,float nightTime,float phase,bool reducedMotion,float[] progress,bool[] reverse,int notes,bool temporary)
    {
        if(!chunks.TryGetValue("basin",out var chunk)||chunk.BasinHabitat.Count==0)return;
        Vector2 local=(foot-chunk.Sector.Origin)/chunk.Sector.Size*new Vector2(1672,941);
        foreach(var node in chunk.BasinHabitat)
            node.Call("update_state",local,nightTime,phase,reducedMotion,progress,reverse.Select(b=>b?1:0).ToArray(),notes,temporary);
    }
    internal Color Tint(Vector2 at)=>chunks.TryGetValue(terrain.Region(at).Id,out var c)&&c.Illumination is {} illumination?WeatherFor(c.Sector).Tint(illumination.Tint((at-c.Sector.Origin)/c.Sector.Size,.14f),c.Sector.RegionId):new Color(.83f,.89f,.91f);
}
