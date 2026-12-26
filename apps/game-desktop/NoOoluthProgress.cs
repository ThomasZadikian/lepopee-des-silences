// Persisted exploration knowledge, independent of streamed sectors, labels,
// rendering and future climate/scenario. Coordinates remain in Snapshot.X/Y.
internal sealed class NoOoluthProgress
{
    internal const int Version=5; // v1–v3 migrate to the canonical arrival scene
    internal const string ArrivalRegion="canopy", ArrivalLayer="ground";
    internal const int FogColumns=64,FogRows=48,FogCellCount=FogColumns*FogRows;
    static readonly HashSet<string> Regions=new(["canopy","marsh","crags","red","roots","massif","city"],StringComparer.Ordinal);
    static readonly HashSet<string> Layers=new(["ground","upper"],StringComparer.Ordinal);

    // Event state is only a storage contract for future authored content. No
    // local/regional event is seeded or revealed by entering the forest.
    internal enum EventScope { Local, Regional }
    internal sealed record EventState(string Id,EventScope Scope,int Step,bool Resolved);
    internal sealed record Snapshot(int Version,string RegionId,string Layer,string[] DiscoveredRegions,
        int[]? ExploredCells=null,EventState[]? Events=null,string? Climate=null,
        string[]? ClimateDiscoveries=null,string[]? KnownClimateRoutes=null,
        bool OpeningComplete=false,bool HizumiMissing=false,int BasinNightMask=0,
        string? PendingClimate=null,string[]? HeldSectors=null,int AstralHour=0,float AstralSeconds=0);
    readonly HashSet<string> discoveredRegions=new(StringComparer.Ordinal){ArrivalRegion};
    readonly HashSet<int> exploredCells=[];
    readonly List<EventState> events=[];
    readonly HashSet<string> climateDiscoveries=new(StringComparer.Ordinal),knownClimateRoutes=new(StringComparer.Ordinal);
    internal string Climate {get;private set;}="calm";
    internal int BasinNightMask {get;private set;}
    internal string? PendingClimate {get;private set;}
    internal string[] HeldSectors {get;private set;}=[];
    internal int AstralHour {get;private set;}
    internal float AstralSeconds {get;private set;}
    internal void RememberAstronomy(int hour,float seconds)
    {if(!NoOoluthAstronomy.Valid(hour,seconds))throw new InvalidDataException("Horloge de No’Ooluth invalide.");AstralHour=hour;AstralSeconds=seconds;}
    internal void DeferClimate(string target,IEnumerable<string> held)
    {
        var ids=held.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if(!Climates.Contains(target)||target==Climate||ids.Length is <1 or >8||!ids.All(ValidEventId))throw new InvalidDataException("Transition climatique invalide.");
        PendingClimate=target;HeldSectors=ids;
    }
    internal void RememberBasinNight(int mask)
    {
        if(Climate!="dark"||mask is <0 or >3)throw new ArgumentOutOfRangeException(nameof(mask));
        BasinNightMask=mask;
    }
    internal bool OpeningComplete {get;private set;}
    internal bool HizumiMissing {get;private set;}
    internal bool FinishOpening()
    {
        if(OpeningComplete)return false;
        OpeningComplete=true;HizumiMissing=true;return true;
    }
    internal IReadOnlyCollection<string> ClimateDiscoveries=>climateDiscoveries;
    internal IReadOnlyCollection<string> KnownClimateRoutes=>knownClimateRoutes;
    static readonly HashSet<string> Climates=new(["calm","frost","dry","storm","dark","transition"],StringComparer.Ordinal);
    internal void SetClimate(string climate)
    {
        if(!Climates.Contains(climate))throw new ArgumentOutOfRangeException(nameof(climate));
        Climate=climate;PendingClimate=null;HeldSectors=[];
        if(climate!="dark")BasinNightMask=0;
    }
    internal void RememberClimateFacts(IEnumerable<string> discoveries,IEnumerable<string> routes)
    {
        climateDiscoveries.UnionWith(discoveries);knownClimateRoutes.UnionWith(routes);
    }
    internal string RegionId {get;private set;}=ArrivalRegion;
    internal string Layer {get;private set;}=ArrivalLayer;
    internal IReadOnlyCollection<string> DiscoveredRegions=>discoveredRegions;
    internal IReadOnlyCollection<int> ExploredCells=>exploredCells;
    internal IReadOnlyCollection<EventState> Events=>events;
    internal bool EnterRegion(string regionId,string layer)
    {
        if(!Regions.Contains(regionId)||!Layers.Contains(layer))throw new ArgumentOutOfRangeException(nameof(regionId),"Région ou appui de No’Ooluth inconnu.");
        bool changed=RegionId!=regionId||Layer!=layer;
        RegionId=regionId;Layer=layer;
        return discoveredRegions.Add(regionId)||changed;
    }
    internal bool RevealCells(IEnumerable<int> cells)
    {
        var additions=cells.ToArray();
        if(additions.Any(cell=>cell<0||cell>=FogCellCount))throw new ArgumentOutOfRangeException(nameof(cells),"Cellule de carte inconnue.");
        int before=exploredCells.Count;
        exploredCells.UnionWith(additions);
        return exploredCells.Count!=before;
    }
    internal Snapshot Export()=>new(Version,RegionId,Layer,discoveredRegions.Order(StringComparer.Ordinal).ToArray(),
        exploredCells.Order().ToArray(),events.OrderBy(e=>e.Scope).ThenBy(e=>e.Id,StringComparer.Ordinal).ToArray(),
        Climate,climateDiscoveries.Order(StringComparer.Ordinal).ToArray(),knownClimateRoutes.Order(StringComparer.Ordinal).ToArray(),OpeningComplete,HizumiMissing,BasinNightMask,PendingClimate,HeldSectors,AstralHour,AstralSeconds);

