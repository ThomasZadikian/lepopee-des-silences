using Godot;
using System.Text.Json;

/// <summary>Isolated presentation of the next Temple room. It never writes or replaces a campaign save.</summary>
public partial class TempleFolie : Node2D
{
    [Signal] public delegate void ThresholdRequestedEventHandler(string side);

    const float Speed=185;
    const float ArrivalDuration=4.2f;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    NativePrologueInventory inventory=new();
    readonly Queue<Vector2> path=new();
    TempleAtriumScenery scenery=null!;
    Node2D world=null!;
    Sprite2D hero=null!,veilGround=null!;
    TempleFolieLights lights=null!;
    ExplorationPassageMarker[] passages=[];
    PointLight2D Lantern=>lights.Lantern;
    ColorRect voile=null!,fade=null!;
    ShaderMaterial voileMaterial=null!,groundMaterial=null!;
    ExplorationVeil veil=null!;
    ExplorationArtPalette arts=null!;
    ExplorerNotebook notebook=null!;
    NativeConversationOverlay menu=null!;
    ExplorationArrivalDialogue arrivalDialogue=null!;
    Control hud=null!;
    Button notebookButton=null!,artsButton=null!,menuButton=null!;
    Vector2 extent,foot,entrance,exit,viewport,cameraFocus,arrivalMark;
    float steps,elapsed,arrivalClock,cameraZoom=1;
    int row;
    bool flip,arriving,overviewCapture,connected,transitioning,encounterOpening,battleSaveFailed;
    int campArrival=2;
    bool FlowProof=>OS.GetCmdlineUserArgs().Contains("--folie-flow-smoke");
    bool EncounterProof=>OS.GetCmdlineUserArgs().Contains("--folie-encounter-flow-smoke");
    string? capture;

    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"folie",()=>foot);
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/folie.json"));
            var data=doc.RootElement;
            extent=new(data.GetProperty("width").GetSingle(),data.GetProperty("height").GetSingle());
            viewport=GetViewportRect().Size;
            entrance=Point(data.GetProperty("entrance"));exit=Point(data.GetProperty("exit"));
            if(entrance.X>=extent.X*.5f||entrance.Y>=extent.Y*.5f)
                throw new InvalidDataException("L’escalier d’arrivée doit être au nord-ouest.");
            arrivalMark=Point(data.GetProperty("arrival").GetProperty("marks")[0]);
            foot=entrance;cameraFocus=extent*.5f;
            var args=OS.GetCmdlineUserArgs();
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"folie"};
            if(connected)
            {
                if(!NativePrologueSave.Valid(resume))throw new InvalidOperationException("La sauvegarde Folie n’est pas valide.");
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                inventory.VisitTempleRoom("folie");inventory.AnchorDiscovery(NativePrologueInventory.TempleExplorationQuest,entrance);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
            }
            else inventory.IntroduceArtsFromStory(); // Preview uses an entirely separate inventory.
            veil=new(()=>inventory.ArtsIntroduced,()=>inventory);
            world=new Node2D{Name="ChambrePeinte"};AddChild(world);
            scenery=new(world,data,extent,reduced,["luminaires"]);
            BuildOcclusions(data);
            lights=new(world,scenery,data,extent,reduced,connected||args.Contains("--folie-dark"));
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            BuildUi();
            arrivalDialogue=new(this,world,hud,scenery.Grid,TempleScene.HeroCellSize,reduced);
            BuildRoomFinds(data);
            folieAnnexMarkers=TempleAnnexLinks.Mount(world,"folie",scenery.Grid,arrivalMark,reduced);
            passages=[new(world,"Entree",arrivalMark,entrance,scenery.Grid,reduced),
                new(world,"Sortie",arrivalMark,exit,scenery.Grid,reduced)];
            if(connected&&inventory.FolieEncounters.Presented)
            {
                var restored=new Vector2(resume!.X,resume.Y);
                foot=scenery.Grid.Recover(restored,arrivalMark);
            }
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.None,()=>foot,
                ()=>connected&&CanExplore&&!arts.BlocksMovement,SaveFolie,live:connected,radarGrid:()=>scenery.Grid);
            Face(exit-entrance);
            Layout(0,0);
            if(ExplorationMapAudit.Start(this,world,scenery.Grid,extent,entrance,"folie",exit,arrivalMark))return;
            if(connected)
            {
                NativePrologueTravel.Arrive(this,"folie",!inventory.FolieEncounters.Presented||inventory.FolieEncounters.Pending,FolieLeg(TempleAnnexLinks.ArrivalDoor("folie",foot,foot.DistanceTo(exit)<160?exit:entrance),foot));
                if(inventory.FolieEncounters.Pending){BeginEncounter();return;}
                if(!inventory.FolieEncounters.Presented)StartArrival();
                if(args.Contains("--grotte-flow-smoke")){CallDeferred(nameof(VerifyGrottoPassage));return;}
                if(FlowProof){CallDeferred(nameof(VerifyFlow));return;}
                if(EncounterProof){CallDeferred(nameof(VerifyEncounterFlow));return;}
                return;
            }
            if(args.Contains("--folie-smoke")){Verify();GetTree().Quit();return;}
            int loot=Array.IndexOf(args,"--folie-find-capture");
            if(loot>=0)
            {
                var find=roomFinds.Single(f=>f.Site==NativePrologueInventory.FolieFragmentSite);
                foot=find.Foot+new Vector2(32,0);cameraFocus=foot;cameraZoom=1.10f;
                Layout(0,0);CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(loot+1)??"user://folie-find.png");return;
            }
            int overview=Array.IndexOf(args,"--folie-capture"), cinema=Array.IndexOf(args,"--folie-arrival-capture");
            if(overview>=0){overviewCapture=true;CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(overview+1)??"user://folie.png");return;}
            if(cinema>=0||args.Contains("--folie-arrival-preview")||args.Contains("--folie"))
            {
                capture=cinema<0?null:args.ElementAtOrDefault(cinema+1)??"user://folie-arrival.png";
                StartArrival();
            }
        }
        catch(Exception ex){GD.PushError("Folie : "+ex);GetTree().Quit(1);}
    }

    static Vector2 Point(JsonElement data)=>new(data[0].GetSingle(),data[1].GetSingle());
    bool CanExplore=>!arriving&&!arrivalDialogue.Active&&!transitioning&&!encounterOpening&&!inventory.FolieEncounters.Pending&&!notebook.IsOpen&&!menu.Visible;
    ExplorerNotebook.Entry[] Party()=>ExplorerNotebook.Party(connected?NativeProfile.DisplayName:"Porteur",4,inventory);

    void BuildOcclusions(JsonElement data)
    {
        if(data.TryGetProperty("occlusions",out var masks))
        foreach(var mask in masks.EnumerateArray())
        {
            var id=mask.GetProperty("role").GetString()!;
            var shape=mask.GetProperty("polygon").EnumerateArray().Select(p=>Point(p)*extent).ToArray();
            if(shape.Length<3)throw new InvalidDataException("Masque de profondeur incomplet : "+id);
            world.AddChild(new Polygon2D{Name=id,Polygon=shape,Texture=scenery.Plate,
                UV=shape.Select(p=>p/extent*scenery.Plate.GetSize()).ToArray(),
                ZIndex=TempleAtriumScenery.Depth(mask.GetProperty("depth").GetSingle()*extent.Y)+2,
                TextureFilter=CanvasItem.TextureFilterEnum.Linear});
        }
    }

    void BuildUi()
    {
        var lay=new CanvasLayer{Layer=2};AddChild(lay);
        hud=new Control{Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore};lay.AddChild(hud);
        hud.Draw+=()=>{
            if(battleSaveFailed&&!arriving&&!arrivalDialogue.Active&&!transitioning&&!encounterOpening&&!notebook.IsOpen&&!menu.Visible)
            {
                NativeUi.DrawPanel(hud,NativeUi.ExplorationNotification);
                hud.DrawString(ThemeDB.FallbackFont,NativeUi.ExplorationNotification.Position+new Vector2(14,32),"Sauvegarde impossible · F5 pour réessayer.",HorizontalAlignment.Left,NativeUi.ExplorationNotification.Size.X-28,NativeTypography.Body,NativeUi.Text);
            }
            if(!CanExplore)return;
            NativeUi.DrawExplorationTitle(hud,"Chambre de la Folie");

            NativeUi.DrawVeilTimer(hud,veil);
            if(!arts.BlocksMovement&&(InteractionApproach.Reaches(foot,entrance,scenery.Grid)||InteractionApproach.Reaches(foot,exit,scenery.Grid)||
                connected&&TempleAnnexLinks.Near("folie",foot,scenery.Grid)!=null))NativeUi.DrawInteractionHint(hud,hud.Size);
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>arts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,Party,SaveFolie,()=>inventory.ArtsIntroduced,()=>{if(veil.Toggle()&&veil.Active)ExplorationSoundscape.Cue(this,"veil");SaveFolie();},()=>veil.Active,()=>inventory);
        hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue("Traversez les galeries obscures jusqu’à la prochaine grotte.",inventory,"Chambre de la Folie"),()=>connected&&CanExplore&&!arts.BlocksMovement);
        menu=new NativeConversationOverlay(viewport);hud.AddChild(menu);menu.Hide();
        menu.AddChoice("Sauvegarder",OpenManualSave);
        menu.AddChoice("Reprendre",()=>menu.Hide());
        menu.AddChoice("Retour au titre",()=>{if(!connected||TryCheckpoint())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);});
        var veilLayer=new CanvasLayer{Layer=1};AddChild(veilLayer);
        voileMaterial=ExplorationVeilMaterials.Overlay();
        voile=new ColorRect{Material=voileMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        veilLayer.AddChild(voile);voile.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        voileMaterial.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        var white=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);white.Fill(Colors.White);
        groundMaterial=ExplorationVeilMaterials.Ground();
        veilGround=new Sprite2D{Name="SolVoile",Texture=ImageTexture.CreateFromImage(white),Centered=false,
            Scale=ExplorationVeil.GroundRadius*1.12f,Material=groundMaterial,ZIndex=-1998,Visible=false};
        world.AddChild(veilGround);
        arts=new ExplorationArtPalette(this,world,hud,()=>CanExplore,Party,veil,SaveFolie,path.Clear,p=>scenery.Grid.Can(p),-1997,1,reduced,()=>inventory);
        var fadeLayer=new CanvasLayer{Layer=25};AddChild(fadeLayer);
        fade=new ColorRect{Color=Colors.Black,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        fadeLayer.AddChild(fade);fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
    }

    void OpenManualSave()
    {
        if(!connected||arriving||arrivalDialogue.Active||transitioning||encounterOpening||inventory.FolieEncounters.Pending||notebook.IsOpen||arts.BlocksMovement)return;
        menu.Hide();path.Clear();pendingFind=null;NativeManualSaveOverlay.Open(this,NativePrologueTravel.Destination("folie",foot,4,campArrival));
    }
    void OpenMenu()
    {
        if(!CanExplore)return;
        path.Clear();pendingFind=null;arts.CancelContext();
        menu.PresentPause(notebook,menu.Hide);
    }
    void StartArrival()
    {
        path.Clear();
        var route=scenery.Grid.Path(entrance,arrivalMark);
        if(route.Length==0)throw new InvalidDataException("Le trajet d’arrivée dans l’escalier nord-ouest est bloqué.");
        foreach(var cell in route)path.Enqueue(cell);
        foot=entrance;arrivalClock=0;arriving=true;fade.Show();Layout(0,0);
    }
    ExplorationArrivalDialogue.Line[] WarningLines()=>[
        new("Hizumi Mastore","Attendez… Je ressens plusieurs présences dans cette pièce. Je ne saurais dire ce dont il s’agit, mais elles ne me semblent pas bienveillantes. Restons sur nos gardes.","mane"),
        new("Tutoriel","Dans certaines zones, des ennemis peuvent surgir au cours de vos déplacements. Pensez à surveiller l’état de votre groupe avant de poursuivre votre exploration.")
    ];
    void FinishArrival()
    {
        path.Clear();arriving=false;fade.Hide();
        if(foot.DistanceTo(arrivalMark)>18)foot=arrivalMark;
        if(!inventory.FolieEncounters.Presented)
        {
            arrivalDialogue.Begin(foot,[new(624,610),new(616,706),new(544,565)],WarningLines(),()=>{
                if(connected){inventory.FolieEncounters.MarkPresented();SaveFolie();}
                Layout(0,0);
            });
        }
        Layout(0,0);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if(transitioning||encounterOpening)return;
        if(connected&&inventory.FolieEncounters.Pending)
        {
            if(battleSaveFailed&&e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.F5})BeginEncounter();
            return;
        }
        if(arriving)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.Escape or Key.Enter or Key.Space)FinishArrival();
            return;
        }
        if(arrivalDialogue.HandleInput(e))return;
        if(menu.Visible)
        {
            if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})menu.Hide();
            return;
        }
        if(notebook.HandleHotkey(e)||notebook.IsOpen||arts.HandleInput(e))return;
        if(e is InputEventKey{Pressed:true,Echo:false} key)
        {
            if(key.IsActionPressed(GameControls.Cancel))OpenMenu();
            if(key.IsActionPressed(GameControls.Save))OpenManualSave();
            if(GameControls.Interact(key)&&!arts.BlocksMovement)
            {
                // Integration hook only; no preview scene automatically changes the traversal.
                if(FindNear() is {} find){CollectRoomFind(find,true);return;}
                if(connected&&TempleAnnexLinks.Near("folie",foot,scenery.Grid) is {} annex){Go(annex.Threshold);return;}
                if(InteractionApproach.Reaches(foot,entrance,scenery.Grid)){if(connected)Go(entrance);else EmitSignal(SignalName.ThresholdRequested,"entrance");}
                else if(InteractionApproach.Reaches(foot,exit,scenery.Grid)){if(connected)Go(exit);else EmitSignal(SignalName.ThresholdRequested,"exit");}
            }
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(FindAt(at) is {} find)ApproachFind(find);else if(connected&&TempleAnnexLinks.At("folie",at) is {} annex)Go(annex.Threshold);else Go(at);
        }
    }

    void EnterAnnex(TempleAnnexLinks.Link annex)
    {
        transitioning=true;path.Clear();pendingFind=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination(annex.Key,annex.Entry,4,campArrival),FolieLeg(foot,annex.Threshold));
    }
    void Go(Vector2 at)
    {
        if(!CanExplore||arts.BlocksMovement||!scenery.Grid.Can(at))return;
        pendingFind=null;
        var route=scenery.Grid.Path(foot,at);
        if(route.Length==0)return;
        path.Clear();foreach(var cell in route)path.Enqueue(cell);
    }
    public override void _Process(double delta)
    {
        if(scenery==null||transitioning||encounterOpening)return;
        Tick((float)Math.Min(delta,.06),true);
    }
    void Tick(float dt,bool controls)
    {
        elapsed+=dt;
        if(arriving)
        {
            arrivalClock+=dt;
            var old=foot;
            if(arrivalClock>=(reduced?.35f:2.7f))FollowPath(dt);
            var arrivalMotion=foot-old;float arrivingDistance=arrivalMotion.Length();
            if(arrivingDistance>.01f){steps+=arrivingDistance;Face(arrivalMotion);}
            Layout(arrivingDistance,dt);
            if(capture!=null&&arrivalClock>=(reduced?.5f:1.04f))
            {string filename=capture;capture=null;CallDeferred(nameof(ExportCapture),filename);}
            if(arrivalClock>=(reduced?.65f:ArrivalDuration)&&path.Count==0)FinishArrival();
            return;
        }
        if(arrivalDialogue.Active){arrivalDialogue.Tick(dt);Layout(0,dt);return;}
        var previous=foot;float travelled=0;
        if(CanExplore&&!arts.BlocksMovement)
        {
            if(veil.Advance(dt))SaveFolie();
            var keys=controls?ExplorationMovement.Direction():Vector2.Zero;
            if(keys!=Vector2.Zero)
            {
                path.Clear();pendingFind=null;foot=ExplorationMovement.Move(foot,keys,Speed*dt,scenery.Grid.Can);
                travelled=foot.DistanceTo(previous);
            }
            else travelled=FollowPath(dt);
        }
        var motion=foot-previous;float moved=motion.Length();
        if(moved>.01f){steps+=moved;Face(motion);}
        // A map boundary reached on the exact step of an encounter takes
        // precedence. The pending combat must not trap a player on the
        // threshold after victory; retain the meter for the next visit.
        if(connected&&CanExplore&&TempleAnnexLinks.Reached("folie",previous,foot,scenery.Grid) is {} annex){EnterAnnex(annex);return;}
        if(connected&&ExplorationPassageSequence.Reached(previous,foot,entrance,scenery.Grid)){ReturnToLentilles();return;}
        if(connected&&ExplorationPassageSequence.Reached(previous,foot,exit,scenery.Grid)){EnterGrotto();return;}
        if(connected&&travelled>0&&!FlowProof)
        {
            distanceSinceSave+=travelled;
            if(inventory.FolieEncounters.ObserveMovement(travelled)){BeginEncounter();return;}
            if(distanceSinceSave>=150){SaveFolie();distanceSinceSave=0;}
        }
        if(pendingFind is {} find&&foot.DistanceTo(find.Foot)<=22)CollectRoomFind(find);
        Layout(moved,dt);
    }
    ExplorationPassageSequence.Walk FolieLeg(Vector2 from,Vector2 to)=>new(world,hero,scenery.Grid,from,to);
    float FollowPath(float dt)
    {
        foot=ExplorationMovement.Follow(foot,path,Speed*dt,scenery.Grid.Can,out var travelled);
        return travelled;
    }
    void Face(Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];flip=motion.X<0;
    }
    void Layout(float moved,float dt)
    {
        viewport=GetViewportRect().Size;
        float fit=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y);
        var focus=extent*.5f;float zoom=1;
        if(arriving&&!reduced)
        {
            float pan=Mathf.SmoothStep(0,1,(arrivalClock-.60f)/2.55f);
            focus=(entrance-new Vector2(0,76)).Lerp(extent*.5f,pan);
            zoom=Mathf.Lerp(1.46f,1,Mathf.SmoothStep(0,1,(arrivalClock-.85f)/2.6f));
            cameraFocus=focus;cameraZoom=zoom;
        }
        else if(!reduced&&!overviewCapture)
        {
            float ease=1-Mathf.Exp(-3.8f*dt);
            cameraFocus=cameraFocus.Lerp(arrivalDialogue.Active?foot:(extent*.5f).Lerp(foot,.65f),ease);
            cameraZoom=Mathf.Lerp(cameraZoom,arrivalDialogue.Active?1.62f:1.10f,ease);
            focus=cameraFocus;zoom=cameraZoom;
        }
        world.Scale=Vector2.One*(fit*zoom);
        var min=viewport-extent*world.Scale;var want=viewport*.5f-focus*world.Scale;
        world.Position=new(min.X>0?min.X*.5f:Mathf.Clamp(want.X,min.X,0),min.Y>0?min.Y*.5f:Mathf.Clamp(want.Y,min.Y,0));
        ExplorationCharsets.Place(hero,foot,TempleScene.HeroCellSize,row,ExplorationCharsets.Frame(steps,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        lights.Update(foot,TempleScene.HeroCellSize/128,flip,dt);
        scenery.Update(foot,dt,zoom-1,flip,cameraFocus:arriving?focus:foot);
        if(arriving)fade.Modulate=new Color(1,1,1,1-Mathf.SmoothStep(0,reduced?.55f:.58f,arrivalClock));
        bool ritual=CanExplore&&veil.Active&&!arts.IsOpen;
        voile.Visible=veilGround.Visible=ritual;
        if(ritual)
        {
            var radius=ExplorationVeil.GroundRadius*1.12f;
            veilGround.Position=foot-radius;
            float pulse=reduced?.75f:.75f+.12f*Mathf.Sin(elapsed*3.2f);
            groundMaterial.SetShaderParameter("pulse",pulse);
            voileMaterial.SetShaderParameter("pulse",pulse);
            voileMaterial.SetShaderParameter("foot",(world.Transform*foot)/viewport);
            voileMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale.X/viewport);
        }
        arts.Layout(foot,hero,dt,[]);
        lights.UpdateCompanions(world,arrivalDialogue.Active?arrivalDialogue.VisibleCompanions:arts.Caster.Visible?[(arts.CasterFoot,arts.Caster.Scale.X)]:[]);
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!arriving&&!arrivalDialogue.Active&&!menu.Visible&&!inventory.FolieEncounters.Pending&&!transitioning;
        LayoutRoomFinds();
        foreach(var passage in passages)passage.Update(elapsed,!arriving&&!arrivalDialogue.Active&&!transitioning&&!encounterOpening&&!notebook.IsOpen&&!menu.Visible&&!arts.BlocksMovement);
        LayoutFolieAnnexPassages();
        hud.QueueRedraw();
    }

    void Verify()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        var native=NativeProfile.Inventory;var saved=native.Export();
        FolieEncounterMeter.Verify();
        PrologueVisualChecks.VerifyLive(this,"folie",hero);
        Require(scenery.LayerCount==16&&scenery.Pieces.Any(p=>p.Drift!=0),"Seize couches rendues et au moins un plan parallaxe requis.");
        Require(scenery.Grid.Can(entrance)&&scenery.Grid.Can(exit)&&scenery.Grid.Path(entrance,exit).Length>1,"Seuils praticables et reliés requis.");
        Require(world.GetChildren().OfType<Node2D>().Count(n=>n.Name.ToString().StartsWith("ReperePassage",StringComparison.Ordinal))==2&&
            passages.Select(p=>p.Threshold).ToHashSet().SetEquals([entrance,exit])&&
            passages.All(p=>scenery.Grid.Can(p.Node.Position)&&p.Node.Position.DistanceTo(p.Threshold)<90&&p.Node.ZIndex<hero.ZIndex&&
                p.Direction.Dot((p.Threshold-p.Node.Position).Normalized())>.99f&&p.Node.GetChildCount()==0),
            "Les deux repères doivent épouser les seuils existants sans lumière ni obstacle additionnels.");
        float firstPhase=passages[0].Phase;
        passages[0].Update(1,true);
        Require(reduced?firstPhase==passages[0].Phase:Mathf.Abs(firstPhase-passages[0].Phase)>.02f,
            "La pulsation est discrète et respecte le mouvement réduit.");
        GD.Print("FOLIE_PASSAGE_MARKERS_OK : entrée et sortie, repères ancrés au sol, pulsation et mouvement réduit.");
        Require(lights.Motes.Count is >=4 and <=7&&lights.Motes.All(p=>p.Light.ShadowEnabled==lights.UsesProjectedShadows&&p.Light.Texture!=null)
            &&world.GetChildren().OfType<PointLight2D>().Count()==lights.Motes.Count+1&&
            !scenery.Pieces.Any(p=>p.Group=="luminaires"),"Les particules et la lanterne doivent être les seules lumières.");
        var positions=lights.Motes.Select(m=>m.Light.Position).ToArray();
        var drift=scenery.Pieces.First(p=>p.Drift!=0);
        var original=drift.Sprite.Position;
        StartArrival();var initialCamera=world.Position;var start=foot;
        Go(exit);
        for(int i=0;i<(reduced?6:52);i++)Tick(.05f,false);
        Require(lights.Motes.Select(m=>m.Light.Position).Zip(positions).All(pair=>reduced?pair.First==pair.Second:pair.First.DistanceTo(pair.Second)>.1f)
            &&lights.Motes.All(m=>m.Light.Position==m.Core.Position&&m.Light.Position==m.Halo.Position),
            "Les particules lumineuses doivent évoluer indépendamment de la caméra (ou rester stables en mouvement réduit).");
        Require(foot==start,"La caméra d’arrivée ne doit pas déplacer le Porteur.");
        if(!reduced)
            Require(initialCamera.DistanceTo(world.Position)>.1f&&original.DistanceTo(drift.Sprite.Position)>.1f,
                "La vraie caméra et le décor doivent répondre séparément à l’arrivée.");
        for(int i=0;i<200&&arriving;i++){Tick(.05f,false);Require(scenery.Grid.Can(foot),"Présentation hors escalier praticable.");}
        Require(!arriving&&foot.DistanceTo(arrivalMark)<24,"Le Porteur doit descendre le vrai escalier.");
        arrivalDialogue.VerifyPages(dt=>Tick(dt,false),_UnhandledInput,WarningLines(),()=>Require(!CanExplore&&!inventory.FolieEncounters.Presented,"Prévisualisation de l’avertissement verrouillée."));
        Require(CanExplore&&!inventory.FolieEncounters.Presented,"La prévisualisation rend la main sans modifier le compteur réel.");
        var before=Lantern.Position;var followStart=world.Position;
        Go(exit);
        for(int i=0;i<700&&path.Count>0;i++){Tick(.05f,false);Require(scenery.Grid.Can(foot),"Sortie du masque.");}
        Require(foot.DistanceTo(exit)<24&&Lantern.Position.DistanceTo(before)>75&&Lantern.ShadowEnabled==lights.UsesProjectedShadows
            &&Lantern.Position.DistanceTo(foot)<65,"Le trajet et la lumière mobile doivent suivre le Porteur.");
        Require(reduced||followStart.DistanceTo(world.Position)>1,"La caméra de marche doit suivre le Porteur.");
        Go(entrance);
        for(int i=0;i<700&&path.Count>0;i++)Tick(.05f,false);
        Require(foot.DistanceTo(entrance)<24,"Le chemin de retour doit être libre.");
        int mana=inventory.Mana;
        veil.Advance(10);Require(arts.SelectOwner("porteur")&&veil.Active&&inventory.Mana==mana,"La palette doit agir sur la prévisualisation.");
        VerifyRoomFinds();
        Require(ReferenceEquals(native,NativeProfile.Inventory)&&NativePrologueInventory.Equivalent(saved,native.Export()),
            "La prévisualisation ne doit pas modifier l’inventaire réel.");
        Require(lights.UsesProjectedShadows!=OS.GetCmdlineUserArgs().Contains("--folie-dark"),"La variante sombre n’utilise pas d’ombres projetées anguleuses.");
        GD.Print($"TEMPLE_FOLIE_OK : {scenery.LayerCount} couches, {scenery.WalkableCells} cellules, arrivée NO, aller/retour, particules bleues, lanterne, ombre mobile, Arts isolés.");
    }
    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);
        GD.Print("Folie capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
