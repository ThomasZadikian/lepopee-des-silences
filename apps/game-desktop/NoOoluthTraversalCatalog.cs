using Godot;
using System.Text.Json.Nodes;

// Regional routes and their technical paintings belong to the same resolved
// terrain. A route is never an invisible teleport or an independent map flag.
internal sealed class NoOoluthTraversalCatalog
{
    internal const string Path="res://assets/noooluth-traversals/passages.json";
    internal sealed record Passage(string Id,string Name,string Climate,string From,string To,string[] Required,
        Vector2[] Points,JsonObject[] Overlays,JsonArray Links)
    {
        internal string[] OverlayIds=>Overlays.Select(o=>IdOf(o)).ToArray();
        internal string RouteId=>"traversee-"+Id;
        internal bool Active(Func<string,string> climateAt)=>Required.All(s=>climateAt(s)==Climate)&&OverlayIds.All(s=>climateAt(s)==Climate);
    }
    internal readonly Passage[] Passages;
    static string IdOf(JsonObject o)=>Str(o,"id");
    static string Str(JsonObject o,string key)=>o[key]?.GetValue<string>()??throw new InvalidDataException("Champ traversée : "+key);
    static Vector2 Point(JsonNode? n)=>new(n![0]!.GetValue<float>(),n[1]!.GetValue<float>());
    static JsonArray Points(IEnumerable<Vector2> points)=>new(points.Select(p=>(JsonNode?)new JsonArray(JsonValue.Create(p.X),JsonValue.Create(p.Y))).ToArray());
    internal NoOoluthTraversalCatalog(IReadOnlySet<string> baseIds)
    {
        var root=JsonNode.Parse(Godot.FileAccess.GetFileAsString(Path))?.AsObject()??throw new InvalidDataException("Catalogue des traversées absent.");
        if(root["version"]?.GetValue<int>()!=1)throw new InvalidDataException("Version des traversées.");
        var ids=new HashSet<string>();var technicalIds=new HashSet<string>();var passages=new List<Passage>();
        foreach(var n in root["passages"]!.AsArray())
        {
            var o=n!.AsObject();string id=IdOf(o),climate=Str(o,"climate"),from=Str(o,"from"),to=Str(o,"to");
            var required=(o["required"]?.AsArray().Select(v=>v!.GetValue<string>())??[]).Append(from).Append(to).Distinct().ToArray();
            if(!ids.Add(id)||!NoOoluthRegionalClimate.States.Contains(climate)||from==to||!required.All(baseIds.Contains))
                throw new InvalidDataException("Traversée incohérente : "+id);
            var points=o["points"]!.AsArray().Select(Point).ToArray();
            if(points.Length<2||points.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y)))throw new InvalidDataException("Itinéraire absent : "+id);
            var overlays=(o["overlays"]?.AsArray()??new()).Select(n=>
            {
                var asset=n is JsonObject inline?(JsonObject)inline.DeepClone():JsonNode.Parse(Godot.FileAccess.GetFileAsString(n!.GetValue<string>()))?.AsObject()??throw new InvalidDataException("Plaque technique absente.");
                var key=IdOf(asset);
                if(baseIds.Contains(key)||!technicalIds.Add(key)||asset["regionId"]==null||asset["walkable"]==null&&asset["upper"]==null)throw new InvalidDataException("Plaque technique incohérente : "+key);
                asset["technical"]=true;asset["overlay"]=true;asset["decorative"]=false;asset["climateKey"]=climate;asset["bakedClimate"]=true;
                return asset;
            }).ToArray();
            passages.Add(new(id,Str(o,"name"),climate,from,to,required,points,overlays,o["links"]?.AsArray()??new()));
        }
        Passages=passages.ToArray();
    }
    internal bool IsTechnicalId(string id)=>Passages.Any(p=>p.OverlayIds.Contains(id));
    internal void Resolve(string global,IReadOnlyDictionary<string,string>? holds,JsonArray sectors,JsonArray routes,JsonArray links)
    {
        string Effective(string id)=>holds!=null&&holds.TryGetValue(id,out var old)?old:global;
        foreach(var passage in Passages)
        {
            bool active=passage.Active(Effective);
            routes.Add(new JsonObject{["id"]=passage.RouteId,["state"]=active?"Temporary":"Closed",["points"]=Points(passage.Points)});
            if(!active)continue;
            foreach(var overlay in passage.Overlays)sectors.Add(overlay.DeepClone());
            foreach(var link in passage.Links)links.Add(link!.DeepClone());
        }
    }
    // A closing traversée holds both real landing sectors and its technical
    // corridor if occupied. Even at an overlap, preserve both safe exits.
    internal string[] OccupiedHold(NoOoluthTerrain terrain,Vector2 foot,string height,IEnumerable<string> supported)
    {
        HashSet<string> ids=new(supported,StringComparer.Ordinal);
        foreach(var p in Passages.Where(p=>terrain.Routes.Any(r=>r.Id==p.RouteId&&r.State==NoOoluthCartography.Access.Temporary)))
        {
            bool onOverlay=terrain.NavigableSectors.Any(s=>p.OverlayIds.Contains(s.Id)&&s.Bounds.HasPoint(foot)&&s.Can(foot,height));
            bool onLink=p.Links.Any(n=>Geometry2D.IsPointInPolygon(foot,n!.AsArray().Select(Point).ToArray()));
            // The named technical relay is also declared in Required.
            bool onRelay=terrain.NavigableSectors.Any(s=>s.Technical&&p.Required.Contains(s.Id)&&s.Bounds.HasPoint(foot)&&s.Can(foot,height));
            if(onOverlay||onLink||onRelay)ids.UnionWith(p.Required.Concat(p.OverlayIds));
        }
        return ids.Order(StringComparer.Ordinal).ToArray();
    }
}