    internal static bool Valid(Snapshot? snapshot)
    {
        if(snapshot is not {Version:1 or 2 or 3 or 4 or Version,DiscoveredRegions:not null}||!Regions.Contains(snapshot.RegionId)||!Layers.Contains(snapshot.Layer))return false;
        var discovered=snapshot.DiscoveredRegions;var cells=snapshot.ExploredCells??[];var events=snapshot.Events??[];
        var facts=snapshot.ClimateDiscoveries??[];var routes=snapshot.KnownClimateRoutes??[];
        var held=snapshot.HeldSectors??[];
        if(!NoOoluthAstronomy.Valid(snapshot.AstralHour,snapshot.AstralSeconds))return false;
        if(snapshot.PendingClimate is {} pending ? snapshot.Version!=Version||!Climates.Contains(pending)||pending==(snapshot.Climate??"calm")||held.Length is <1 or >8||!held.All(ValidEventId)||held.Distinct(StringComparer.Ordinal).Count()!=held.Length : held.Length!=0)return false;
        return snapshot.BasinNightMask is >=0 and <=3&&(snapshot.BasinNightMask==0||snapshot.Climate=="dark")&&(!snapshot.HizumiMissing||snapshot.OpeningComplete)&&Climates.Contains(snapshot.Climate??"calm")&&facts.Length<=256&&routes.Length<=2048&&
            facts.All(ValidEventId)&&facts.Distinct(StringComparer.Ordinal).Count()==facts.Length&&
            routes.All(ValidEventId)&&routes.Distinct(StringComparer.Ordinal).Count()==routes.Length&&
            discovered.Length is >0 and <=7&&discovered.Contains(ArrivalRegion)&&discovered.Contains(snapshot.RegionId)&&
            discovered.All(Regions.Contains)&&discovered.Distinct(StringComparer.Ordinal).Count()==discovered.Length&&
            cells.Length<=FogCellCount&&cells.All(cell=>cell>=0&&cell<FogCellCount)&&cells.Distinct().Count()==cells.Length&&
            events.Length<=256&&events.All(e=>e!=null&&ValidEventId(e.Id)&&Enum.IsDefined(e.Scope)&&e.Step>=0)&&
            events.Select(e=>(e.Scope,e.Id)).Distinct().Count()==events.Length;
    }
    static bool ValidEventId(string? id)=>id is {Length:>0 and <=96}&&id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_' or '.');
    internal static NoOoluthProgress Restore(Snapshot? snapshot)
    {
        var result=new NoOoluthProgress();
        if(snapshot==null)return result;
        if(!Valid(snapshot))throw new InvalidDataException("Progression de No’Ooluth incompatible.");
        result.RegionId=snapshot.RegionId;result.Layer=snapshot.Layer;
        result.discoveredRegions.UnionWith(snapshot.DiscoveredRegions);
        result.exploredCells.UnionWith(snapshot.ExploredCells??[]);
        result.events.AddRange(snapshot.Events??[]);
        result.SetClimate(snapshot.Climate??"calm");
        result.BasinNightMask=snapshot.BasinNightMask;
        result.RememberAstronomy(snapshot.AstralHour,snapshot.AstralSeconds);
        if(snapshot.PendingClimate is {} pending)result.DeferClimate(pending,snapshot.HeldSectors??[]);
        result.OpeningComplete=snapshot.OpeningComplete;result.HizumiMissing=snapshot.HizumiMissing;
        result.RememberClimateFacts(snapshot.ClimateDiscoveries??[],snapshot.KnownClimateRoutes??[]);
        return result;
    }
    internal static bool Equivalent(Snapshot? a,Snapshot? b)=>a is null||b is null?a is null&&b is null:
        a.Version==b.Version&&a.RegionId==b.RegionId&&a.Layer==b.Layer&&
        a.DiscoveredRegions.ToHashSet(StringComparer.Ordinal).SetEquals(b.DiscoveredRegions)&&
        (a.ExploredCells??[]).ToHashSet().SetEquals(b.ExploredCells??[])&&
        (a.Events??[]).ToHashSet().SetEquals(b.Events??[])&&
        (a.Climate??"calm")== (b.Climate??"calm")&&
        (a.ClimateDiscoveries??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.ClimateDiscoveries??[])&&
        (a.KnownClimateRoutes??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.KnownClimateRoutes??[])&&
        a.OpeningComplete==b.OpeningComplete&&a.HizumiMissing==b.HizumiMissing&&a.BasinNightMask==b.BasinNightMask&&a.PendingClimate==b.PendingClimate&&a.AstralHour==b.AstralHour&&a.AstralSeconds==b.AstralSeconds&&
        (a.HeldSectors??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.HeldSectors??[]);
    // Provisional names can be changed without changing any saved ID.
    internal static string RegionName(string id)=>id switch
    {
        "canopy"=>"Canopée des origines","marsh"=>"Marais de verre","crags"=>"Crêtes fossiles",
        "red"=>"Bosquet écarlate","roots"=>"Mer des racines","massif"=>"Cercle de la montagne","city"=>"Cité en creux",_=>"No’Ooluth"
    };
}
