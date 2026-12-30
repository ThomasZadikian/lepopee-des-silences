using Godot;

// Only advertise actual authored, currently traversable connections. Never
// mark a prospective seasonal crossing or a guarded/hidden exit.
public partial class NoOoluth
{
    ExplorationPassageMarker? forestHotelDoor,forestLabDoor;
    readonly Dictionary<(string From,string To), (ExplorationPassageMarker Out,ExplorationPassageMarker Back)> forestPassageMarkers=[];
    float passageProbe;
    readonly HashSet<(string From,string To)> openPassageCues=[];
    NoOoluthTerrain? markedTerrain;
    bool lastGuard,lastIvy,lastSleeper;

    ExplorationPassageMarker ForestMarker(string name,Vector2 at,Vector2 threshold)
        =>new(world,name,at,threshold,reduced,NoOoluthScenery.ActorDepth(GroundAt(at))-1);
    void LayoutForestPassages(float dt)
    {
        forestHotelDoor??=ForestMarker("Hotel",NoOoluthHotelLayout.CityDoor+Vector2.Down*18,NoOoluthHotelLayout.CityDoor);
        forestLabDoor??=ForestMarker("Laboratoire",NoOoluthLabLocation.DoorFoot+Vector2.Down*18,NoOoluthLabLocation.DoorFoot);
        bool free=CanExplore&&!arts.IsOpen&&Height==NoOoluthTerrain.Ground;
        bool NearbyDoor(ExplorationPassageMarker cue,float radius)=>cue.Node.Position.DistanceTo(Foot)<1000&&
            terrain.Can(cue.Node.Position)&&terrain.Can(cue.Threshold)&&cue.Node.Position.DistanceTo(cue.Threshold)<radius;
        forestHotelDoor.Update(clock,free&&regionId=="city"&&NearbyDoor(forestHotelDoor,85));
        forestLabDoor.Update(clock,free&&TownActive&&NearbyDoor(forestLabDoor,68));

        passageProbe-=dt;
        bool rebuilt=markedTerrain!=terrain||lastGuard!=terrain.CityExitGuardsEnabled||
            lastIvy!=terrain.StoryBarriersEnabled||lastSleeper!=terrain.SleepingAnimalEnabled;
        if(rebuilt)
        {
            markedTerrain=terrain;lastGuard=terrain.CityExitGuardsEnabled;
            lastIvy=terrain.StoryBarriersEnabled;lastSleeper=terrain.SleepingAnimalEnabled;
            openPassageCues.Clear();
        }
        if(rebuilt||passageProbe<=0)
        {
            passageProbe=.30f;openPassageCues.Clear();
            if(free)
            foreach(var c in terrain.Connections)
            {
                if(Math.Min(c.Start.DistanceSquaredTo(Foot),c.End.DistanceSquaredTo(Foot))>1050*1050)continue;
                // The exact same swept segment as continuous traversal,
                // including the current weather, story locks and city guards.
                if(!terrain.Can(c.Start)||!terrain.Can(c.End)||
                    !terrain.Segment(GroundAt(c.Start),c.End,out var reached)||reached.Height!=NoOoluthTerrain.Ground)continue;
                var key=(c.From,c.To);
                openPassageCues.Add(key);
                if(forestPassageMarkers.ContainsKey(key))continue;
                forestPassageMarkers[key]=(ForestMarker(c.From+"_vers_"+c.To,c.Start,c.Start.MoveToward(c.End,18)),
                    ForestMarker(c.To+"_vers_"+c.From,c.End,c.End.MoveToward(c.Start,18)));
            }
        }
        foreach(var (key,pair) in forestPassageMarkers)
        {
            // Show one arrow on the existing approach, never both opposite
            // arrows in the same patch or markers through undiscovered fog.
            bool available=free&&openPassageCues.Contains(key);
            bool outbound=pair.Out.Node.Position.DistanceSquaredTo(Foot)<=pair.Back.Node.Position.DistanceSquaredTo(Foot);
            pair.Out.Update(clock,available&&outbound&&cartography.IsObserved(pair.Out.Node.Position));
            pair.Back.Update(clock,available&&!outbound&&cartography.IsObserved(pair.Back.Node.Position));
        }
    }
}

internal sealed partial class NoOoluthHotel
{
    ExplorationPassageMarker[] hotelPassages=[];
    void MountHotelPassages()
    {
        // Use the canonical floor, not a transient resident's footprint.
        // The actual trigger remains NearExit/NearStair in the live controller.
        var passGrid=NoOoluthHotelLayout.Grid(Floor);
        var at=Floor==0?NoOoluthHotelLayout.GroundStairs:NoOoluthHotelLayout.UpperStairs;
        var start=Floor==0?NoOoluthHotelLayout.Entry:NoOoluthHotelLayout.UpperStairs+Vector2.Down*84;
        var cues=new List<ExplorationPassageMarker>{
            new(layers[5],"Escalier",start,at,passGrid,reduced,radius:Floor==0?28:12)};
        if(Floor==0)cues.Add(new(layers[5],"Cite",NoOoluthHotelLayout.Entry,NoOoluthHotelLayout.Exit,passGrid,reduced,radius:30));
        hotelPassages=cues.ToArray();
        foreach(var cue in hotelPassages)cue.Update(elapsed,true);
    }
    void LayoutHotelPassages(bool input)
    {
        foreach(var cue in hotelPassages)cue.Update(elapsed,input&&!Sleeping&&!CurrencyBusy);
    }
}

internal sealed partial class NoOoluthLab
{
    ExplorationPassageMarker[] laboratoryPassages=[];
    void MountLaboratoryPassages()
    {
        var passGrid=NoOoluthLabLayout.Grid(Floor);
        var start=Floor==0?NoOoluthLabLayout.Entry:NoOoluthLabLayout.Passages.First(p=>p.To==Floor).Arrival;
        laboratoryPassages=NoOoluthLabLayout.Passages.Where(p=>p.From==Floor).Select(p=>
            new ExplorationPassageMarker(layers[5],p.To<0?"Cite":"Niveau"+p.To,start,p.At,passGrid,reduced,
                radius:p.To<0?18:22)).ToArray();
        foreach(var cue in laboratoryPassages)cue.Update(elapsed,true);
    }
    void LayoutLaboratoryPassages(bool input)
    {
        foreach(var cue in laboratoryPassages)cue.Update(elapsed,input&&briefing.Count==0);
    }
}
