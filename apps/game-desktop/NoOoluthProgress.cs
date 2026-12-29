// Persisted exploration knowledge, independent of streamed sectors, labels,
// rendering and future climate/scenario. Coordinates remain in Snapshot.X/Y.
internal sealed class NoOoluthProgress
{
    internal const int Version=6; // v1–v3 migrate to the canonical arrival scene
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
        string? PendingClimate=null,string[]? HeldSectors=null,int AstralHour=0,float AstralSeconds=0,int HotelFloor=-1,float HotelX=0,float HotelY=0,int LabFloor=-1,float LabX=0,float LabY=0,int SeasonDay=1,float SeasonElapsed=0,
        string? LatestObservation=null,TrailPin? Pin=null);
    internal sealed record TrailPin(string Id,string Climate);
    internal TrailPin? Pin {get;private set;}
    internal string? LatestObservation {get;private set;}
    internal void RememberObservation(string id)
    {
        if(!ValidEventId(id))throw new ArgumentException(nameof(id));
        climateDiscoveries.Add(id);LatestObservation=id;
    }
    internal void PinTrail(string? id)
    {
        if(id!=null&&(!CityLabBriefed||!ValidEventId(id)))throw new InvalidOperationException("Piste indisponible.");
        Pin=id==null?null:new(id,Climate);
    }
    readonly HashSet<string> discoveredRegions=new(StringComparer.Ordinal){ArrivalRegion};
    readonly HashSet<int> exploredCells=[];
    readonly List<EventState> events=[];
    readonly HashSet<string> climateDiscoveries=new(StringComparer.Ordinal),knownClimateRoutes=new(StringComparer.Ordinal);
    internal string Climate {get;private set;}="calm";
    internal int BasinNightMask {get;private set;}
    internal string? PendingClimate {get;private set;}
    internal string[] HeldSectors {get;private set;}=[];
    internal int SeasonDay {get;private set;}=1;
    internal float SeasonElapsed {get;private set;}
    internal void RememberSeason(int day,float elapsed)
    {if(!NoOoluthSeasonClock.Valid(day,elapsed))throw new InvalidDataException("Journée de No’Ooluth invalide.");SeasonDay=day;SeasonElapsed=elapsed;}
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
    internal int HotelFloor {get;private set;}=-1;
    internal Godot.Vector2 HotelFoot {get;private set;}
    internal void RememberHotel(int floor,Godot.Vector2 foot){if(floor!=-1&&!NoOoluthHotelLayout.Can(floor,foot))throw new InvalidDataException("Position hôtel invalide.");HotelFloor=floor;HotelFoot=floor<0?Godot.Vector2.Zero:foot;}
    internal int LabFloor {get;private set;}=-1;
    internal Godot.Vector2 LabFoot {get;private set;}
    internal void RememberLab(int floor,Godot.Vector2 foot){if(floor!=-1&&!NoOoluthLabLayout.Can(floor,foot))throw new InvalidDataException("Position laboratoire invalide.");LabFloor=floor;LabFoot=floor<0?Godot.Vector2.Zero:foot;}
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
    internal int CityArrivalStep=>events.FirstOrDefault(e=>e.Id=="city-arrival"&&e.Scope==EventScope.Local)?.Step??0;
    internal void RememberCityArrival(int step)
    {
        if(step is <1 or >2||step<CityArrivalStep)throw new InvalidDataException("Progression de la cité invalide.");
        events.RemoveAll(e=>e.Id=="city-arrival"&&e.Scope==EventScope.Local);
        events.Add(new("city-arrival",EventScope.Local,step,step==2));
    }
    internal bool HotelNightAccepted=>events.Any(e=>e.Id=="hotel-night"&&e.Step>=1);
    internal bool HotelDreamPending=>events.Any(e=>e.Id=="hotel-night"&&e.Step>=2&&!e.Resolved);
    internal bool MinaDreamDuelFinished=>events.Any(e=>e.Id=="hotel-night"&&e.Step>=3);
    [Flags] internal enum Trace { Scale=1, Bark=2, Spiral=4, Reed=8 }
    [Flags] internal enum Station
    {
        WestFirst=1, EastFirst=2, Plate=4, Fissure=8, Lift=16, Veil=32, Breath=64, Repaired=128, Reported=256
    }
    const string StationEvent="massif-station";
    internal Station Draft=>(Station)(events.FirstOrDefault(e=>e.Id==StationEvent)?.Step??0);
    internal static bool CanTune(Station s)=>s.HasFlag(Station.Plate)&&(s&(Station.Fissure|Station.Lift))!=0;
    static bool ValidStation(Station s)
    {
        const Station flank=Station.EastFirst|Station.WestFirst;
        const Station all=flank|Station.Plate|Station.Fissure|Station.Lift|Station.Veil|Station.Breath|Station.Repaired|Station.Reported;
        return s!=0&&(s&~all)==0&&(s&flank)!=flank&&
            ((s&(Station.Fissure|Station.Lift|Station.Breath))==0||(s&flank)!=0)&&
            (!s.HasFlag(Station.Veil)||s.HasFlag(Station.Fissure))&&
            (!s.HasFlag(Station.Repaired)||CanTune(s))&&(!s.HasFlag(Station.Reported)||s.HasFlag(Station.Repaired));
    }
    internal bool ReadStation(Station mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark))return false;
        var next=Draft|mark;
        if(!ValidStation(next)||next==Draft)return false;
        events.RemoveAll(e=>e.Id==StationEvent);
        events.Add(new(StationEvent,EventScope.Regional,(int)next,next.HasFlag(Station.Reported)));
        return true;
    }
    [Flags] internal enum Bell { Striker=1, Below=2, Above=4, Weaver=8, Terrace=16, Ravine=32, Fibres=64, Held=128, Fled=256 }
    const string BellEvent="roots-bell";
    internal const Bell Answer=Bell.Striker|Bell.Below|Bell.Above|Bell.Weaver;
    internal Bell Knocks=>(Bell)(events.FirstOrDefault(e=>e.Id==BellEvent)?.Step??0);
    static bool ValidBell(Bell marks)=>marks!=0&&(marks&~(Answer|Bell.Terrace|Bell.Ravine|Bell.Fibres|Bell.Held|Bell.Fled))==0&&
        (!marks.HasFlag(Bell.Held)||marks.HasFlag(Bell.Weaver))&&
        (!marks.HasFlag(Bell.Fibres)||(marks&(Bell.Below|Bell.Above|Bell.Ravine))!=0);
    internal bool Hear(Bell marks)
    {
        var next=Knocks|marks;
        if(!CityLabBriefed||!ValidBell(next)||next==Knocks)return false;
        events.RemoveAll(e=>e.Id==BellEvent);
        events.Add(new(BellEvent,EventScope.Regional,(int)next,next.HasFlag(Answer)));
        return true;
    }
    [Flags] internal enum Grove { Pollen=1, Wave=2, Thicket=4, Clearing=8 }
    const string GroveEvent="red-membranes";
    internal const Grove Harvest=Grove.Pollen|Grove.Wave|Grove.Thicket|Grove.Clearing;
    internal Grove Folds=>(Grove)(events.FirstOrDefault(e=>e.Id==GroveEvent)?.Step??0);
    internal bool ObserveGrove(Grove mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||Folds.HasFlag(mark))return false;
        var next=Folds|mark;
        events.RemoveAll(e=>e.Id==GroveEvent);
        events.Add(new(GroveEvent,EventScope.Regional,(int)next,next==Harvest));
        return true;
    }
    [Flags] internal enum Survey { Alignment=1, Plateau=2, Antlers=4, Grove=8, Fossil=16 }
    const string SurveyEvent="crags-survey";
    internal Survey SurveyMarks=>(Survey)(events.FirstOrDefault(e=>e.Id==SurveyEvent)?.Step??0);
    static bool Explained(Survey marks)=>marks.HasFlag(Survey.Alignment|Survey.Plateau)&&
        (marks&(Survey.Antlers|Survey.Grove))!=0;
    internal bool ForestExplained=>Explained(SurveyMarks);
    internal bool SurveySite(Survey mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||SurveyMarks.HasFlag(mark)||
           mark==Survey.Antlers&&!SurveyMarks.HasFlag(Survey.Alignment))return false;
        var next=SurveyMarks|mark;
        events.RemoveAll(e=>e.Id==SurveyEvent);
        events.Add(new(SurveyEvent,EventScope.Regional,(int)next,Explained(next)));
        return true;
    }

    [Flags] internal enum Track { Roof=1, Pool=2, Fork=4, Banks=8, Thorns=16 }
    const string CalfEvent="oreane-tracks";
    internal const Track Crossing=Track.Roof|Track.Pool|Track.Fork|Track.Banks;
    EventState? CalfTrail=>events.FirstOrDefault(e=>e.Id==CalfEvent);
    internal Track Tracks=>(Track)(CalfTrail?.Step??0);
    internal bool DrawingRead=>CalfTrail?.Resolved==true;
    internal bool TraceCalf(Track mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark))return false;
        var next=Tracks|mark;
        // Only a second look at the drawing, or reaching it last from D1, resolves the scene.
        bool understood=DrawingRead||mark==Track.Roof&&next.HasFlag(Crossing);
        if(next==Tracks&&understood==DrawingRead)return false;
        events.RemoveAll(e=>e.Id==CalfEvent);
        events.Add(new(CalfEvent,EventScope.Regional,(int)next,understood));
        return true;
    }
    internal bool HunterGone=>events.Any(e=>e.Id=="marsh-hunter"&&e.Resolved);
    internal bool MoltRead=>events.Any(e=>e.Id=="marsh-nest"&&e.Resolved);
    internal void RememberMarsh(bool victory)
    {
        if(!CityLabBriefed)throw new InvalidOperationException("Marécage avant le briefing.");
        if(victory?HunterGone:MoltRead)return;
        events.Add(new(victory?"marsh-hunter":"marsh-nest",EventScope.Local,1,true));
    }
    [Flags] internal enum FieldStudy { Gauge=1, Chalk=2, Leaf=4 }
    const string StudyEvent="keepers-fieldbook";
    internal const FieldStudy LeafPair=FieldStudy.Chalk|FieldStudy.Leaf;
    internal FieldStudy Studies=>(FieldStudy)(events.FirstOrDefault(e=>e.Id==StudyEvent)?.Step??0);
    internal bool RecordStudy(FieldStudy mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||Studies.HasFlag(mark))return false;
        var next=Studies|mark;
        events.RemoveAll(e=>e.Id==StudyEvent);
        events.Add(new(StudyEvent,EventScope.Regional,(int)next,next==(LeafPair|FieldStudy.Gauge)));
        return true;
    }

    [Flags] internal enum Convoy { Wake=1, Cleft=2, Wings=4 }
    const Convoy Migration=Convoy.Wake|Convoy.Cleft|Convoy.Wings;
    const string ConvoyEvent="newt-convoy";
    internal Convoy ConvoyNotes=>(Convoy)(events.FirstOrDefault(e=>e.Id==ConvoyEvent)?.Step??0);
    internal bool ConvoyKnown=>ConvoyNotes==Migration;
    internal bool NurserySeen=>climateDiscoveries.Contains("basin-night-nursery");
    internal bool RecognizedYoung=>ConvoyKnown&&NurserySeen;
    internal bool ObserveConvoy(Convoy mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||ConvoyNotes.HasFlag(mark))return false;
        var next=ConvoyNotes|mark;
        events.RemoveAll(e=>e.Id==ConvoyEvent);
        events.Add(new(ConvoyEvent,EventScope.Regional,(int)next,next==Migration));
        return true;
    }

    [Flags] internal enum Gallery { Mooring=1, Drift=2, Outlook=4, Steps=8, Compared=16 }
    const string GalleryEvent="low-galleries";
    internal Gallery GalleryNotes=>(Gallery)(events.FirstOrDefault(e=>e.Id==GalleryEvent)?.Step??0);
    static bool GalleryReady(Gallery notes,bool plate)=>
        notes.HasFlag(Gallery.Mooring|Gallery.Drift|Gallery.Outlook)&&(plate||notes.HasFlag(Gallery.Steps));
    internal bool CanTraceGalleries=>GalleryReady(GalleryNotes,Draft.HasFlag(Station.Plate));
    internal bool ReadGallery(Gallery mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||GalleryNotes.HasFlag(mark)||
            mark==Gallery.Compared&&!CanTraceGalleries)return false;
        var next=GalleryNotes|mark;
        events.RemoveAll(e=>e.Id==GalleryEvent);
        events.Add(new(GalleryEvent,EventScope.Regional,(int)next,next.HasFlag(Gallery.Compared)));
        return true;
    }

    // Expedition rubbings complement the two local investigations, in either order.
    [Flags] internal enum Sea { Rift=1, Stair=2, Matched=4 }
    const string SeaEvent="sea-rubbing";
    internal Sea Rubbings=>(Sea)(events.FirstOrDefault(e=>e.Id==SeaEvent)?.Step??0);
    internal bool SeaMatched=>Rubbings.HasFlag(Sea.Matched);
    internal bool HasShoreLayer=>ShoreKnown||SeaMatched;
    static bool HasSeaSamples(IEnumerable<EventState> history)=>
        history.Any(e=>e is {Id:SurveyEvent}&&((Survey)e.Step).HasFlag(Survey.Fossil))&&
        history.Any(e=>e is {Id:ShoreEvent}&&((Trace)e.Step).HasFlag(Trace.Scale|Trace.Spiral));
    internal bool CanCompareSea=>Rubbings.HasFlag(Sea.Rift|Sea.Stair)&&HasSeaSamples(events);
    internal bool ReadSea(Sea mark)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||Rubbings.HasFlag(mark)||mark==Sea.Matched&&!CanCompareSea)return false;
        var next=Rubbings|mark;
        events.RemoveAll(e=>e.Id==SeaEvent);
        events.Add(new(SeaEvent,EventScope.Regional,(int)next,next.HasFlag(Sea.Matched)));
        return true;
    }
    const string ShoreEvent="old-shore";
    internal Trace Shore=>(Trace)(events.FirstOrDefault(e=>e.Id==ShoreEvent)?.Step??0);
    static bool Aligned(Trace marks)=>(marks&(Trace.Scale|Trace.Spiral))==(Trace.Scale|Trace.Spiral)
        &&(marks&(Trace.Bark|Trace.Reed))!=0;
    internal bool ShoreKnown=>Aligned(Shore);
    internal bool CopyShore(Trace mark,NativePrologueInventory bag)
    {
        if(!CityLabBriefed||!Enum.IsDefined(mark)||Shore.HasFlag(mark))return false;
        var next=Shore|mark;
        bool reward=!ShoreKnown&&Aligned(next);
        if(reward)bag.GrantForestReward("alt-isolante");
        events.RemoveAll(e=>e.Id==ShoreEvent);
        events.Add(new(ShoreEvent,EventScope.Regional,(int)next,Aligned(next)));
        return reward;
    }
    internal bool CityLabBriefed=>events.Any(e=>e.Id=="city-lab-briefing"&&e.Scope==EventScope.Local&&e.Resolved);
    // Future laboratory scene is the single authority for releasing guards.
    internal void RememberCityLabBriefing(){if(!MinaDreamWakeFinished)throw new InvalidOperationException("Laboratoire avant le réveil.");if(!CityLabBriefed)events.Add(new("city-lab-briefing",EventScope.Local,1,true));}
    internal bool MinaDreamWakeFinished=>events.Any(e=>e.Id=="hotel-night"&&e.Step>=4&&e.Resolved);
    internal void RememberMinaDreamWake(){if(!MinaDreamDuelFinished)throw new InvalidOperationException("Réveil avant le duel.");events.RemoveAll(e=>e.Id=="hotel-night"&&e.Scope==EventScope.Local);events.Add(new("hotel-night",EventScope.Local,4,true));}
    internal void RememberMinaDreamDuel(){events.RemoveAll(e=>e.Id=="hotel-night"&&e.Scope==EventScope.Local);events.Add(new("hotel-night",EventScope.Local,3,false));}
    internal void RememberHotelNight(bool blackout)
    {events.RemoveAll(e=>e.Id=="hotel-night"&&e.Scope==EventScope.Local);events.Add(new("hotel-night",EventScope.Local,blackout?2:1,false));}
    internal bool HotelCurrencyExplained=>events.Any(e=>e.Id=="hotel-currency-intro"&&e.Resolved);
    internal void RememberHotelCurrencyLesson(){if(!HotelCurrencyExplained)events.Add(new("hotel-currency-intro",EventScope.Local,1,true));}
    internal bool HotelDialogueSeen(int id)=>events.Any(e=>e.Id==NoOoluthHotelConversations.EventKey(id)&&e.Resolved);
    internal void RememberHotelDialogue(int id)
    {
        string key=NoOoluthHotelConversations.EventKey(id);
        if(HotelDialogueSeen(id))return;
        events.RemoveAll(e=>e.Id==key&&e.Scope==EventScope.Local);
        events.Add(new(key,EventScope.Local,1,true));
    }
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
        Climate,climateDiscoveries.Order(StringComparer.Ordinal).ToArray(),knownClimateRoutes.Order(StringComparer.Ordinal).ToArray(),OpeningComplete,HizumiMissing,BasinNightMask,PendingClimate,HeldSectors,AstralHour,AstralSeconds,HotelFloor,HotelFoot.X,HotelFoot.Y,LabFloor,LabFoot.X,LabFoot.Y,SeasonDay,SeasonElapsed,LatestObservation,Pin);

    internal static bool Valid(Snapshot? snapshot)
    {
        if(snapshot is not {Version:1 or 2 or 3 or 4 or 5 or Version,DiscoveredRegions:not null}||!Regions.Contains(snapshot.RegionId)||!Layers.Contains(snapshot.Layer))return false;
        var discovered=snapshot.DiscoveredRegions;var cells=snapshot.ExploredCells??[];var events=snapshot.Events??[];
        var facts=snapshot.ClimateDiscoveries??[];var routes=snapshot.KnownClimateRoutes??[];
        var held=snapshot.HeldSectors??[];
        const int allStudies=(int)(LeafPair|FieldStudy.Gauge);
        if(events.Any(e=>e is {Id:StudyEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >allStudies||
            e.Resolved!=(e.Step==allStudies)||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:ConvoyEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >(int)Migration||
            e.Resolved!=((Convoy)e.Step==Migration)||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:GalleryEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >31||
            e.Resolved!=((Gallery)e.Step).HasFlag(Gallery.Compared)||
            e.Resolved&&!GalleryReady((Gallery)e.Step,events.Any(s=>s is {Id:StationEvent}&&((Station)s.Step).HasFlag(Station.Plate)))||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:SeaEvent}&&(e.Scope!=EventScope.Regional||e.Step is not (1 or 2 or 3 or 7)||
            e.Resolved!=(e.Step==7)||e.Resolved&&!HasSeaSamples(events)||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:StationEvent}&&(e.Scope!=EventScope.Regional||!ValidStation((Station)e.Step)||
            e.Resolved!=((Station)e.Step).HasFlag(Station.Reported)||!events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:BellEvent}&&(e.Scope!=EventScope.Regional||!ValidBell((Bell)e.Step)||
            e.Resolved!=((Bell)e.Step).HasFlag(Answer)||!events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:GroveEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >15||
            e.Resolved!=((Grove)e.Step==Harvest)||!events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:SurveyEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >31||
            ((Survey)e.Step).HasFlag(Survey.Antlers)&&!((Survey)e.Step).HasFlag(Survey.Alignment)||
            e.Resolved!=Explained((Survey)e.Step)||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:CalfEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >31||
            e.Resolved&&!((Track)e.Step).HasFlag(Crossing)||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:"marsh-hunter" or "marsh-nest"}&&
            (e is not {Scope:EventScope.Local,Step:1,Resolved:true}||
            !events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(events.Any(e=>e is {Id:ShoreEvent}&&(e.Scope!=EventScope.Regional||e.Step is <1 or >15||
           e.Resolved!=Aligned((Trace)e.Step)||!events.Any(b=>b is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true}))))return false;
        if(snapshot.LatestObservation is {} last&&!facts.Contains(last))return false;
        if(snapshot.Pin is {} pin&&(!ValidEventId(pin.Id)||!Climates.Contains(pin.Climate)||
           !events.Any(e=>e is {Id:"city-lab-briefing",Scope:EventScope.Local,Resolved:true})))return false;
        if(!NoOoluthAstronomy.Valid(snapshot.AstralHour,snapshot.AstralSeconds)||!NoOoluthSeasonClock.Valid(snapshot.SeasonDay,snapshot.SeasonElapsed))return false;
        if(snapshot.HotelFloor!=-1&&(snapshot.Version<6||snapshot.RegionId!="city"||!NoOoluthHotelLayout.Can(snapshot.HotelFloor,new(snapshot.HotelX,snapshot.HotelY))))return false;
        if(snapshot.LabFloor!=-1&&(snapshot.Version<6||snapshot.RegionId!="city"||snapshot.HotelFloor!=-1||!events.Any(e=>e.Id=="hotel-night"&&e.Step>=4&&e.Resolved)||!NoOoluthLabLayout.Can(snapshot.LabFloor,new(snapshot.LabX,snapshot.LabY))))return false;
        if(snapshot.PendingClimate is {} pending ? snapshot.Version<5||!Climates.Contains(pending)||pending==(snapshot.Climate??"calm")||held.Length is <1 or >8||!held.All(ValidEventId)||held.Distinct(StringComparer.Ordinal).Count()!=held.Length : held.Length!=0)return false;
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
        result.RememberAstronomy(snapshot.AstralHour,snapshot.AstralSeconds);result.RememberSeason(snapshot.SeasonDay,snapshot.SeasonElapsed);
        if(snapshot.PendingClimate is {} pending)result.DeferClimate(pending,snapshot.HeldSectors??[]);
        result.RememberHotel(snapshot.HotelFloor,new(snapshot.HotelX,snapshot.HotelY));result.RememberLab(snapshot.LabFloor,new(snapshot.LabX,snapshot.LabY));
        result.OpeningComplete=snapshot.OpeningComplete;result.HizumiMissing=snapshot.HizumiMissing;
        result.LatestObservation=snapshot.LatestObservation;result.Pin=snapshot.Pin;
        result.RememberClimateFacts(snapshot.ClimateDiscoveries??[],snapshot.KnownClimateRoutes??[]);
        return result;
    }
    internal static bool Equivalent(Snapshot? a,Snapshot? b)=>a is null||b is null?a is null&&b is null:
        a.Pin==b.Pin&&a.LatestObservation==b.LatestObservation&&a.Version==b.Version&&a.RegionId==b.RegionId&&a.Layer==b.Layer&&
        a.DiscoveredRegions.ToHashSet(StringComparer.Ordinal).SetEquals(b.DiscoveredRegions)&&
        (a.ExploredCells??[]).ToHashSet().SetEquals(b.ExploredCells??[])&&
        (a.Events??[]).ToHashSet().SetEquals(b.Events??[])&&
        (a.Climate??"calm")== (b.Climate??"calm")&&
        (a.ClimateDiscoveries??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.ClimateDiscoveries??[])&&
        (a.KnownClimateRoutes??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.KnownClimateRoutes??[])&&
        a.OpeningComplete==b.OpeningComplete&&a.HizumiMissing==b.HizumiMissing&&a.BasinNightMask==b.BasinNightMask&&a.PendingClimate==b.PendingClimate&&a.AstralHour==b.AstralHour&&a.AstralSeconds==b.AstralSeconds&&a.HotelFloor==b.HotelFloor&&a.HotelX==b.HotelX&&a.HotelY==b.HotelY&&a.LabFloor==b.LabFloor&&a.LabX==b.LabX&&a.LabY==b.LabY&&a.SeasonDay==b.SeasonDay&&a.SeasonElapsed==b.SeasonElapsed&&
        (a.HeldSectors??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.HeldSectors??[]);
    // Provisional names can be changed without changing any saved ID.
    internal static string RegionName(string id)=>id switch
    {
        "canopy"=>"Canopée des origines","marsh"=>"Marais de verre","crags"=>"Crêtes fossiles",
        "red"=>"Bosquet écarlate","roots"=>"Mer des racines","massif"=>"Cercle de la montagne","city"=>"Cité en creux",_=>"No’Ooluth"
    };
}
