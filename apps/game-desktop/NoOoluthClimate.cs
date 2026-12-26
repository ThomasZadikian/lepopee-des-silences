using Godot;

// Canonical forest climate controller. In normal play the initial state is
// calm; the future astronomic controller may request a new state through
// QueueRegionalClimate. F8 is a development-only inspection control.
public partial class NoOoluth
{
    NoOoluthRegionalClimate regionalRegistry=null!;
    NoOoluthWeather.Climate currentClimate;
    bool climateDebug;
    string climateHint="F8 · Tester un nouvel état du terrain";
    readonly HashSet<string> climateDiscoveries=[];
    readonly HashSet<string> knownClimateRoutes=[];
    NoOoluthWeather.Climate? pendingClimate;
    NoOoluthTerrain? pendingClimateTerrain;
    static string RegionalStateName(NoOoluthWeather.Climate c)=>c switch
    {
        NoOoluthWeather.Climate.Frost=>"GEL — nouveaux appuis de glace",NoOoluthWeather.Climate.Drought=>"SÉCHERESSE — sols et cavités révélés",
        NoOoluthWeather.Climate.Storm=>"ORAGE — crue et évolution de la flore",NoOoluthWeather.Climate.Darkness=>"OBSCURITÉ — vie nocturne",
        NoOoluthWeather.Climate.Transition=>"TRANSITION — métamorphoses temporaires",_=>"ACCALMIE — terres et faune stables"
    };
    static string ClimateKey(NoOoluthWeather.Climate c)=>c switch
    {
        NoOoluthWeather.Climate.Frost=>"frost",NoOoluthWeather.Climate.Drought=>"dry",
        NoOoluthWeather.Climate.Storm=>"storm",NoOoluthWeather.Climate.Darkness=>"dark",
        NoOoluthWeather.Climate.Transition=>"transition",_=>"calm"
    };
    static NoOoluthWeather.Climate ParseClimate(string key)=>key switch
    {
        "gel" or "frost"=>NoOoluthWeather.Climate.Frost,"sec" or "dry"=>NoOoluthWeather.Climate.Drought,
        "orage" or "storm"=>NoOoluthWeather.Climate.Storm,"obscurite" or "dark"=>NoOoluthWeather.Climate.Darkness,
        "transition"=>NoOoluthWeather.Climate.Transition,_=>NoOoluthWeather.Climate.Calm
    };
    void ConfigureClimate()
    {
        regionalRegistry=new NoOoluthRegionalClimate();
        var args=OS.GetCmdlineUserArgs();
        climateDebug=args.Contains("--developer")||args.Any(a=>a.StartsWith("--noooluth-regional=",StringComparison.Ordinal));
        var flag=args.FirstOrDefault(a=>a.StartsWith("--noooluth-regional=",StringComparison.Ordinal));
        var saved=NativeProfile.Resume is {Scene:"noooluth"} resume?resume.NoOoluth?.Climate:null;
        currentClimate=ParseClimate(saved??flag?.Split('=',2)[1]??ClimateKey(NoOoluthWeather.Preview(args)));
    }
    NoOoluthTerrain LoadClimateTerrain(NoOoluthWeather.Climate c)=>regionalRegistry.Load(ClimateKey(c));
    static void CheckClimate(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    void DrawClimateDebugHud()
    {
        var rect=new Rect2((hud.Size.X-620)/2,hud.Size.Y-82,620,66);
        NativeUi.DrawPanel(hud,rect);
        hud.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(18,25),RegionalStateName(currentClimate),HorizontalAlignment.Center,584,19,NativeUi.Gold);
        hud.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(18,49),climateHint,HorizontalAlignment.Center,584,15,new Color(.89f,.86f,.77f));
    }
    void CycleClimateDebug()
    {
        var next=currentClimate switch
        {
            NoOoluthWeather.Climate.Calm=>NoOoluthWeather.Climate.Frost,
            NoOoluthWeather.Climate.Frost=>NoOoluthWeather.Climate.Drought,
            NoOoluthWeather.Climate.Drought=>NoOoluthWeather.Climate.Storm,
            NoOoluthWeather.Climate.Storm=>NoOoluthWeather.Climate.Darkness,
            NoOoluthWeather.Climate.Darkness=>NoOoluthWeather.Climate.Transition,
            _=>NoOoluthWeather.Climate.Calm
        };
        QueueRegionalClimate(next);
    }
    bool ApplyClimate(NoOoluthWeather.Climate next)
    {
        if(next==currentClimate)return true;
        var target=pendingClimate==next&&pendingClimateTerrain is {} prepared?prepared:LoadClimateTerrain(next);
        if(!target.Can(Foot,Height))
        {
            pendingClimate=next;pendingClimateTerrain=target;
            climateHint="Changement imminent : rejoignez un sol stable";
            hud.QueueRedraw();return false;
        }
        // Keep exactly the same world foot, camera, UI, actor and fog. Only
        // the painted terrain, legal surfaces, and route access change.
        StopMovement();
        hero.GetParent().RemoveChild(hero);
        foreach(var group in scenery.Groups){group.GetParent().RemoveChild(group);group.QueueFree();}
        terrain=target;currentClimate=next;pendingClimate=null;pendingClimateTerrain=null;
        var previous=scenery;
        scenery=new NoOoluthScenery(world,terrain,reduced,currentClimate,regionalWarmTextures);
        previous.TransferRequests(scenery);
        scenery.AddActor(hero);
        regionalWarmTextures.Clear();
        NativeProfile.NoOoluth.SetClimate(ClimateKey(next));
        RefreshClimateMap();
        Layout(0,0);hud.QueueRedraw();Checkpoint();
        GD.Print($"NOOOLUTH_CLIMATE_STATE_OK {ClimateKey(next)} foot={Foot} {Height}");
        return true;
    }
    void ApplyPendingClimate()
    {
        if(CanExplore&&path.Count==0&&pendingClimate is {} next&&pendingClimateTerrain is {} target&&target.Can(Foot,Height))
        {
            ApplyClimate(next);
            climateHint="Climat modifié après retour sur sol stable";hud.QueueRedraw();
        }
    }
    void RefreshClimateMap()
    {
        // Nearby observed sections of currently accessible routes become
        // known. An unseen, closed route never spoils a future discovery.
        foreach(var route in terrain.Routes.Where(r=>r.State!=NoOoluthCartography.Access.Closed))
        {
            bool observed=false;
            for(int i=1;i<route.Points.Length&&!observed;i++)
            {
                var a=route.Points[i-1];var b=route.Points[i];
                int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/95));
                for(int j=0;j<=n;j++)if(cartography.IsObserved(a.Lerp(b,j/(float)n))){observed=true;break;}
            }
            if(observed)knownClimateRoutes.Add(route.Id);
        }
        cartography.SetRoutes(terrain.Routes.Where(r=>r.State!=NoOoluthCartography.Access.Closed||knownClimateRoutes.Contains(r.Id))
            .Select(r=>new NoOoluthCartography.Route(r.Id,r.Points,r.State)).ToArray());
        var markers=climateDiscoveries.Select(k=>regionalRegistry.Discoveries[k]).Select(d=>
            new NoOoluthCartography.EventMarker(d.Id,d.Name,d.World,true,d.RegionId,d.Climate==ClimateKey(currentClimate)?NoOoluthCartography.Access.Temporary:NoOoluthCartography.Access.Closed)).ToList();
        if(NativeProfile.NoOoluth.HizumiMissing)
        {
            var anchor=terrain.PlayableSectors.Single(s=>s.Id=="canopy").Origin+new Vector2(2245,790);
            markers.Add(new("story-hizumi-missing","Disparition d’Hizumi",anchor,true,"canopy"));
        }
        cartography.SetEvents(markers);
        NativeProfile.NoOoluth.RememberClimateFacts(climateDiscoveries,knownClimateRoutes);
    }
    void DiscoverClimateFeature()
    {
            foreach(var sector in terrain.PlayableSectors.Where(s=>s.Bounds.Grow(140).HasPoint(Foot)))
                foreach(var d in sector.Discoveries)
                    if(d.Climate==ClimateKey(currentClimate)&&d.Height==Height&&Foot.DistanceTo(d.At)<d.Radius&&climateDiscoveries.Add(d.Id))
                    {
                        climateHint="Découverte · "+d.Name;RefreshClimateMap();hud.QueueRedraw();Checkpoint();
                        GD.Print("NOOOLUTH_REGIONAL_DISCOVERY_OK "+d.Id+" "+Foot);
                    }
    }
}
