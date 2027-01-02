using Godot;

/// <summary>One continuous navigable region. The same projection and state
/// feed positional exploration, cartography, and local saves. No room change
/// occurs when the moving viewport crosses a painted sector.</summary>
public partial class NoOoluth : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    const float Speed=132,Cell=104,CameraScale=.78f;
    static readonly int[] Rows=[0,1,2,4,3];
    bool reduced=>PlayerPreferences.Current.Reduced;
    Node2D world=null!;
    NoOoluthTerrain terrain=null!;
    NoOoluthScenery scenery=null!;
    Sprite2D hero=null!,veilGround=null!;
    Control hud=null!;
    PreferencesPanel preferences=null!;
    Button notebookButton=null!,artsButton=null!,menuButton=null!,mapButton=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette arts=null!;
    ExplorationVeil veil=null!;
    NativeConversationOverlay menu=null!;
    NoOoluthCartography cartography=null!;
    ColorRect veilTint=null!,nightTint=null!;
    ShaderMaterial nightMaterial=null!;
    BackBufferCopy nightVeilCopy=null!;
    ShaderMaterial veilMaterial=null!,veilGroundMaterial=null!;
    TextureRect? panorama;
    NoOoluthHorizon? horizon;
    float horizonTime;
    Control? cinematicUi;
    NativePrologueInventory inventory=new();
    NoOoluthTerrain.Pose pose;
    Vector2 focus,viewport;
    readonly Queue<NoOoluthTerrain.Pose> path=new();
    readonly Queue<Vector2> previewWaypoints=new();
    Vector2? routeDestination;
    int reroutes;
    bool previewRoute;
    float previewEnd;
    bool flip,connected,contemplation,tour;
    int row,campArrival=2,tourIndex;
    float stride,zoom=CameraScale,clock,checkpointDistance;
    string regionId="";
    string displayedRegion="",candidateRegion="";
    float regionSeconds,routeNotice;
    string RegionCaption()
    {
        switch(terrain.Region(Foot).Id)
        {
            case BasinId:return "Bassin suspendu";
            case "t2":return "T2 · Les Lanternes";
            case "t4":return "T4 · Les Vannes";
            case "t5":return "T5 · Le Vent rouge";
            case "red-2":return "F2 · Les Membranes";
        }
        if(displayedRegion=="city")return "Cité en creux";
        return terrain.FindBusinessRegion(displayedRegion)?.Name??"Forêt de No’Ooluth";
    }
    void StabilizeRegion(float dt)
    {
        if(displayedRegion.Length==0)displayedRegion=regionId;
        if(candidateRegion!=regionId){candidateRegion=regionId;regionSeconds=0;}
        regionSeconds+=dt;
        if(regionSeconds>=.25f)displayedRegion=candidateRegion;
        routeNotice=Mathf.Max(0,routeNotice-dt);
    }
    void RouteBlocked()
    {
        StopMovement();
        routeNotice=1.6f;
        hud.QueueRedraw();
    }
    NoOoluthTerrain.Sector? BelvedereNear=>terrain.PlayableSectors.FirstOrDefault(s=>s.Belvedere is {} point&&ForestLookoutContact(s.Origin+point,s.BelvedereHeight));
    bool BaseFree=>!GroveBusy&&!HunterPrompt&&!LabTalking&&!ShopOpen&&!TownTalking&&!WakeActive&&!DreamActive&&!CityActive&&!OpeningActive&&!contemplation&&!notebook.IsOpen&&!menu.Visible&&!cartography.IsOpen&&!RestModal&&!StoryBarrierMessageVisible&&!HotelTalking&&!HotelSleeping&&hotel?.CurrencyBusy!=true;
    bool CanExplore=>BaseFree&&!arts.BlocksMovement&&!HotelActive&&!LabActive;
    ExplorerNotebook.Entry[] Party()=>ExplorerNotebook.Party(connected?NativeProfile.DisplayName:"Porteur",4,inventory)
        .Where(e=>NativePrologueInventory.ForestExplorationParty(NativeProfile.NoOoluth.HizumiMissing).Contains(e.Key)).ToArray();
    internal Vector2 Foot=>pose.Foot;
    internal string Height=>pose.Height;
    internal int Elevation=>pose.Height==NoOoluthTerrain.Upper?1:0;
    internal string RegionId=>regionId;
    internal IReadOnlySet<string> Discovered=>NativeProfile.NoOoluth.DiscoveredRegions.ToHashSet();
    internal Rect2 WorldBounds=>terrain.Bounds;
    internal NoOoluthTerrain Terrain=>terrain;
    internal int ActiveChunks=>scenery.ActiveCount;
    internal int RenderedLayerCount=>scenery.LayerCount;
    internal IReadOnlyList<Node2D> RenderLayers=>scenery.Groups;
    internal int PendingPath=>path.Count;
    internal bool ConnectedToCampaign=>connected;

    public override void _Ready()
    {
        try
        {
            ConfigureClimate();
            terrain=LoadInitialClimateTerrain();
            var worldCapture=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-world-capture=",StringComparison.Ordinal));
            if(worldCapture is {} captureFlag)
            {
                CallDeferred(nameof(ExportWorldCapture),captureFlag.Split('=',2)[1]);return;
            }
            world=new Node2D{Name="NoOoluthContinu"};AddChild(world);
            scenery=new NoOoluthScenery(world,terrain,reduced,currentClimate);
            pose=new(terrain.Arrival,NoOoluthTerrain.Ground);
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"noooluth"};
            if(connected)
            {
                if(!NativePrologueSave.Valid(resume))throw new InvalidDataException("Reprise No’Ooluth invalide.");
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(resume.NoOoluth);NativeProfile.WorldTime=NativeProfile.NoOoluth.Time;SyncStoryBarriers(terrain);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
                // v1 forest layouts were local prototypes, not the current 30-sector
                // terrain. Retain all atlas knowledge and inventory, but restore
                // to a legal ground pose in the same business region.
                if(resume.NoOoluth is {Version:1})
                {
                    var sector=terrain.Regions.First(s=>s.RegionId==resume.NoOoluth.RegionId);
                    pose=new PoseForStand(sector,terrain).Value;
                }
                else pose=terrain.RecoverPose(new(new(resume.X,resume.Y),NativeProfile.NoOoluth.Layer),terrain.Arrival);
            }
            else
            {
                // Direct scene preview is isolated from real saves.
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(null);SyncStoryBarriers(terrain);
                inventory.IntroduceArtsFromStory();
            }
            GrantNarrativeExplorerEquipment(silent:true);
            astronomy=new(NativeProfile.NoOoluth.AstralHour,NativeProfile.NoOoluth.AstralSeconds);
            if(pendingClimate==null)NativeProfile.NoOoluth.SetClimate(ClimateKey(currentClimate));
            climateDiscoveries.UnionWith(NativeProfile.NoOoluth.ClimateDiscoveries.Where(regionalRegistry.Discoveries.ContainsKey));
            knownClimateRoutes.UnionWith(NativeProfile.NoOoluth.KnownClimateRoutes);
            var args=OS.GetCmdlineUserArgs();
            string? preview=args.FirstOrDefault(a=>a.StartsWith("--noooluth-at=",StringComparison.Ordinal));
            if(args.Contains("--noooluth-ecology-smoke"))preview="--noooluth-at=marsh-3";
            if(!connected&&preview is {} flag)
            {
                string id=flag.Split('=',2)[1];
                var sector=terrain.PlayableSectors.FirstOrDefault(s=>s.Id==id)??terrain.PlayableSectors.FirstOrDefault(s=>s.RegionId==id);
                if(sector!=null)pose=new PoseForStand(sector,terrain).Value;
            }
            string? pathPreview=args.FirstOrDefault(a=>a.StartsWith("--noooluth-preview-route=",StringComparison.Ordinal));
            if(!connected&&pathPreview is {} routeFlag)
            {
                var marks=routeFlag.Split('=',2)[1].Split(';').Select(p=>p.Split(',')).Select(p=>new Vector2(
                    float.Parse(p[0],System.Globalization.CultureInfo.InvariantCulture),float.Parse(p[1],System.Globalization.CultureInfo.InvariantCulture))).ToArray();
                if(marks.Length<2||!terrain.Can(marks[0]))throw new InvalidDataException("Aperçu de trajet invalide.");
                pose=new(marks[0],NoOoluthTerrain.Ground);previewRoute=true;
                foreach(var mark in marks.Skip(1))previewWaypoints.Enqueue(mark);
            }
            if(!connected&&args.Contains("--noooluth-passage"))pose=new(BasinAt(646,720),NoOoluthTerrain.Ground);
            focus=pose.Foot;
            veil=new(()=>inventory.ArtsIntroduced,()=>inventory);
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);scenery.AddActor(hero);
            BuildUi();
            ExplorationEnduranceGauge.Attach(this,()=>hero,()=>connected?inventory:null,()=>CanExplore);
            UpdateProgress(false);RefreshClimateMap();
            if(pendingClimateTerrain is {} target)PrepareBasinRetreat(target);
            var openingSamples=args.FirstOrDefault(a=>a.StartsWith("--noooluth-opening-samples=",StringComparison.Ordinal));
            bool openingPreview=args.Contains("--noooluth-opening-smoke")||OpeningFilm||openingSamples!=null;
            if(openingPreview&&!NativeProfile.NoOoluth.OpeningComplete)BeginOpening();
            else if(connected)TryBeginOpeningAtArrival();
            Layout(0,0);
            if(connected&&NativeProfile.NoOoluth.HotelFloor>=0)EnterHotel(NativeProfile.NoOoluth.HotelFloor,NativeProfile.NoOoluth.HotelFoot);
            else if(connected&&NativeProfile.NoOoluth.LabFloor>=0)EnterLab(NativeProfile.NoOoluth.LabFloor,NativeProfile.NoOoluth.LabFoot);
            if(args.Contains("--noooluth-quest-smoke")||args.Any(a=>a.StartsWith("--noooluth-quest-capture="))){CallDeferred(nameof(VerifyQuestRegister));return;}
            if(args.Contains("--noooluth-lab-smoke")&&!GetTree().Root.HasMeta("noooluth_lab_proof_started")){GetTree().Root.SetMeta("noooluth_lab_proof_started",true);CallDeferred(nameof(VerifyLab));return;}
            if(args.Contains("--noooluth-town-smoke")){CallDeferred(nameof(VerifyTown));return;}
            if(args.Contains("--noooluth-city-arrival-smoke")){CallDeferred(nameof(VerifyCityArrival));return;}
            if(CityFilm){CallDeferred(nameof(BeginCityFilmPreview));return;}
            if(connected&&!HotelActive&&!LabActive)TryBeginCityArrival();
            if(args.Contains("--mina-dream-smoke")){CallDeferred(nameof(VerifyMinaDream));return;}
            if(args.Contains("--noooluth-hotel-smoke")){CallDeferred(nameof(VerifyHotel));return;}
            if(connected&&!OpeningActive)TryCheckpoint();
            if(openingSamples!=null){openingSampleMode=true;CallDeferred(nameof(CaptureOpeningSamples),openingSamples.Split('=',2)[1]);return;}
            if(args.Contains("--noooluth-opening-smoke")){CallDeferred(nameof(VerifyOpeningPreview));return;}
            if(args.Contains("--noooluth-regional-route-smoke")){CallDeferred(nameof(VerifyRegionalRoute));return;}
            if(args.Contains("--noooluth-ecology-smoke")){CallDeferred(nameof(VerifyEcology));return;}
            if(args.Contains("--noooluth-traversals-smoke")){CallDeferred(nameof(VerifyTraversals));return;}
            if(args.Contains("--noooluth-rest-smoke")){CallDeferred(nameof(VerifyRestSystems));return;}
            if(args.Contains("--noooluth-story-gates-smoke")){CallDeferred(nameof(VerifyStoryBarrierScene));return;}
            var depthCapture=args.FirstOrDefault(a=>a.StartsWith("--noooluth-painted-depth-capture=",StringComparison.Ordinal));
            if(depthCapture!=null){CallDeferred(nameof(CapturePaintedDepth),depthCapture.Split('=',2)[1]);return;}
            var redCapture=args.FirstOrDefault(a=>a.StartsWith("--noooluth-red-depth-capture=",StringComparison.Ordinal));
            if(redCapture!=null){CallDeferred(nameof(CaptureRedDepth),redCapture.Split('=',2)[1]);return;}
            if(args.Contains("--noooluth-regional-smoke")){CallDeferred(nameof(VerifyRegionalLab));return;}
            string stage=NativePrologueTravel.Stage(GetTree());
            if(args.Contains("--noooluth-basin-smoke")){CallDeferred(nameof(VerifyBasin),stage);return;}
            var gallery=args.FirstOrDefault(a=>a.StartsWith("--noooluth-gallery=",StringComparison.Ordinal));
            if(gallery!=null){CallDeferred(nameof(CaptureForestGallery),gallery.Split('=',2)[1]);return;}
            var clips=args.FirstOrDefault(a=>a.StartsWith("--noooluth-clips=",StringComparison.Ordinal));
            if(clips!=null){CallDeferred(nameof(CaptureForestClips),clips.Split('=',2)[1]);return;}
            var basinSamples=args.FirstOrDefault(a=>a.StartsWith("--noooluth-basin-samples=",StringComparison.Ordinal));
            if(basinSamples!=null){CallDeferred(nameof(CaptureBasinSamples),basinSamples.Split('=',2)[1]);return;}
            if(stage is "noooluth-after-prologue" or "noooluth-resume-title")
            {
                CallDeferred(nameof(VerifyContinuation),stage);return;
            }
            if(stage=="noooluth-post-opening-reload")
            {
                CallDeferred(nameof(VerifyPostOpeningReload));return;
            }
            if(stage=="noooluth-legacy-deep-reload")
            {
                CallDeferred(nameof(VerifyDeepLegacyReload));return;
            }
            if(args.Contains("--noooluth-smoke"))
            {
                CallDeferred(nameof(VerifyRuntime));return;
            }
            if(args.Contains("--noooluth-tour"))tour=true;
            int capture=Array.IndexOf(args,"--noooluth-capture");
            if(capture>=0)CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+1)??"user://noooluth.png");
            GD.Print($"NOOOLUTH_READY region={regionId} foot={Foot} active={ActiveChunks} layers={RenderedLayerCount}");
        }
        catch(Exception ex){GD.PushError("No’Ooluth : "+ex);GetTree().Quit(1);}
    }
    // A real floor pose from the manifest, not an arbitrary screen centre.
    readonly struct PoseForStand
    {
        internal readonly NoOoluthTerrain.Pose Value;
        internal PoseForStand(NoOoluthTerrain.Sector s,NoOoluthTerrain t)
        {
            var options=s.Walkable.SelectMany(poly=>new[]{poly.Aggregate(Vector2.Zero,(a,b)=>a+b)/poly.Length}
                .Concat(poly.Select((v,i)=>v.Lerp(poly[(i+1)%poly.Length],.5f))))
                .Select(p=>p+s.Origin).OrderBy(p=>p.DistanceSquaredTo(s.Center));
            foreach(var p in options)
            {
                if(t.Can(p)&&s.Can(p,NoOoluthTerrain.Ground)){Value=new(p,NoOoluthTerrain.Ground);return;}
            }
            for(int y=32;y<s.Size.Y;y+=32)for(int x=32;x<s.Size.X;x+=32)
            {
                Vector2 p=s.Origin+new Vector2(x,y);
                if(s.Can(p,NoOoluthTerrain.Ground)&&t.Can(p)){Value=new(p,NoOoluthTerrain.Ground);return;}
            }
            Value=new(t.Arrival,NoOoluthTerrain.Ground);
        }
    }
    internal Vector2 Stand(NoOoluthTerrain.Sector s)=>new PoseForStand(s,terrain).Value.Foot;

    void BuildUi()
    {
        var layer=new CanvasLayer{Layer=2};AddChild(layer);
        hud=new Control{Size=GetViewportRect().Size,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(hud);
        hud.Draw+=()=>{
            if(OpeningTutorial)
            {
                NativeUi.DrawExplorationPulse(hud,HorizonExplorationLayout.Dock(hud,HorizonExplorationLayout.MiniMap),reduced?1:.5f+.5f*Mathf.Sin(clock*3));
                return;
            }
            if(afterBell!=null){DrawBeats();return;}
            if(Performing){DrawWaveSequence();return;}
            if(!BaseFree)return;
            NativeUi.DrawExplorationTitle(hud,LabActive?lab!.Title:HotelActive?"Hôtel · "+(hotel!.Floor==0?"Accueil":"Chambres"):RegionCaption());
            if(climateDebug)DrawClimateDebugHud();
            DrawCalfHint();DrawSurveyHint();DrawGroveHint();DrawBellHint();DrawStationHint();DrawSeaHint();DrawGalleryHint();DrawConvoyHint();DrawWaysideHint();
            DrawHunter();
            DrawShore();
            DrawBasinHint();
            DrawTownSpeech();
            DrawQuestWorldMarker();

            NativeUi.DrawVeilTimer(hud,veil);
            DrawSeasonClock();
            if(LabActive){if(lab!.NearbyHint is {} hint)NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-390)/2,hud.Size.Y-82),390,"E · "+hint);return;}
            if(HotelActive){if(!arts.IsOpen&&hotel!.NearbyHint is {} action)NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-420)/2,hud.Size.Y-82),420,"E · "+action);return;}
            if(ShopOpen)return;
            if(routeNotice>0&&!arts.IsOpen&&pendingClimate==null)
                NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-432)/2,hud.Size.Y-148),432,"Chemin impraticable depuis cette position.");
            var urban=NearestUrbanContact();
            if(!arts.IsOpen&&urban==UrbanContact.Citizen&&TownNear() is {} resident)
            {
                var top=world.GetGlobalTransformWithCanvas()*(resident.Pose.Foot-new Vector2(0,98));
                Vector2[] diamond=[top+new Vector2(0,-8),top+new Vector2(6,0),top+new Vector2(0,8),top+new Vector2(-6,0)];
                hud.DrawColoredPolygon(diamond,new Color("#17101e"));
                hud.DrawPolyline([..diamond,diamond[0]],NativeUi.Gold,1.6f,true);
                hud.DrawCircle(top,2,NativeUi.Gold);
                var hint=(resident.Spec.Merchant?"E · Marchander avec ":"E · Parler à ")+resident.Spec.Name;
                if(Contacts().Skip(1).Any())hint+="   /   Tab · Changer";
                NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-478)/2,hud.Size.Y-82),478,hint);
            }
            else if(SleeperNear&&!arts.IsOpen)
                NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-350)/2,hud.Size.Y-82),350,"E · Observer");
            else if(ShelterNear() is {} shelter&&!arts.IsOpen&&pendingClimate==null)
            {
                NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-350)/2,hud.Size.Y-82),350,"E · Abri : "+shelter.Name);
            }
            else if(BelvedereNear!=null&&!arts.IsOpen)
            {
                var rect=new Rect2((hud.Size.X-420)/2,hud.Size.Y-82,420,48);
                NativeUi.DrawPanel(hud,rect);
                hud.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(17,31),SeasonGuidanceUnlocked&&BelvedereNear?.Id=="crags-2"?"E · Contempler et examiner la table":"E · Contempler No’Ooluth",HorizontalAlignment.Center,386,22,NativeUi.Gold);
            }
        };
        // Hotel/lab retain a local collision-map radar while the outdoor atlas is hidden.
        var indoorRadarLayer=new CanvasLayer{Name="HorizonInteriorRadar",Layer=7};AddChild(indoorRadarLayer);
        indoorRadarLayer.AddChild(new HorizonLocalRadar(()=>LabActive?lab!.RadarGrid:HotelActive?hotel!.RadarGrid:null,
            ()=>LabActive?lab!.Foot:HotelActive?hotel!.Foot:Vector2.Zero,()=>BaseFree&&(LabActive||HotelActive)));
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>arts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        mapButton=NativeUi.ExplorationButton("Carte",NativeUi.MapSlot,()=>{if(BaseFree)OpenQuestMap();});
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);hud.AddChild(mapButton);
        notebook=new ExplorerNotebook(notebookButton,Party,Checkpoint,()=>inventory.ArtsIntroduced,
            ()=>{veil.Toggle();Checkpoint();},()=>veil.Active,()=>inventory);
        notebook.BindTrails(()=>SeasonGuidanceUnlocked?trails:null,ChooseTrail);hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>hotel?.Foot??lab?.Foot??Foot,p=>hotel!=null?hotel.GetGlobalTransformWithCanvas()*p:lab!=null?lab.GetGlobalTransformWithCanvas()*p:world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(ReadQuests,()=>BaseFree&&!arts.IsOpen&&connected,OpenQuestMap,RefreshQuestMarkers,
            tutorialPulse:()=>OpeningTutorial?reduced?1:.5f+.5f*Mathf.Sin(clock*3):null);
        menu=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(menu);menu.Hide();
        menu.AddChoice("Sauvegarder",ManualSave);
        menu.AddChoice("Carte",()=>{menu.Hide();cartography.HideForCinematic(false);cartography.OpenMap();});
        preferences=new PreferencesPanel(this,ApplyPreferences);
        menu.AddChoice("Paramètres",preferences.Open);
        var resumeButton=menu.AddChoice("Reprendre",()=>menu.Hide());
        resumeButton.Name="Reprendre";
        menu.AddChoice("Retour au titre",()=>{if(!connected||TryCheckpoint())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);});
        BuildRestUi();BuildStoryBarrierUi();BuildCalfTrail();BuildSurveySites();BuildGrove();BuildWaysides();BuildShore();BuildMarsh();BuildBell();BuildStation();BuildSea();BuildGalleries();BuildFieldArtMarkers();
        menu.Choices.AddThemeConstantOverride("separation",9);
        foreach(var b in menu.Choices.GetChildren().OfType<Button>())
        {
            float width=ThemeDB.FallbackFont.GetStringSize(b.Text,HorizontalAlignment.Left,-1,17).X+22;
            b.CustomMinimumSize=new(width,b.CustomMinimumSize.Y);
        }
        var tintLayer=new CanvasLayer{Layer=1};AddChild(tintLayer);
        nightMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://WorldDayNight.gdshader")};
        nightTint=new ColorRect{Material=nightMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};tintLayer.AddChild(nightTint);
        nightTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        nightVeilCopy=new BackBufferCopy{CopyMode=BackBufferCopy.CopyModeEnum.Viewport,Visible=false};tintLayer.AddChild(nightVeilCopy);
        veilMaterial=ExplorationVeilMaterials.Overlay();
        veilTint=new ColorRect{Material=veilMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};tintLayer.AddChild(veilTint);
        veilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veilMaterial.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        using var img=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);img.Fill(Colors.White);
        veilGroundMaterial=ExplorationVeilMaterials.Ground();
        veilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(img),Centered=false,Scale=ExplorationVeil.GroundRadius*1.12f,ZIndex=-3195,Visible=false,Material=veilGroundMaterial};
        world.AddChild(veilGround);
        arts=new ExplorationArtPalette(this,world,hud,()=>BaseFree&&!LabActive,()=>HotelActive?Party().Where(e=>e.Key=="porteur").ToArray():Party(),veil,Checkpoint,()=>{StopMovement();hotel?.StopPath();},
            p=>terrain.Can(p,pose.Height),-3190,1,reduced,()=>inventory);
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);

        cartography=new NoOoluthCartography{Name="Cartographie"};AddChild(cartography);
        var regions=terrain.PlayableSectors.Select(s=>new NoOoluthCartography.Region(s.Id,s.Name,s.Center,s.AtlasUv,s.RegionId==s.Id||s.Id is BasinId or "ammonites" or "living-vault",s.RegionId)).ToArray();
        var routes=terrain.Routes.Select(r=>new NoOoluthCartography.Route(r.Id,r.Points,r.State)).ToArray();
        cartography.Configure(terrain.Extent,regions,routes,NativeProfile.NoOoluth.ExploredCells,NativeProfile.NoOoluth.DiscoveredRegions,terrain.AtlasTexture);
        cartography.PlaceResolver=at=>{var sector=terrain.Region(at);return NoOoluthAtlasNames.Local(sector.Id,sector.Name);};
        var cinematic=new CanvasLayer{Layer=12};AddChild(cinematic);
        cinematicUi=new Control{Size=GetViewportRect().Size,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};cinematic.AddChild(cinematicUi);
        cinematicUi.Draw+=()=>{
            if(SurveyAvailable){DrawSurvey();return;}
            var rect=new Rect2((cinematicUi.Size.X-500)/2,cinematicUi.Size.Y-86,500,49);
            NativeUi.DrawPanel(cinematicUi,rect);
            cinematicUi.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(15,32),"E / Échap · Reprendre l’exploration",HorizontalAlignment.Center,470,NativeUi.ShortcutFontSize,NativeUi.ShortcutInk);
        };
        panorama=new TextureRect{Name="Panorama",ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false,ZIndex=-1,Size=GetViewportRect().Size};
        cinematicUi.AddChild(panorama);
    }
    void OpenQuestMap(){RefreshQuestMarkers();StopMovement();cartography.HideForCinematic(false);cartography.OpenMap();}
    void StopMovement(){lab?.StopPath();townPending=null;sleeperApproachPending=false;pendingShelter=null;CancelBasinClick();path.Clear();routeDestination=null;reroutes=0;}
    void ApplyPreferences(PlayerPreferences old,PlayerPreferences next)
    {
        notebookButton.Text="Carnet · "+GameControls.Label(GameControls.Book);
        cartography.RefreshPreferences();
        if(old.Reduced!=next.Reduced||old.Depth!=next.Depth)
        {
            arts.SetReducedMotion(reduced);
            if(HotelActive)hotel!.SetReducedMotion(reduced);
            if(LabActive)lab!.SetReducedMotion(reduced);
            RebuildClimateScenery(terrain,currentClimate,keepForecast:true);
        }
        menu.QueueRedraw();hud.QueueRedraw();
    }
    void OpenMenu()
    {
        if(!BaseFree)return;StopMovement();arts.CancelContext();
        cartography.HideForCinematic(true);
        forecastChoice!.Visible=SeasonGuidanceUnlocked;
        menu.PresentPause(notebook,menu.Hide);
        menu.Choices.GetNode<Button>("Reprendre").GrabFocus();
    }
    void ManualSave()
    {
        if(!connected||contemplation||notebook.IsOpen||cartography.IsOpen||arts.BlocksMovement)return;
        menu.Hide();StopMovement();UpdateProgress(false);
        NativeManualSaveOverlay.Open(this,NativePrologueTravel.DestinationNoOoluth(pose.Foot,campArrival));
    }
    bool TryCheckpoint()
    {
        if(!connected||OpeningActive)return true;
        UpdateProgress(false);
        var snapshot=NativePrologueTravel.DestinationNoOoluth(pose.Foot,campArrival);
        if(NativePrologueSave.SuppressWrites)return NativePrologueSave.Valid(snapshot);
        if(NativePrologueSave.Write(snapshot)){checkpointDistance=0;return true;}
        GD.PushWarning("Sauvegarde de No’Ooluth impossible.");return false;
    }
    void GrantNarrativeExplorerEquipment(bool silent=false)
    {
        if(NativeProfile.NoOoluth.CityLabBriefed)
            inventory.GrantExplorerKit(Party().Select(e=>e.Key),silent);
    }
    void Checkpoint(){GrantNarrativeExplorerEquipment();RefreshQuestMarkers();if(connected&&!contemplation)TryCheckpoint();}
    bool UpdateProgress(bool checkpoint)
    {
        string previous=regionId;
        var sector=terrain.Region(pose.Foot);
        regionId=sector.RegionId;
        if(SeasonGuidanceUnlocked&&sector.Id is "massif" or "massif-3")RememberFlank(sector.Id);
        bool entered=NativeProfile.NoOoluth.EnterRegion(regionId,pose.Height);
        int revision=cartography.RevealRevision;
        cartography.UpdateLocation(pose.Foot,regionId);
        bool reveal=revision!=cartography.RevealRevision&&NativeProfile.NoOoluth.RevealCells(cartography.ExploredCells);
        if(entered||reveal)RefreshClimateMap();
        if(checkpoint&&(entered||previous!=regionId)&&connected)TryCheckpoint();
        return entered||reveal;
    }
    void ToggleContemplation()
    {
        if(contemplation)
        {
            surveyOpen=false;
            horizon?.QueueFree();horizon=null;
            panorama!.Position=Vector2.Zero;panorama.StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered;
            contemplation=false;cinematicUi!.Hide();panorama!.Hide();panorama.Texture=null;
            cartography.HideForCinematic(false);StopMovement();return;
        }
        if(!CanExplore||BelvedereNear is not {} s)return;
        StopMovement();arts.CancelContext();
        if(veil.Active)veil.Toggle();
        contemplation=true;
        if(s.Panorama is {} tex&&ResourceLoader.Exists(tex))
        {
            panorama!.Texture=GD.Load<Texture2D>(tex);
            panorama.Visible=panorama.Texture!=null;
            if(tex==NoOoluthHorizon.Vista)
            {
                horizonTime=0;
                horizon=new();horizon.Mount(panorama);
                horizon.Project(panorama,GetViewportRect().Size,0,1,reduced);
            }
        }
        cinematicUi!.Show();cartography.HideForCinematic(true);
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(preferences?.Visible==true)return;
        if(CityActive){CityInput(e);return;}
        if(LabTalking){LabDialogInput(e);return;}
        if(ShopOpen){if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})CloseTownShop();GetViewport().SetInputAsHandled();return;}
        if(TownTalking){TownInput(e);return;}
        if(WakeActive){WakeInput(e);return;}
        if(DreamActive){if(dreamBattle==null){if(DreamClosing)DreamClosingInput(e);else dreamMap!.InputEvent(e);GetViewport().SetInputAsHandled();}return;}
        if(OpeningActive){OpeningInput(e);return;}
        if(HotelSleeping){GetViewport().SetInputAsHandled();return;}
        if(HotelTalking){if(hotelSleepChoice)return;if(e is InputEventKey{Pressed:true,Echo:false} k&&(GameControls.Advance(k))||e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceHotelSpeech();GetViewport().SetInputAsHandled();}return;}
        if(contemplation)
        {
            if(SurveyAvailable&&SurveyInput(e)){GetViewport().SetInputAsHandled();return;}
            if(e is InputEventKey{Pressed:true,Echo:false} k&&(k.Keycode is Key.E or Key.Escape or Key.Enter))
            {ToggleContemplation();GetViewport().SetInputAsHandled();}
            return;
        }
        if(GroveBusy){GroveInput(e);GetViewport().SetInputAsHandled();return;}
        if(HunterPrompt){HunterInput(e);return;}
        if(StoryBarrierMessageVisible)
        {if(e is InputEventKey{Pressed:true,Echo:false} k&&(k.Keycode is Key.E or Key.Enter or Key.Escape)){storyBarrierMessage!.Hide();GetViewport().SetInputAsHandled();}return;}
        if(cartography.IsOpen)return;
        if(RestModal){if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape}){restUi?.Hide();forecastUi?.Hide();}return;}
        if(menu.Visible){if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})menu.Hide();return;}
        if(HotelActive&&hotel!.CurrencyBusy){GetViewport().SetInputAsHandled();return;}
        if(notebook.HandleHotkey(e)||notebook.IsOpen||(!LabActive&&arts.HandleInput(e)))return;
        if(CanExplore&&explorationCamera.Handle(e,regionId=="city"?ExplorationCameraProfile.Middle:ExplorationCameraProfile.Wide)){GetViewport().SetInputAsHandled();return;}
        if(LabActive&&e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.F8}&&climateDebug){CycleClimateDebug();GetViewport().SetInputAsHandled();return;}
        if((LabActive||HotelActive)&&!arts.BlocksMovement&&e is InputEventKey{Pressed:true,Echo:false} mapKey&&mapKey.IsActionPressed(GameControls.Map)&&BaseFree){StopMovement();cartography.HideForCinematic(false);cartography.OpenMap();GetViewport().SetInputAsHandled();return;}
        if(LabActive&&BaseFree&&lab!.InputEvent(e)){GetViewport().SetInputAsHandled();return;}
        if(HotelActive&&e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.F8}&&climateDebug){CycleClimateDebug();GetViewport().SetInputAsHandled();return;}
        if(HotelActive&&BaseFree&&!arts.BlocksMovement&&hotel!.InputEvent(e)){GetViewport().SetInputAsHandled();return;}
        if(e is InputEventKey{Pressed:true,Echo:false} key)
        {
            if(climateDebug&&key.Keycode==Key.F8&&CanExplore){CycleClimateDebug();GetViewport().SetInputAsHandled();return;}
            if(GameControls.Interact(key)&&basinRetreat.Length>0&&RetreatBasin()){GetViewport().SetInputAsHandled();return;}
            if(key.IsActionPressed(GameControls.Cancel)&&climateDebug&&pendingClimate!=null){CancelClimateHold();return;}
            if(key.IsActionPressed(GameControls.Cancel)){OpenMenu();return;}
            if(key.IsActionPressed(GameControls.Save)){ManualSave();return;}
            if(!CanExplore)return;
            if(key.IsActionPressed(GameControls.Cycle)&&CycleTownContact()){GetViewport().SetInputAsHandled();return;}
            if(GameControls.Interact(key)&&UseNearbyWorldContact()){GetViewport().SetInputAsHandled();return;}
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse&&CanExplore)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;if(ObserveShore(at)||ObserveHunter(at)||ReadCalfTrail(at)||ReadSurvey(at)||ReadGrove(at)||ReadBell(at)||InspectStation(at)||InspectSea(at)||InspectGallery(at)||InspectConvoy(at)||InspectWayside(at)||HotelDoorClick(at)){GetViewport().SetInputAsHandled();return;}if(TownClick(at)){GetViewport().SetInputAsHandled();return;}if(!StoryBarrierClick(at)&&!Go(at))RouteBlocked();GetViewport().SetInputAsHandled();
        }
    }
    internal bool Go(Vector2 at)
    {
        if(!CanExplore)return false;
        routeNotice=0;CancelBasinClick();
        if(!terrain.Can(at)&&!terrain.Can(at,NoOoluthTerrain.Upper))return QueueBasinClick(at);
        if(Foot.DistanceTo(at)<4){StopMovement();return true;}
        var route=terrain.Path(pose,at);
        if(route.Length==0)return false;
        StopMovement();routeDestination=at;
        foreach(var p in route)path.Enqueue(p);
        return true;
    }
    bool Replan()
    {
        if(routeDestination is not {} destination||reroutes++>=2){RouteBlocked();return false;}
        var route=terrain.Path(pose,destination);path.Clear();
        if(route.Length==0){RouteBlocked();return false;}
        foreach(var p in route)path.Enqueue(p);
        return true;
    }
    void Face(Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];flip=motion.X<0;
    }
    void RecoverForestWalking(float distance)
    {
        if(connected)inventory.RecoverWalking(distance,NativePrologueInventory.ForestExplorationParty(NativeProfile.NoOoluth.HizumiMissing));
    }
    internal void Tick(float dt,bool controls=true,bool layout=true)
    {
        clock+=dt;StabilizeRegion(dt);AdvanceWave(dt);AdvanceBell(dt);var last=pose;float walked=0;
        if(CanExplore&&veil.Advance(dt))Checkpoint();
        var direction=controls&&CanExplore?ExplorationMovement.Direction():Vector2.Zero;
        var sprint=CanExplore&&connected?inventory.PlanSprint(dt,Speed*dt,direction!=Vector2.Zero||path.Count>0,GameControls.SprintHeld()):(ExplorationEndurance.Frame?)null;
        float moveBudget=sprint?.Budget??Speed*dt;
        if(direction!=Vector2.Zero)
        {
            routeNotice=0;StopMovement();pose=terrain.Move(pose,direction,moveBudget);walked=pose.Foot.DistanceTo(last.Foot);
        }
        else if(CanExplore)
        {
            float budget=moveBudget;
            while(budget>0&&path.TryPeek(out var node))
            {
                float distance=pose.Foot.DistanceTo(node.Foot);
                if(distance<.001f){path.Dequeue();continue;}
                var at=pose.Foot.MoveToward(node.Foot,budget);
                if(!terrain.Segment(pose,at,out var next,1.3f))
                {
                    if(!Replan())GD.Print($"NOOOLUTH_ROUTE_STOP collision à {pose.Foot} vers {at}, hauteur={pose.Height}");
                    break;
                }
                walked+=pose.Foot.DistanceTo(next.Foot);pose=next;budget-=Mathf.Min(distance,budget);
                if(pose.Foot.DistanceTo(node.Foot)<.01f)
                {
                    if(pose.Height!=node.Height)
                    {
                        if(!Replan())GD.Print($"NOOOLUTH_ROUTE_STOP hauteur à {pose.Foot}, actuelle={pose.Height}, attendue={node.Height}");
                        break;
                    }
                    path.Dequeue();if(path.Count==0)routeDestination=null;
                }
            }
        }
        if(sprint is {} plan)inventory.CompleteSprint(plan,walked);
        RecoverForestWalking(walked);
        var motion=pose.Foot-last.Foot;float moved=motion.Length();stride+=moved;Face(motion);
        if(moved>0)
        {
            checkpointDistance+=moved;UpdateProgress(true);DiscoverClimateFeature();ApplyPendingClimate();
            if(connected&&checkpointDistance>180)Checkpoint();
            if(connected&&!NativeProfile.NoOoluth.OpeningComplete&&TryBeginOpeningAtArrival())return;
            if(TryBeginCityArrival())return;
        }
        CheckSleepingApproach();CheckShelterApproach();AdvanceBasin(dt);
        TickTown(direction);
        TickTownLife(dt);
        if(CanExplore&&moved>.01f&&Height==NoOoluthTerrain.Ground)
        {
            // A real floor crossing, independent of whether the movement is
            // from keyboard or a pointer route. The spawn just outside each
            // door is farther than this touch radius, avoiding re-entry loops.
            bool ReachedDoor(Vector2 at)=>Foot.DistanceSquaredTo(at)<last.Foot.DistanceSquaredTo(at)-.001f&&Foot.DistanceTo(at)<28;
            if(LabDoorNear&&ReachedDoor(NoOoluthLabLocation.DoorFoot)){EnterLab(0,NoOoluthLabLayout.Entry);return;}
            if(HotelDoorNear&&ReachedDoor(NoOoluthHotelLayout.CityDoor)){EnterHotel(0,NoOoluthHotelLayout.Entry);return;}
        }
        if(layout)Layout(moved,dt);
    }
    public override void _Process(double delta)
    {
        if(scenery==null||openingSampleMode||preferences.Visible)return;
        AdvanceCityFilm((float)Math.Min(delta,.06));
        if(CityActive){TickCityArrival((float)Math.Min(delta,.06));return;}
        if(WakeActive){TickWake((float)Math.Min(delta,.06));return;}
        if(DreamActive){if(dreamBattle==null){if(DreamClosing)TickDreamClosing((float)Math.Min(delta,.06));else dreamMap!.Tick((float)Math.Min(delta,.06),true);}return;}
        if(OpeningActive){TickOpening((float)Math.Min(delta,.06));if(OpeningActive)Layout(0,(float)Math.Min(delta,.06));return;}
        PollRegionalPrewarm();
        if(TryBeginCityArrival())return;
        AdvanceAstronomy((float)Math.Min(delta,.06));
        UpdateNightFilter();
        if(LabActive){if(BaseFree&&!arts.BlocksMovement)veil.Advance(Math.Min(delta,.06));if(!cartography.IsOpen)cartography.HideForCinematic(true);ApplyPendingClimate();lab!.Tick((float)Math.Min(delta,.06),currentClimate,BaseFree&&!arts.BlocksMovement,NightAmount,DawnAmount,DuskAmount);PollLabBriefing();notebookButton.Visible=menuButton.Visible=mapButton.Visible=BaseFree;artsButton.Hide();hud.QueueRedraw();return;}
        if(HotelActive){ApplyPendingClimate();float dt=(float)Math.Min(delta,.06);bool free=BaseFree&&!arts.BlocksMovement;
            if(free&&veil.Advance(dt))Checkpoint();hotel!.SetVeil(free&&veil.Active);hotel.Tick(dt,currentClimate,free,NightAmount,DawnAmount,DuskAmount);
            notebookButton.Visible=menuButton.Visible=BaseFree&&!arts.IsOpen;artsButton.Visible=BaseFree&&inventory.ArtsIntroduced;mapButton.Visible=BaseFree&&!arts.IsOpen;hud.QueueRedraw();return;}
        if(previewRoute&&path.Count==0)
        {
            if(previewWaypoints.TryDequeue(out var target))
            {
                if(!Go(target)){GD.PushError("Aperçu No’Ooluth : trajet indisponible vers "+target+" depuis "+Foot);GetTree().Quit(1);return;}
                GD.Print($"NOOOLUTH_PREVIEW_LEG {Foot} {Height} → {target}");
            }
            else if((previewEnd+=(float)delta)>1.3f){GD.Print($"NOOOLUTH_PREVIEW_DONE {Foot} {Height}");GetTree().Quit();return;}
        }
        if(tour&&!contemplation&&path.Count==0)
        {
            var marks=terrain.PlayableSectors.Select(Stand).ToArray();
            for(int i=0;i<marks.Length;i++)if(Go(marks[tourIndex++%marks.Length]))break;
        }
        Tick((float)Math.Min(delta,.06),!tour&&!previewRoute);
    }
    void Layout(float moved,float dt)
    {
        viewport=GetViewportRect().Size;
        float desired=OpeningActive?openingZoom:CityActive?CameraScale:contemplation&&panorama?.Visible!=true&&!reduced?.58f:explorationCamera.TargetScale(viewport,regionId=="city"?ExplorationCameraProfile.Middle:ExplorationCameraProfile.Wide);
        float ease=reduced||dt<=0?1:1-Mathf.Exp(-4.4f*dt);
        zoom=Mathf.Lerp(zoom,desired,ease);
        Vector2 span=viewport/zoom;
        // Keep the walker in the lower third as the canopy crosses the upper frame.
        float lift=0;
        if(colossus is {} visitor&&!reduced)
        {
            float rise=Mathf.SmoothStep(9,18,visitor.Seconds)*(1-Mathf.SmoothStep(42,53,visitor.Seconds));
            float separation=(Foot.Y-BasinAt(0,347).Y)/span.Y;
            lift=rise*Mathf.Clamp(separation-.32f,.11f,.30f);
        }
        focus=focus.Lerp(OpeningActive?openingFocus:CityActive?cityFocus:pose.Foot-Vector2.Down*(span.Y*lift)+StationView(span),ease);
        Vector2 center=ExplorationCamera.CenterFor(viewport,terrain.Extent,focus,zoom);
        world.Scale=Vector2.One*zoom;world.Position=viewport*.5f-center*zoom;
        UpdateNightFilter();
        ExplorationCharsets.Place(hero,pose.Foot,Cell,row,ExplorationCharsets.Frame(stride,moved>.01f),flip);
        hero.ZIndex=NoOoluthScenery.ActorDepth(pose);
        RefreshCalfTrail();RefreshSurveySites();RefreshGrove();RefreshBell();RefreshStation();RefreshSea();RefreshGalleries();RefreshConvoy();RefreshWaysides();RefreshShore();RefreshMarsh();
        scenery.Update(center,viewport,zoom,pose,hero,dt,CanExplore||Performing,NightAmount,DawnAmount,DuskAmount);
        RefreshTownActors();RenderTownActors(dt);
        AdvancePassage(dt);
        LayoutBasin();
        LayoutForestPassages(dt);
        bool show=CanExplore&&veil.Active&&!arts.IsOpen;veilTint.Visible=veilGround.Visible=show;nightVeilCopy.Visible=show&&nightTint.Visible;
        if(show)
        {
            veilGround.Position=pose.Foot-ExplorationVeil.GroundRadius*1.12f;
            float pulse=reduced?.75f:.75f+.12f*Mathf.Sin(clock*3.2f);
            veilGroundMaterial.SetShaderParameter("pulse",pulse);veilMaterial.SetShaderParameter("pulse",pulse);
            veilMaterial.SetShaderParameter("foot",world.Transform*pose.Foot/viewport);
            veilMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*zoom/viewport);
        }
        arts.Layout(pose.Foot,hero,dt,targets:ForestArtTargets(),applyLight:(sprite,at)=>sprite.Modulate=scenery.Tint(at));
        LayoutFieldArtMarkers();
        if(arts.Caster.Visible)
            arts.Caster.ZIndex=NoOoluthScenery.ActorDepth(new(arts.CasterFoot,pose.Height));
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!ShopOpen&&!TownTalking&&!CityActive&&!OpeningActive&&!contemplation&&!menu.Visible&&!cartography.IsOpen&&!RestModal&&!HunterPrompt&&!StoryBarrierMessageVisible&&!GroveBusy;
        if(HotelActive)artsButton.Visible=BaseFree&&inventory.ArtsIntroduced;
        if(LabActive)artsButton.Hide();
        mapButton.Visible=OpeningTutorial||notebookButton.Visible;mapButton.Disabled=OpeningActive;
        if(!cartography.IsOpen)cartography.HideForCinematic(ShopOpen||TownTalking||CityActive||(OpeningActive&&!OpeningTutorial)||contemplation||menu.Visible||notebook.IsOpen||arts.IsOpen||RestModal||GroveBusy||HunterPrompt||StoryBarrierMessageVisible||HotelActive||LabActive);
        if(OpeningActive)LayoutOpening();
        hud.QueueRedraw();
        if(cinematicUi?.Visible==true)
        {
            cinematicUi.Size=viewport;
            if(horizon!=null)
            {
                horizonTime+=dt;
                horizon.Project(panorama!,viewport,horizonTime,1,reduced);
            }
            else panorama!.Size=viewport;
            cinematicUi.QueueRedraw();
        }
    }
    static float LocalNightDarkness(NoOoluthTerrain map,Vector2 foot)=>
        map.Region(foot).ClimateKey=="dark"?1f:0f;
    void UpdateNightFilter()
    {
        if(nightTint==null)return;
        float amount=NightAmount;var elapsed=NativeProfile.NoOoluth.SeasonElapsed;
        float dawn=NoOoluthSeasonClock.Dawn(elapsed),dusk=NoOoluthSeasonClock.Dusk(elapsed);
        nightTint.Visible=(amount>.001f||dawn>.001f||dusk>.001f)&&!HotelActive&&!LabActive&&!DreamActive&&!OpeningActive;
        if(!nightTint.Visible){if(nightVeilCopy!=null)nightVeilCopy.Hide();return;}
        var size=GetViewportRect().Size;
        nightMaterial.SetShaderParameter("night_amount",amount);nightMaterial.SetShaderParameter("dawn",dawn);nightMaterial.SetShaderParameter("dusk",dusk);
        // The global clock is shared, but a sector can keep its previous
        // weather until the player evacuates an incompatible foot support.
        nightMaterial.SetShaderParameter("darkness",LocalNightDarkness(terrain,Foot));
        nightMaterial.SetShaderParameter("lantern",(world.Transform*(Foot-new Vector2(0,20)))/size);
        nightMaterial.SetShaderParameter("light_radius",new Vector2(230,150)*zoom/size);
    }
    internal void RefreshLayout()=>Layout(0,0);
    // Proof-only coordinates move along real legal segments; no production
    // relocation is exposed. The normal keyboard and click handlers use Tick.
    internal void TestWalk(Vector2 at)
    {
        if(!Go(at))throw new InvalidOperationException("Trajet No’Ooluth indisponible vers "+at+" depuis "+Foot);
        for(int i=0;i<6000&&path.Count>0;i++)
        {
            // Rendering still updates at regular checkpoints; movement and
            // swept collisions are exercised at every step.
            Tick(.06f,false,i%12==0);
            if(!terrain.Can(Foot,Height))throw new InvalidOperationException("Pied hors masque : "+Foot);
        }
        if(Foot.DistanceTo(at)>6)throw new InvalidOperationException("Trajet incomplet : "+Foot+" / "+at);
        Layout(0,0);
    }
    internal void VerifyControls()
    {
        if(!CanExplore)throw new InvalidOperationException("Commandes d’exploration indisponibles.");
        var keys=new[]{(Key.Z,Vector2.Up),(Key.Q,Vector2.Left),(Key.S,Vector2.Down),(Key.D,Vector2.Right)};
        var start=pose;bool tested=false;
        foreach(var (key,dir) in keys)
        {
            var possible=terrain.Move(start,dir,25);
            if(possible.Foot.DistanceTo(start.Foot)<8)continue;
            Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=true});Input.FlushBufferedEvents();
            for(int i=0;i<4;i++)Tick(.045f,true,false);
            Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=false});Input.FlushBufferedEvents();
            if(pose.Foot.DistanceTo(start.Foot)<8||!terrain.Can(Foot,Height))throw new InvalidOperationException("Déplacement clavier non praticable.");
            tested=true;break;
        }
        if(!tested)throw new InvalidOperationException("Aucune direction clavier praticable à l’arrivée.");
        RefreshLayout();
        // Click a legal nearby position in the actual transformed viewport,
        // then let Tick follow its real queued movement.
        var near=terrain.RecoverPose(start,terrain.Arrival);
        if(near.Foot.DistanceTo(Foot)<8||terrain.Path(pose,near.Foot).Length==0)
            throw new InvalidOperationException("Pas de clic de retour à portée.");
        _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.GetGlobalTransformWithCanvas()*near.Foot});
        for(int i=0;i<120&&path.Count>0;i++)Tick(.045f,false,false);
        if(Foot.DistanceTo(near.Foot)>3)throw new InvalidOperationException("Le clic réel ne rejoint pas sa destination.");
        RefreshLayout();
        cartography.OpenMap();if(!cartography.IsOpen)throw new InvalidOperationException("Carte indisponible.");
        var before=Foot;
        Input.ParseInputEvent(new InputEventKey{Keycode=Key.D,PhysicalKeycode=Key.D,Pressed=true});Input.FlushBufferedEvents();
        Tick(.06f,true,false);
        Input.ParseInputEvent(new InputEventKey{Keycode=Key.D,PhysicalKeycode=Key.D,Pressed=false});Input.FlushBufferedEvents();
        cartography.CloseMap();
        if(Foot!=before)throw new InvalidOperationException("Déplacement sous l’atlas.");
        GD.Print("NOOOLUTH_INPUT_OK : clavier ZQSD, clic projeté, atlas modal.");
    }
    internal void VerifyActualUpper()
    {
        var sector=terrain.PlayableSectors.Single(s=>s.Id=="roots-2");
        Vector2 lower=sector.Origin+new Vector2(1407,1015),raised=sector.Origin+new Vector2(2411.5f,273);
        if(!sector.Can(lower,NoOoluthTerrain.Ground)||sector.Can(lower,NoOoluthTerrain.Upper)||
           !sector.Can(raised,NoOoluthTerrain.Upper)||sector.Can(raised,NoOoluthTerrain.Ground))
            throw new InvalidOperationException("Appuis distincts des arches de racines invalides.");
        TestWalk(lower);
        if(Height!=NoOoluthTerrain.Ground)throw new InvalidOperationException("Le pied n’est pas à la voie basse.");
        TestWalk(raised);
        if(Height!=NoOoluthTerrain.Upper)throw new InvalidOperationException("La vraie rampe n’a pas conduit à la hauteur supérieure.");
        TestWalk(lower);
        if(Height!=NoOoluthTerrain.Ground)throw new InvalidOperationException("Le retour à la voie basse échoue.");
        GD.Print("NOOOLUTH_ROOT_HEIGHT_OK : rampe réelle, montée, retour à la voie basse.");
    }
    internal void VerifyBelvedere(NoOoluthTerrain.Sector sector)
    {
        if(sector.Belvedere is not {} b)return;
        Vector2 anchor=sector.Origin+b;
        var approach=terrain.RecoverPose(new(anchor,sector.BelvedereHeight),Foot);
        if(approach.Height!=sector.BelvedereHeight||approach.Foot.DistanceTo(anchor)>95)throw new InvalidOperationException("Belvédère sans appui proche : "+sector.Id);
        TestWalk(approach.Foot);
        if(Height!=sector.BelvedereHeight)throw new InvalidOperationException("Le belvédère nécessite sa vraie hauteur : "+sector.Id);
        Vector2 before=Foot;string height=Height;
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
        if(!contemplation)throw new InvalidOperationException("Le belvédère ne s’ouvre pas : "+sector.Id);
        Tick(.06f,true,false);
        if(Foot!=before||Height!=height)throw new InvalidOperationException("Déplacement durant la contemplation.");
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape});
        if(contemplation||Foot!=before)throw new InvalidOperationException("Le belvédère ne rend pas le contrôle.");
        GD.Print("NOOOLUTH_BELVEDERE_OK "+sector.Id);
    }
    async void ExportWorldCapture(string destination)
    {
        try
        {
            float scale=Mathf.Min(.5f,Mathf.Min(6000f/terrain.Extent.X,3600f/terrain.Extent.Y));
            Vector2 size=terrain.Extent*scale;
            var target=new SubViewport{Name="VueRégionaleDeProduction",Size=new Vector2I(Mathf.CeilToInt(size.X),Mathf.CeilToInt(size.Y)),Disable3D=true,
                TransparentBg=false,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
            AddChild(target);
            var view=new Node2D{Name="TousLesCalques",Scale=Vector2.One*scale};target.AddChild(view);
            var entire=new NoOoluthScenery(view,terrain,true,currentClimate);entire.BuildOverview();
            // The paired coordinate table uses precisely the production
            // calibrated atlas projection, never a guessed image transform.
            var projection=new NoOoluthCartography();AddChild(projection);
            projection.Configure(terrain.Extent,terrain.PlayableSectors.Select(s=>new NoOoluthCartography.Region(s.Id,s.Name,s.Center,s.AtlasUv,s.RegionId==s.Id,s.RegionId)).ToArray(),
                terrain.Routes.Select(r=>new NoOoluthCartography.Route(r.Id,r.Points)).ToArray());
            projection.HideForCinematic(true);
            foreach(var sector in terrain.PlayableSectors)
            {
                var samples=new[]{("centre",sector.Center),("NO",sector.Origin),("NE",sector.Origin+new Vector2(sector.Size.X,0)),
                    ("SO",sector.Origin+new Vector2(0,sector.Size.Y)),("SE",sector.Origin+sector.Size)};
                foreach(var (label,worldPoint) in samples)
                {
                    Vector2 uv=projection.Project(worldPoint);
                    GD.Print(FormattableString.Invariant($"NOOOLUTH_ATLAS_ANCHOR {sector.Id} {label} {worldPoint.X:0.###} {worldPoint.Y:0.###} {uv.X:0.######} {uv.Y:0.######}"));
                }
            }
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            using var img=target.GetTexture().GetImage();
            if(img==null||img.IsEmpty()||img.SavePng(destination)!=Error.Ok)
                throw new IOException("Capture de la carte régionale impossible.");
            GD.Print($"NOOOLUTH_WORLD_CAPTURE_OK {img.GetWidth()}x{img.GetHeight()} pour {terrain.Extent.X}x{terrain.Extent.Y}, {entire.ActiveCount} secteurs, {destination}");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Capture régionale No’Ooluth : "+ex);GetTree().Quit(1);}
    }
    async void ExportCapture(string destination)
    {
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var img=GetViewport().GetTexture().GetImage();
        if(img.SavePng(destination)!=Error.Ok)GD.PushError("Capture No’Ooluth impossible : "+destination);
        else GD.Print("NOOOLUTH_CAPTURE_OK "+destination);
        GetTree().Quit();
    }
    void VerifyContinuation(string stage)
    {
        try
        {
            if(!connected||NativeProfile.DisplayName!="Alix"||Foot.DistanceTo(terrain.Arrival)>1||RegionId!="canopy"||Height!=NoOoluthTerrain.Ground||!OpeningActive||CanExplore)
                throw new InvalidOperationException("Raccord de l’Acte II invalide.");
            NativePrologueTravel.VerifyBag(GetTree());
            if(!terrain.PlayableSectors.Single(s=>s.Id=="marsh-2").Plate.Contains("noooluth-regional"))
                throw new InvalidOperationException("Ancienne forêt chargée dans la campagne.");
            VerifyOpening();NativePrologueTravel.UpdateProofBag(GetTree());
            TestWalk(terrain.Arrival);
            var position=Foot;var before=NativeProfile.NoOoluth.Export();
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Frost),"Le climat de campagne doit changer sur un appui sûr.");
            var snapshot=NativePrologueTravel.DestinationNoOoluth(Foot,campArrival);
            CheckClimate(NativePrologueSave.Valid(snapshot)&&snapshot.NoOoluth?.Climate=="frost"&&Foot==position&&
                snapshot.NoOoluth.ExploredCells!.ToHashSet().IsSupersetOf(before.ExploredCells!),"Climat, appui et connaissance de campagne non conservés.");
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Retour en accalmie impossible.");
            NoOoluthStoryBarriers.Verify(regionalRegistry);
            CheckClimate(terrain.StoryBarriersEnabled,"Les barrières doivent rester actives après changement climatique.");
            GD.Print("NOOOLUTH_CANONICAL_CAMPAIGN_OK : arrivée, terrain climatique, sauvegarde et retour en accalmie.");
            if(stage=="noooluth-after-prologue")
            {
                if(GetTree().Root.HasMeta("prologue_completed_save"))
                {
                    string file=GetTree().Root.GetMeta("prologue_completed_save").AsString();
                    try
                    {
                        if(NativePrologueSave.Read(file) is not {Scene:"corridor",Completed:true})throw new InvalidOperationException("Checkpoint du prologue non conservé.");
                    }
                    finally{try{File.Delete(file);}catch(IOException){}}
                }
                GD.Print("PROLOGUE_END_CONTINUATION_OK");
            }
            else GD.Print("NOOOLUTH_TITLE_RESUME_OK");
            // Really load an archive written after the scene: the next scene
            // initialization must not replay it or restore the missing ally.
            var completed=NativePrologueTravel.DestinationNoOoluth(Foot,campArrival);
            var openingSaveFile=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-opening-resume-"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                if(!NativePrologueSave.Write(completed,openingSaveFile))throw new IOException("Sauvegarde de la scène impossible.");
                NativeProfile.Resume=NativePrologueSave.Read(openingSaveFile)??throw new InvalidDataException("Reprise de la scène impossible.");
            }
            finally{System.IO.File.Delete(openingSaveFile);}
            NativePrologueTravel.SetStage(GetTree(),"noooluth-post-opening-reload");
            CallDeferred(nameof(ReloadOpeningProof));
        }
        catch(Exception ex){GD.PushError("Preuve raccord No’Ooluth : "+ex);GetTree().Quit(1);}
    }
    void ReloadOpeningProof()
    {
        if(GetTree().ChangeSceneToFile(NativeProfile.NoOoluthScene)!=Error.Ok){GD.PushError("Rechargement de No’Ooluth impossible.");GetTree().Quit(1);}
    }
    void VerifyPostOpeningReload()
    {
        try
        {
            if(!connected||OpeningActive||!CanExplore||!NativeProfile.NoOoluth.OpeningComplete||!NativeProfile.NoOoluth.HizumiMissing||
                Party().Length!=3||Party().Any(p=>p.Key=="mane")||!terrain.StoryBarriersEnabled||arts.SelectOwner("mane")||
                cartography.EventAccess("story-hizumi-missing")!=NoOoluthCartography.Access.Open)
                throw new InvalidOperationException("La reprise doit conserver l’absence et ne pas rejouer le récit.");
            NativePrologueTravel.VerifyBag(GetTree());
            GD.Print("NOOOLUTH_OPENING_RELOAD_OK : scène non rejouée, trois alliés, absence durable et carte conservée.");
            // A save made in the published forest before the new opening
            // must retain its location and party until it reaches the entry.
            var old=new NoOoluthProgress();old.EnterRegion("marsh",NoOoluthTerrain.Ground);
            var oldFoot=new Vector2(1992,3600);
            if(!terrain.Can(oldFoot))throw new InvalidOperationException("Ancien point de reprise impraticable.");
            NativeProfile.Resume=NativePrologueTravel.DestinationNoOoluth(oldFoot,campArrival) with {NoOoluth=old.Export() with{Version=3}};
            NativePrologueTravel.SetStage(GetTree(),"noooluth-legacy-deep-reload");
            CallDeferred(nameof(ReloadOpeningProof));
        }
        catch(Exception ex){GD.PushError("Reprise post-ouverture : "+ex);GetTree().Quit(1);}
    }
    void VerifyDeepLegacyReload()
    {
        try
        {
            if(!connected||OpeningActive||!CanExplore||NativeProfile.NoOoluth.OpeningComplete||NativeProfile.NoOoluth.HizumiMissing||
                Party().Length!=4||Foot.DistanceTo(new Vector2(1992,3600))>1||RegionId!="marsh")
                throw new InvalidOperationException("Une sauvegarde antérieure au récit ne doit pas être téléportée ou perdre Hizumi.");
            GD.Print("NOOOLUTH_LEGACY_DEEP_RESUME_OK : position et groupe conservés jusqu’au retour à l’entrée.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Reprise ancienne en forêt : "+ex);GetTree().Quit(1);}
    }
    void VerifyOpeningPreview()
    {
        try{VerifyOpening();GetTree().Quit();}
        catch(Exception ex){GD.PushError("Preuve ouverture : "+ex);GetTree().Quit(1);}
    }
    void VerifyTraversals()
    {
        try{NoOoluthTraversalProof.Verify(regionalRegistry);GetTree().Quit();}
        catch(Exception ex){GD.PushError("Preuve douze traversées : "+ex);GetTree().Quit(1);}
    }
    void VerifyEcology()
    {
        try{NoOoluthEcologyProof.VerifyAll(regionalRegistry);NoOoluthEcologyProof.VerifyScene(this);VerifyPassage();GetTree().Quit();}
        catch(Exception ex){GD.PushError("Preuve écologie : "+ex);GetTree().Quit(1);}
    }
    internal int EcologySprites=>scenery.EcologySprites;
    internal int EcologySpritesFor(string habitat)=>scenery.EcologySpritesFor(habitat);
    internal void EcologyTestTick(float dt)=>Layout(0,dt);
    internal bool EcologyTestClimate(NoOoluthWeather.Climate next)=>ApplyClimate(next);
    void VerifyRuntime()
    {
        try{NoOoluthRuntimeProof.Verify(this);GetTree().Quit();}
        catch(Exception ex){GD.PushError("Preuve No’Ooluth : "+ex);GetTree().Quit(1);}
    }
}
