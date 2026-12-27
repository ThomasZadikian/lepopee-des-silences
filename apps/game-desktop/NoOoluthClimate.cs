using Godot;

// Canonical forest climate controller. In normal play the initial state is
// calm; the future astronomic controller may request a new state through
// QueueRegionalClimate. F8 is a development-only inspection control.
public partial class NoOoluth
{
    NoOoluthRegionalClimate regionalRegistry=null!;
    NoOoluthAstronomy astronomy=null!;
    NoOoluthWeather.Climate currentClimate;
    bool climateDebug;
    string climateHint="F8 · Tester un nouvel état du terrain";
    readonly HashSet<string> climateDiscoveries=[];
    readonly HashSet<string> knownClimateRoutes=[];
    NoOoluthWeather.Climate? pendingClimate;
    NoOoluthTerrain? pendingClimateTerrain;
    string[] heldClimateSectors=[];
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
        RestoreBasinNight(currentClimate==NoOoluthWeather.Climate.Darkness?NativeProfile.Resume?.NoOoluth?.BasinNightMask??0:0);
        if(NativeProfile.Resume?.NoOoluth is {PendingClimate:{} desired,HeldSectors:{} held})
        {pendingClimate=ParseClimate(desired);heldClimateSectors=held;pendingClimateTerrain=regionalRegistry.Load(desired);}
    }
    NoOoluthTerrain LoadClimateTerrain(NoOoluthWeather.Climate c)=>regionalRegistry.Load(ClimateKey(c),c==NoOoluthWeather.Climate.Darkness&&currentClimate==c?basinMask:0);
    NoOoluthTerrain LoadInitialClimateTerrain()=>pendingClimate is {} desired?
        regionalRegistry.Load(ClimateKey(desired),basinMask,heldClimateSectors.ToDictionary(id=>id,_=>ClimateKey(currentClimate))):LoadClimateTerrain(currentClimate);
    static void CheckClimate(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    void DrawClimateDebugHud()
    {
        var rect=new Rect2((hud.Size.X-620)/2,hud.Size.Y-82,620,66);
        NativeUi.DrawPanel(hud,rect);
        hud.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(18,25),pendingClimate is {} requested?RegionalStateName(requested)+" · repli local":RegionalStateName(currentClimate),HorizontalAlignment.Center,584,19,NativeUi.Gold);
        hud.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(18,49),climateHint,HorizontalAlignment.Center,584,15,new Color(.89f,.86f,.77f));
    }
    float NightAmount=>NoOoluthSeasonClock.Night(NativeProfile.NoOoluth.SeasonElapsed);
    float DawnAmount=>NoOoluthSeasonClock.Dawn(NativeProfile.NoOoluth.SeasonElapsed);
    float DuskAmount=>NoOoluthSeasonClock.Dusk(NativeProfile.NoOoluth.SeasonElapsed);
    NoOoluthAstronomy.ForecastPeriod[] UpcomingSeasons()
    {
        if(astronomy.Current!=currentClimate&&(pendingClimate!=null||regionalPreparing!=null))
            return astronomy.Forecast().Take(7).ToArray();
        return astronomy.ForecastSeasons();
    }
    // Weather stays fixed through the player's full 24-hour day. The next
    // phase is read from the same model the laboratory projects, never a loop.
    void AdvanceAstronomy(float dt)
    {
        if(!connected||climateDebug||NativePrologueSave.SuppressWrites||!NativeProfile.NoOoluth.OpeningComplete||(!CanExplore&&!((HotelActive||LabActive)&&BaseFree))||pendingClimate!=null||regionalPreparing!=null)return;
        // Recover an interrupted prewarm without consuming another day.
        if(astronomy.Current!=currentClimate){QueueRegionalClimate(astronomy.Current);return;}
        var before=NativeProfile.NoOoluth.SeasonElapsed;
        AdvanceSeasonTime(dt,false);
        if((int)(before/NoOoluthSeasonClock.HourSeconds)!=(int)(NativeProfile.NoOoluth.SeasonElapsed/NoOoluthSeasonClock.HourSeconds))Checkpoint();
    }
    void AdvanceSeasonTime(float seconds,bool immediate)
    {
        if(!float.IsFinite(seconds)||seconds<0||seconds>NoOoluthSeasonClock.DaySeconds)throw new ArgumentOutOfRangeException(nameof(seconds));
        var progress=NativeProfile.NoOoluth;
        float total=progress.SeasonElapsed+seconds;
        if(total<NoOoluthSeasonClock.DaySeconds){progress.RememberSeason(progress.SeasonDay,total);return;}
        AdvanceOneSeason(immediate,total-NoOoluthSeasonClock.DaySeconds);
    }
    void AdvanceOneSeason(bool immediate,float elapsed=0)
    {
        var progress=NativeProfile.NoOoluth;
        var next=astronomy.ForecastSeasons().FirstOrDefault(p=>p.Climate!=currentClimate);
        if(next.EndHour<=next.StartHour)throw new InvalidOperationException("Prévision suivante absente.");
        astronomy=new NoOoluthAstronomy(next.StartHour,0);
        progress.RememberAstronomy(astronomy.Hour,astronomy.Seconds);progress.RememberSeason(progress.SeasonDay+1,elapsed);
        if(immediate){if(!ApplyClimate(next.Climate)&&pendingClimate==null)throw new InvalidOperationException("Transition de saison impossible.");}
        else QueueRegionalClimate(next.Climate);
        Checkpoint();hud.QueueRedraw();
        GD.Print($"NOOOLUTH_SEASON_ADVANCE_OK day={progress.SeasonDay} climate={ClimateKey(next.Climate)}");
    }
    // Authored story events may deliberately bypass ordinary exploration time.
    void BeginScriptedSeasonDay(){var p=NativeProfile.NoOoluth;p.RememberSeason(p.SeasonDay+1,0);}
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
    // The global request changes the geography and render state immediately
    // except the sector(s) supporting the occupied foot. Never strand or move
    // the actor; hold exactly the local old appuis while the player retreats.
    bool ApplyClimate(NoOoluthWeather.Climate next)
    {
        if(next==currentClimate)return pendingClimate==null;
        var target=pendingClimate==next&&pendingClimateTerrain is {} prepared?prepared:LoadClimateTerrain(next);
        SyncStoryBarriers(target);
        if(!CanCommitBasinClimate(target))
        {
            if(pendingClimate==next&&heldClimateSectors.Length>0)return false;
            heldClimateSectors=regionalRegistry.Traversals.OccupiedHold(terrain,Foot,Height,terrain.NavigableSectors.Where(s=>s.Bounds.Grow(2).HasPoint(Foot)&&s.Can(Foot,Height))
                .Select(s=>s.Id).Append(terrain.Region(Foot).Id));
            var held=heldClimateSectors.ToDictionary(id=>id,_=>ClimateKey(currentClimate));
            var mixed=regionalRegistry.Load(ClimateKey(next),basinMask,held);
            if(!mixed.Can(Foot,Height))throw new InvalidOperationException("Transition sans appui local.");
            pendingClimate=next;pendingClimateTerrain=target;
            NativeProfile.NoOoluth.DeferClimate(ClimateKey(next),heldClimateSectors);
            RebuildClimateScenery(mixed,currentClimate);
            PrepareBasinRetreat(target);climateHint="Climat changé autour de vous · rejoignez un sol stable";
            hud.QueueRedraw();Checkpoint();
            GD.Print($"NOOOLUTH_LOCAL_CLIMATE_HOLD_OK {ClimateKey(currentClimate)} → {ClimateKey(next)} held={string.Join(",",heldClimateSectors)} foot={Foot}");
            return false;
        }
        // The global target is already applied outside the held sectors.
        // On safe footing release the local hold and preserve position/fog.
        RestoreBasinNight(0);
        currentClimate=next;pendingClimate=null;pendingClimateTerrain=null;heldClimateSectors=[];
        NativeProfile.NoOoluth.SetClimate(ClimateKey(next));scenery.Ecology.FinishAnnouncement();
        RebuildClimateScenery(target,next);
        Checkpoint();
        GD.Print($"NOOOLUTH_CLIMATE_STATE_OK {ClimateKey(next)} foot={Foot} {Height}");
        return true;
    }
    void RebuildClimateScenery(NoOoluthTerrain target,NoOoluthWeather.Climate local)
    {
        StopMovement();CancelBasinClick();
        townWeatherPositions=townActors.Count==0?null:townActors.ToDictionary(a=>a.Spec.Key,a=>(a.Pose.Foot,a.Home,a.Facing,a.Stride));
        DetachCityActorsForWeather();ClearTownActors();RemoveTownShops();hero.GetParent().RemoveChild(hero);
        foreach(var group in scenery.Groups){group.GetParent().RemoveChild(group);group.QueueFree();}
        terrain=target;SyncStoryBarriers(terrain);
        var previous=scenery;
        scenery=new NoOoluthScenery(world,terrain,reduced,local,regionalWarmTextures,previous.Ecology);
        previous.TransferRequests(scenery);scenery.AddActor(hero);ReattachCityActorsForWeather();regionalWarmTextures.Clear();
        RefreshClimateMap();Layout(0,0);hud.QueueRedraw();
    }
    void CancelClimateHold()
    {
        if(pendingClimate==null)return;
        var original=LoadClimateTerrain(currentClimate);
        if(!original.Can(Foot,Height)){climateHint="Rejoignez un appui compatible avant annulation";return;}
        pendingClimate=null;pendingClimateTerrain=null;heldClimateSectors=[];basinRetreat=[];
        NativeProfile.NoOoluth.SetClimate(ClimateKey(currentClimate));
        if(currentClimate==NoOoluthWeather.Climate.Darkness)NativeProfile.NoOoluth.RememberBasinNight(basinMask);
        scenery.Ecology.FinishAnnouncement();RebuildClimateScenery(original,currentClimate);climateHint="Changement annulé";Checkpoint();
    }
    void ApplyPendingClimate()
    {
        if((CanExplore||((HotelActive||LabActive)&&BaseFree))&&path.Count==0&&pendingClimate is {} next&&pendingClimateTerrain is {} target&&CanCommitBasinClimate(target))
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
            .Select(r=>new NoOoluthCartography.Route(r.Id,r.Points,(terrain.StoryBarriersEnabled&&NoOoluthStoryBarriers.IsClosedRoute(r.Id))||(terrain.CityExitGuardsEnabled&&NoOoluthCityGates.ClosedRoute(r.Id))?NoOoluthCartography.Access.Closed:r.State)).ToArray());
        var markers=climateDiscoveries.Select(k=>regionalRegistry.Discoveries[k]).Select(d=>
            new NoOoluthCartography.EventMarker(d.Id,d.Name,d.World,true,d.RegionId,terrain.PlayableSectors.Any(s=>s.Id==d.SectorId&&s.ClimateKey==d.Climate&&s.Discoveries.Any(ob=>ob.Id==d.Id))?NoOoluthCartography.Access.Temporary:NoOoluthCartography.Access.Closed)).ToList();
        if(NativeProfile.NoOoluth.HizumiMissing)
        {
            var anchor=terrain.PlayableSectors.Single(s=>s.Id=="canopy").Origin+new Vector2(2245,790);
            markers.Add(new("story-hizumi-missing","Disparition d’Hizumi",anchor,true,"canopy"));
        }
        foreach(var shelter in NoOoluthShelters.All)
        {var at=NoOoluthShelters.At(shelter,terrain);if(cartography.IsObserved(at))markers.Add(new(shelter.Id,"Abri · "+shelter.Name,at,true,terrain.Region(at).RegionId));}
        if(NativeProfile.NoOoluth.MinaDreamWakeFinished)
        {markers.Add(NoOoluthLabLocation.Marker());markers.AddRange(NoOoluthTownShops.All.Select(s=>s.Marker()));}
        cartography.SetEvents(markers);
        NativeProfile.NoOoluth.RememberClimateFacts(climateDiscoveries,knownClimateRoutes);
    }
    void DiscoverClimateFeature()
    {
            foreach(var sector in terrain.PlayableSectors.Where(s=>s.Bounds.Grow(140).HasPoint(Foot)))
                foreach(var d in sector.Discoveries)
                    if(sector.Id!=BasinId)
                    if(d.Climate==sector.ClimateKey&&d.Height==Height&&Foot.DistanceTo(d.At)<d.Radius&&climateDiscoveries.Add(d.Id))
                    {
                        climateHint="Découverte · "+d.Name;RefreshClimateMap();hud.QueueRedraw();Checkpoint();
                        GD.Print("NOOOLUTH_REGIONAL_DISCOVERY_OK "+d.Id+" "+Foot);
                    }
    }
}
