using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

// Canonical per-sector structural variant registry for the campaign.
// The geographical base manifest provides shared origins and connections.
// Fixed atlas, origins, bounds, region keys and connections never change.
// Paint, floor masks, independent occlusions, discoveries and route facts
// are resolved from the SAME chosen structural variant.
internal sealed class NoOoluthRegionalClimate
{
    internal const string RegistryPath="res://assets/noooluth-regional/registry.json";
    internal sealed record KnownDiscovery(string Id,string Name,string RegionId,string SectorId,Vector2 World,string Height,string Climate,string Kind,string? Note);
    readonly JsonObject geography;
    internal readonly NoOoluthTraversalCatalog Traversals;
    readonly Dictionary<string,Dictionary<string,JsonObject>> replacements=new(StringComparer.Ordinal);
    readonly Dictionary<string,NoOoluthTerrain> cache=new(StringComparer.Ordinal);
    readonly Dictionary<int,JsonObject> basinNight=new();
    internal readonly Dictionary<string,KnownDiscovery> Discoveries=new(StringComparer.Ordinal);
    internal static readonly string[] States=["calm","frost","dry","storm","dark","transition"];
    static string Str(JsonObject j,string key)=>j[key]?.GetValue<string>()??throw new InvalidDataException("Champ régional absent : "+key);
    static Vector2 Pos(JsonNode? n)=>new(n![0]!.GetValue<float>(),n[1]!.GetValue<float>());
    static JsonArray Point(Vector2 p)=>new(JsonValue.Create(p.X),JsonValue.Create(p.Y));
    static JsonObject Read(string path)=>JsonNode.Parse(Godot.FileAccess.GetFileAsString(path)) as JsonObject??throw new InvalidDataException("Manifeste régional invalide : "+path);
    internal NoOoluthRegionalClimate()
    {
        geography=Read(NoOoluthTerrain.Manifest);
        var original=geography["sectors"]!.AsArray().Select(n=>n!.AsObject()).ToDictionary(s=>Str(s,"id"));
        Traversals=new(original.Keys.ToHashSet(StringComparer.Ordinal));
        var registry=Read(RegistryPath);
        foreach(var (id,node) in registry["sectors"]!.AsObject())
        {
            if(!original.TryGetValue(id,out var prior)||prior["decorative"]?.GetValue<bool>()==true&&prior["technical"]?.GetValue<bool>()!=true)throw new InvalidDataException("Secteur régional inconnu "+id);
            var variants=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
            foreach(var (state,file) in node!.AsObject())
            {
                if(!States.Contains(state))throw new InvalidDataException("État régional inconnu "+state);
                var art=Read(file!.GetValue<string>());
                if(Str(art,"id")!=id)throw new InvalidDataException("Identifiant de variante incohérent "+id);
                variants.Add(state,art);
                RegisterDiscoveries(art,prior,id);
            }
            if(!variants.ContainsKey("calm"))throw new InvalidDataException("Variante de base manquante "+id);
            replacements.Add(id,variants);
        }
        if(registry["basinNightVariants"] is JsonObject nights)
            foreach(var (key,file) in nights)
            {
                int mask=int.Parse(key,System.Globalization.CultureInfo.InvariantCulture);
                if(mask is <1 or >3)throw new InvalidDataException("Variante nocturne inconnue");
                var art=Read(file!.GetValue<string>());
                if(Str(art,"id")!="basin")throw new InvalidDataException("Variante nocturne hors bassin");
                basinNight.Add(mask,art);RegisterDiscoveries(art,original["basin"],"basin");
            }
    }
    void RegisterDiscoveries(JsonObject art,JsonObject prior,string id)
    {
        foreach(var d in art["discoveries"]?.AsArray()??new JsonArray())
        {
            var item=d!.AsObject();string key=Str(item,"id"),climate=Str(item,"climate");
            if(!States.Contains(climate))throw new InvalidDataException("Climat de découverte inconnu "+key);
            var fact=new KnownDiscovery(key,Str(item,"name"),Str(prior,"regionId"),id,Pos(prior["origin"])+Pos(item["at"]),
                item["height"]?.GetValue<string>()??NoOoluthTerrain.Ground,climate,item["kind"]?.GetValue<string>()??"terrain",item["note"]?.GetValue<string>());
            if(Discoveries.TryGetValue(key,out var existing)&&existing!=fact)throw new InvalidDataException("Découverte incohérente selon les états : "+key);
            Discoveries[key]=fact;
        }
    }
    JsonObject Pick(string id,string state,int mask,Dictionary<string,JsonObject> variants)=>
        id=="basin"&&state=="dark"&&basinNight.TryGetValue(mask,out var night)?night:variants.GetValueOrDefault(state,variants["calm"]);
    internal IEnumerable<string> ChangedSectorIds=>replacements.Keys;
    internal bool HasPhysicalVariant(string id,string state)=>replacements.TryGetValue(id,out var variants)&&variants.ContainsKey(state);
    static string RouteId(string sector,string route)=>route.StartsWith(sector+"-",StringComparison.Ordinal)?route:sector+"-"+route;
    static JsonObject GlobalRoute(JsonObject source,string sector,Vector2 origin,string? overrideState=null)
    {
        var route=(JsonObject)source.DeepClone();route["id"]=RouteId(sector,Str(source,"id"));
        route["points"]=new JsonArray(source["points"]!.AsArray().Select(p=>(JsonNode?)Point(origin+Pos(p))).ToArray());
        if(overrideState!=null)route["state"]=overrideState;
        return route;
    }
    // Local geometry is tested with the very same pathfinder. A legal
    // path must exist INSIDE the tile instead of accidentally detouring
    // through three neighbouring sectors to reach its own collar.
    internal NoOoluthTerrain LoadLocal(string id,string state,Vector2 arrivalLocal,int basinMask=0)
    {
        var original=geography["sectors"]!.AsArray().Select(n=>n!.AsObject()).First(s=>Str(s,"id")==id);
        var chosen=replacements.TryGetValue(id,out var variants)?Pick(id,state,basinMask,variants):original;
        var sector=(JsonObject)chosen.DeepClone();
        sector["id"]=id;sector["regionId"]=original["regionId"]!.DeepClone();sector["origin"]=Point(Vector2.Zero);
        sector["size"]=original["size"]!.DeepClone();sector["climateKey"]=state;
        var size=Pos(sector["size"]);var doc=new JsonObject{
            ["width"]=size.X,["height"]=size.Y,["arrival"]=Point(arrivalLocal),
            ["sectors"]=new JsonArray(sector),["links"]=new JsonArray()
        };
        using var parsed=JsonDocument.Parse(doc.ToJsonString());
        return new NoOoluthTerrain(parsed.RootElement);
    }
    internal NoOoluthTerrain Load(string state,int basinMask=0,IReadOnlyDictionary<string,string>? held=null)
    {
        if(basinMask is <0 or >3)throw new ArgumentOutOfRangeException(nameof(basinMask));
        bool mixed=held is {Count:>0};
        string cacheKey=state=="dark"?state+":"+basinMask:state;
        if(!mixed&&cache.TryGetValue(cacheKey,out var found))return found;
        if(!States.Contains(state))throw new ArgumentOutOfRangeException(nameof(state));
        var world=(JsonObject)geography.DeepClone();var sectors=new JsonArray();var routes=new JsonArray();
        if(mixed&&held!.Any(h=>!States.Contains(h.Value)||!world["sectors"]!.AsArray().Any(n=>Str(n!.AsObject(),"id")==h.Key)&&!Traversals.IsTechnicalId(h.Key)))throw new InvalidDataException("Secteur de transition introuvable.");
        // Keep global connection routes exactly, along with untouched
        // transitions and the capital. Replace obsolete local centre lines.
        foreach(var n in geography["routes"]!.AsArray())
        {
            var route=n!.AsObject();var id=Str(route,"id");
            if(id.StartsWith("joint-",StringComparison.Ordinal)||!replacements.Keys.Any(s=>id.StartsWith(s+"-",StringComparison.Ordinal)))
                routes.Add(route.DeepClone());
        }
        foreach(var n in geography["sectors"]!.AsArray())
        {
            var original=n!.AsObject();var id=Str(original,"id");
            string local=held!=null&&held.TryGetValue(id,out var old)?old:state;
            if(!replacements.TryGetValue(id,out var variants)){var basic=(JsonObject)original.DeepClone();basic["climateKey"]=local;sectors.Add(basic);continue;}
            var calm=variants["calm"];bool has=variants.ContainsKey(local);var chosen=Pick(id,local,local=="dark"?basinMask:0,variants);
            // Do not preserve an absent collision field from the old beta.
            // Every chosen state supplies its complete authored local masks.
            var sector=(JsonObject)chosen.DeepClone();
            foreach(string k in new[]{"id","origin","size","regionId","name","atlasUv","technical"})
                sector[k]=original[k]?.DeepClone();
            sector["bakedClimate"]=has&&local!="calm";sector["climateKey"]=local;
            sector.Remove("routes");sector.Remove("arrival");
            var ds=chosen["discoveries"]?.AsArray()??new JsonArray();
            sector["discoveries"]=new JsonArray(ds.Where(d=>d!["climate"]!.GetValue<string>()==local).Select(d=>d!.DeepClone()).ToArray());
            if(id=="canopy"&&calm["arrival"] is {} localArrival)
                world["arrival"]=Point(Pos(original["origin"])+Pos(localArrival));
            sectors.Add(sector);
            var origin=Pos(original["origin"]);
            var active=(chosen["routes"]?.AsArray()??new JsonArray()).Select(r=>r!.AsObject()).ToDictionary(r=>RouteId(id,Str(r,"id")));
            foreach(var r in active.Values)routes.Add(GlobalRoute(r,id,origin));
            var known=new HashSet<string>(active.Keys,StringComparer.Ordinal);
            foreach(var variant in id=="basin"?variants.Values.Concat(basinNight.Values):variants.Values)
                foreach(var r in variant["routes"]?.AsArray()??new JsonArray())
                {
                    var obj=r!.AsObject();string key=RouteId(id,Str(obj,"id"));
                    if(known.Add(key))routes.Add(GlobalRoute(obj,id,origin,"Closed"));
                }
        }
        var links=world["links"]?.AsArray()??new JsonArray();
        Traversals.Resolve(state,held,sectors,routes,links);
        world["sectors"]=sectors;world["routes"]=routes;
        using var doc=JsonDocument.Parse(world.ToJsonString());
        var terrain=new NoOoluthTerrain(doc.RootElement);
        if(!mixed)cache[cacheKey]=terrain;return terrain;
    }
}
