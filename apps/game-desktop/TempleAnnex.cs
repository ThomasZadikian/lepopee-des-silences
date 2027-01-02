using Godot;
using System.Text.Json;

// Same traversal, notebook, Art palette, character scale and checkpoint
// contract as existing temple rooms. Contents are deliberately inert.
public partial class TempleAnnex : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    [Export] public string RoomId {get;set;}="";
    TempleAnnexLinks.Link link=null!;
    Node2D world=null!;
    TempleAtriumScenery scenery=null!;
    AnnexArt? dressing;
    TempleSupplyChest? supplyChest;
    SceneGatherables? gatherables;
    PicturalCharacterLight light=null!;
    TempleFolieLights? darkLights;
    Sprite2D hero=null!;
    Control hud=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette arts=null!;
    NativeConversationOverlay menu=null!;
    Button artButton=null!,notebookButton=null!,menuButton=null!;
    ExplorationVeil veil=null!;
    ExplorationPassageMarker exitMarker=null!;
    readonly Queue<Vector2> path=new();
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    Vector2 extent,foot;
    float steps,elapsed;
    int row=3,campArrival=2,encounterLevel=1;
    bool flip,transitioning,connected,encounterOpening;
    float encounterSaveDistance;
    bool EncounterEnabled=>connected&&AnnexEncounterLedger.Eligible(link.Key)&&!OS.GetCmdlineUserArgs().Contains("--annex-flow-smoke")&&!OS.GetCmdlineUserArgs().Contains("--world-clock-smoke");
    static readonly int[] Rows=[0,1,2,4,3];
    CampGrid Grid=>scenery.Grid;
    bool CanExplore=>!encounterOpening&&!transitioning&&!menu.Visible&&!notebook.IsOpen&&!arts.BlocksMovement&&!LibraryDialogueOpen&&!RelicDialogueOpen&&!PrayerDialogueOpen;

    public override void _Ready()
    {
        try
        {
            link=TempleAnnexLinks.Find("annexe-"+RoomId)??throw new InvalidDataException("Annexe inconnue.");
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/"+link.MapPath));
            var data=doc.RootElement;
            extent=new(data.GetProperty("width").GetSingle(),data.GetProperty("height").GetSingle());
            if(extent!=link.RoomSize)throw new InvalidDataException("Dimensions de l’annexe incohérentes.");
            world=new Node2D{Name="ChambrePeinte"};AddChild(world);
            scenery=new(world,data,extent,reduced,RoomId=="chambre-cachee"?["luminaires"]:null);
            if(RoomId=="chambre-cachee")darkLights=new(world,scenery,data,extent,reduced,true);
            // Any tall painted architecture within the room is cut back into
            // actual depth-sorted silhouettes, if present in its map contract.
            if(data.TryGetProperty("occlusions",out var masks))
                foreach(var o in masks.EnumerateArray())
                {
                    var polygon=o.GetProperty("polygon").EnumerateArray().Select(p=>new Vector2(p[0].GetSingle(),p[1].GetSingle())*extent).ToArray();
                    world.AddChild(new Polygon2D{Polygon=polygon,Texture=scenery.Plate,
                        UV=polygon.Select(p=>p/extent*scenery.Plate.GetSize()).ToArray(),
                        ZIndex=TempleAtriumScenery.Depth(o.GetProperty("depth").GetSingle()*extent.Y)+2,
                        TextureFilter=CanvasItem.TextureFilterEnum.Linear});
                }
            if(link.CountsTowardsTemple)dressing=new AnnexArt(RoomId,world,scenery,extent,reduced);
            light=new(scenery.Plate);
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            foot=link.Entry;
            var resume=NativeProfile.Resume;
            connected=resume?.Scene==link.Key;
            if(connected)
            {
                if(!NativePrologueSave.Valid(resume))throw new InvalidDataException("Sauvegarde d’annexe invalide.");
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                NativeProfile.Inventory.VisitTempleRoom(link.Key);NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.TempleExplorationQuest,link.Entry);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
                foot=Grid.Recover(link.RestoreFoot(resume),link.Entry);
            }
            if(EncounterEnabled)encounterLevel=AnnexEncounterLedger.PartyLevel(NativeProfile.Inventory);
            veil=new(()=>NativeProfile.ArtsIntroduced);
            BuildUi();
            supplyChest=TempleSupplyChest.Mount(link.Key,this,world,hud,scenery,()=>foot,()=>Grid,
                ()=>CanExplore,()=>path.Count==0,Go,path.Clear,Save);
            gatherables=SceneGatherables.Mount(data,this,world,hud,scenery,()=>NativeProfile.Inventory,()=>foot,
                ()=>CanExplore,()=>path.Count==0,Go,path.Clear,Save,reduced);
            bool windowed=link.Parent is "temple" or "gallery";
            ExplorationEnduranceGauge.Attach(this,()=>hero,()=>connected?NativeProfile.Inventory:null,()=>CanExplore);
            WorldTimePresentation.Attach(this,world,windowed?WorldTimePresentation.Exposure.Windowed:WorldTimePresentation.Exposure.None,
                ()=>foot,()=>connected&&CanExplore,Save,
                windowed?()=>WorldTimePresentation.Lamps(scenery):null,windowed?scenery.SetNaturalLight:null,live:connected,radarGrid:()=>Grid);
            // New rooms have stone floors; use the neutral interior soundscape, not the parent’s spatial projector emitters.
            ExplorationSoundscape.Attach(this,link.Parent=="faille"?"faille-nord":link.Parent=="folie"?"folie":"galerie",()=>foot);
            exitMarker=new(world,"Retour",link.Entry,link.Exit,Grid,reduced,radius:46);
            scenery.VerifyCompleteLayers();Layout(0,0);
            if(connected)
            {
                Save();
                if(EncounterEnabled&&NativeProfile.Inventory.AnnexEncounters.EncounterPending(link.Key))BeginEncounter();
                NativePrologueTravel.Arrive(this,link.Key,encounterOpening||foot.DistanceTo(link.Entry)>=4,Leg(link.Exit,foot));
            }
            if(ExplorationMapAudit.Start(this,world,Grid,extent,link.Entry,link.Key,link.Exit))return;
            if(IsRelicRoom&&connected&&NativeProfile.Inventory.RelicAvailable&&NativeProfile.Inventory.RelicDefeated)CallDeferred(nameof(StartRelicDialogue));
            if(IsLibrary&&OS.GetCmdlineUserArgs().Contains("--library-quest-smoke"))CallDeferred(nameof(VerifyLibraryFlow));
        }
        catch(Exception ex){GD.PushError("Annexe : "+ex);GetTree().Quit(1);}
    }
    void BuildUi()
    {
        var size=GetViewportRect().Size;
        var layer=new CanvasLayer{Layer=2};AddChild(layer);
        hud=new Control{Size=size,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(hud);
        hud.Draw+=()=>{
            if(menu.Visible||notebook.IsOpen||transitioning)return;
            NativeUi.DrawExplorationTitle(hud,link.Title);

            NativeUi.DrawVeilTimer(hud,veil);
            DrawRelicWarning();
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>arts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        foreach(var b in new[]{notebookButton,artButton,menuButton})hud.AddChild(b);
        notebook=new ExplorerNotebook(notebookButton,Party,Save,()=>veil.Unlocked,()=>{if(veil.Toggle()&&veil.Active)ExplorationSoundscape.Cue(this,"veil");Save();},()=>veil.Active);
        hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue("Explorez cette salle annexe ou poursuivez l’expédition.",NativeProfile.Inventory,link.Title),()=>CanExplore);
        menu=new NativeConversationOverlay(size);hud.AddChild(menu);menu.Hide();
        menu.AddChoice("Sauvegarder",ManualSave);
        menu.AddChoice("Reprendre",()=>menu.Hide());
        menu.AddChoice("Retour au titre",()=>{if(!connected||TrySave())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);});
        arts=new ExplorationArtPalette(this,world,hud,()=>!transitioning&&!menu.Visible&&!notebook.IsOpen&&!LibraryDialogueOpen&&!RelicDialogueOpen&&!PrayerDialogueOpen,Party,
            veil,Save,path.Clear,Grid.Can,-1998,1,reduced);
        BuildLibraryUi();BuildRelicUi();BuildPrayerUi();
        artButton.Disabled=!NativeProfile.ArtsIntroduced;
        NativeUi.VerifyExplorationNavigation(notebookButton,artButton,menuButton);
    }
    ExplorerNotebook.Entry[] Party()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4);
    NativePrologueSave.Snapshot Checkpoint()=>NativePrologueTravel.Destination(link.Key,foot,4,campArrival);
    bool TrySave()=>!transitioning&&NativePrologueSave.Write(Checkpoint());
    void Save(){if(connected&&!transitioning&&!TrySave())GD.PushWarning("Sauvegarde de l’annexe impossible.");}
    void ManualSave(){if(connected&&!transitioning&&!notebook.IsOpen&&!arts.BlocksMovement){menu.Hide();path.Clear();NativeManualSaveOverlay.Open(this,Checkpoint());}}
    void OpenMenu(){if(!CanExplore)return;gatherables?.Cancel();path.Clear();arts.CancelContext();menu.PresentPause(notebook,menu.Hide);}
    public override void _UnhandledInput(InputEvent e)
    {
        if(CanExplore&&explorationCamera.Handle(e,ExplorationCameraProfile.Close)){GetViewport().SetInputAsHandled();return;}
        if(transitioning||encounterOpening)return;
        if(PrayerDialogueOpen){PrayerInput(e);return;}
        if(RelicDialogueOpen){RelicInput(e);return;}
        if(LibraryDialogueOpen){LibraryInput(e);return;}
        if(menu.Visible){if(e is InputEventKey{Pressed:true,Echo:false} k&&k.IsActionPressed(GameControls.Cancel))menu.Hide();return;}
        if(notebook.HandleHotkey(e)||notebook.IsOpen||arts.HandleInput(e))return;
        if(supplyChest?.HandleInput(e)==true||RelicInput(e)||LibraryInput(e)||PrayerInput(e)||gatherables?.HandleInput(e)==true)return;
        if(e is InputEventKey{Pressed:true,Echo:false} key)
        {
            if(key.IsActionPressed(GameControls.Cancel))OpenMenu();
            else if(key.IsActionPressed(GameControls.Save))ManualSave();
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(at.Y>=link.Exit.Y-40&&Mathf.Abs(at.X-link.Exit.X)<125)Go(link.Exit);
            else Go(at);
        }
    }
    void Go(Vector2 at)
    {
        if(!CanExplore||!Grid.Can(at))return;
        var route=Grid.Path(foot,at);
        if(route.Length==0)return;
        path.Clear();foreach(var cell in route)path.Enqueue(cell);
    }
    public override void _Process(double delta){if(scenery!=null&&!transitioning)Tick((float)Math.Min(delta,.08),true);}
    void Tick(float dt,bool controls)
    {
        elapsed+=dt;var previous=foot;
        if(IsRelicRoom){TickRelicAmbush(dt);if(encounterOpening){Layout(0,dt);return;}}
        if(!CanExplore)gatherables?.Cancel();
        if(!CanExplore)supplyChest?.Tick(dt);
        if(CanExplore)
        {
            if(EncounterEnabled&&NativeProfile.Inventory.AnnexEncounters.EncounterPending(link.Key)){BeginEncounter();return;}
            if(veil.Advance(dt))Save();
            var direction=controls?ExplorationMovement.Direction():Vector2.Zero;
            if(direction!=Vector2.Zero){supplyChest?.Cancel();gatherables?.Cancel();relicPending=false;libraryPending=0;prayerPending=false;path.Clear();foot=ExplorationMovement.MovePlayer(foot,direction,185*dt,Grid.Can,connected?NativeProfile.Inventory:null,dt:dt);}
            else foot=ExplorationMovement.FollowPlayer(foot,path,185*dt,Grid.Can,out _,connected?NativeProfile.Inventory:null,dt:dt);
            supplyChest?.Tick(dt);gatherables?.Tick(dt);TickLibrary();TickRelic(dt,previous);TickPrayer();
            if(encounterOpening)return;
            if(LibraryDialogueOpen||RelicDialogueOpen||PrayerDialogueOpen){Layout(0,dt);return;}
            if(connected&&ExplorationPassageSequence.Reached(previous,foot,link.Exit,Grid,46)){Return();return;}
            if(EncounterEnabled)
            {
                float traversed=foot.DistanceTo(previous);
                if(NativeProfile.Inventory.AnnexEncounters.Observe(link.Key,traversed,encounterLevel))
                {BeginEncounter();return;}
                encounterSaveDistance+=traversed;if(encounterSaveDistance>=90){encounterSaveDistance=0;Save();}
            }
        }
        var motion=foot-previous;float distance=motion.Length();
        if(distance>.01f){steps+=distance;row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];flip=motion.X<0;}
        Layout(distance,dt);
    }
    ExplorationPassageSequence.Walk Leg(Vector2 from,Vector2 to)=>new(world,hero,Grid,from,to,Light:(s,p)=>light.Apply(s,p/extent,.42f));
    void BeginEncounter()
    {
        if(encounterOpening||transitioning)return;
        encounterOpening=true;gatherables?.Cancel();path.Clear();arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(OpenEncounter));
    }
    void OpenEncounter()
    {
        try{BattleScreen.OpenAnnex(GetTree(),NativeProfile.Inventory,Checkpoint());}
        catch(Exception ex){encounterOpening=false;GD.PushError("Rencontre d’annexe : "+ex);}
    }
    void Return()
    {
        transitioning=true;path.Clear();arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(PassBack));
    }
    void PassBack()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination(link.Parent,link.Return,4,campArrival),Leg(foot,link.Exit));
    void Layout(float moved,float dt)
    {
        var size=GetViewportRect().Size;
        float fit=Math.Min(size.X/extent.X,size.Y/extent.Y);
        if(connected)explorationCamera.Apply(world,size,extent,foot,dt,reduced,ExplorationCameraProfile.Close);
        else{explorationCamera.Suspend();world.Scale=Vector2.One*fit;world.Position=(size-extent*fit)*.5f;}
        float depth=Mathf.Clamp((foot.Y/extent.Y-.33f)/.63f,0,1);
        ExplorationCharsets.Place(hero,foot,TempleScene.HeroCellSize*(reduced?1:Mathf.Lerp(1,.8f+.3f*depth,.45f)),row,ExplorationCharsets.Frame(steps,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        light.Apply(hero,foot/extent,.42f);
        scenery.Update(foot,dt,0,flip);
        dressing?.Update(foot,dt);
        darkLights?.Update(foot,hero.Scale.X*128/TempleScene.HeroCellSize,flip,dt);
        arts.Layout(foot,hero,dt,LibraryArtTargets().Concat(PrayerArtTargets()),applyLight:(sprite,at)=>light.Apply(sprite,at/extent,.35f));
        exitMarker?.Update(elapsed,connected&&CanExplore);
        notebookButton.Visible=artButton.Visible=menuButton.Visible=!menu.Visible&&!transitioning&&!LibraryDialogueOpen&&!RelicDialogueOpen&&!PrayerDialogueOpen;
        LayoutLibrary();LayoutPrayerMarker();LayoutRelic();supplyChest?.Layout();gatherables?.Layout(elapsed);
        artButton.Disabled=!NativeProfile.ArtsIntroduced||transitioning;hud.QueueRedraw();
    }
    internal Vector2 AnnexBattleFoot=>foot;
    internal Vector2 VerifyEncounterWalk()
    {
        if(!EncounterEnabled||NativeProfile.Inventory.AnnexEncounters.EncounterPending(link.Key))throw new Exception("Compteur de pas initial incorrect.");
        Go(foot-new Vector2(0,100));
        for(int i=0;i<100&&!encounterOpening;i++)Tick(.05f,false);
        if(!encounterOpening||!NativeProfile.Inventory.AnnexEncounters.EncounterPending(link.Key))throw new Exception("Marche sans rencontre.");
        return foot;
    }
    // Same native grid and path movement used by the real input handler.
    internal NativePrologueSave.Snapshot VerifyRoom()
    {
        if(!connected||!Grid.Can(link.Exit)||!Grid.Can(link.Entry)||scenery.LayerCount!=16)
            throw new Exception("Contrat de salle invalide : "+link.Id);
        if(foot!=link.Entry)throw new Exception("Point d'arrivée incorrect : "+link.Id);
        VerifySealedWorkshop();
        foreach(var piece in scenery.Pieces.Where(p=>p.Radius.X>0))
        {
            if(Grid.Can(piece.Foot-new Vector2(0,piece.Radius.Y*.38f))||piece.Sprite.ZIndex!=TempleAtriumScenery.Depth(piece.Foot.Y))
                throw new Exception("Objet traversable ou profondeur invalide : "+piece.Id);
        }
        var verificationPoints=IsPrayerRoom?new Vector2[]{new(.35f,.805f),new(.5f,.75f),new(.65f,.805f)}:
            new Vector2[]{new(700,900),new(1200,750),new(1700,900)}.Select(p=>p/new Vector2(2400,1350)).ToArray();
        foreach(var p in verificationPoints.Select(p=>p*extent))
            if(!Grid.Can(p)||Grid.Path(foot,p).Length==0)
                throw new Exception("Zone de jeu inaccessible : "+link.Id+" "+p);
        var central=verificationPoints[1]*extent;
        Go(central);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        if(foot.DistanceTo(central)>5)throw new Exception("Déplacement interne invalide.");
        // Check real keyboard walking in the open centre, including the
        // physical sweep, and save the exact new position (not the entrance).
        foreach(var key in new[]{Key.Right,Key.Left,Key.Down,Key.Up})
        {
            var prior=foot;
            Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=true});Input.FlushBufferedEvents();
            try{for(int i=0;i<5;i++)Tick(.05f,true);}
            finally{Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=false});Input.FlushBufferedEvents();}
            if(prior.DistanceTo(foot)<35||!Grid.Can(foot))throw new Exception("Clavier bloqué dans l'annexe : "+link.Id);
        }
        if(supplyChest is {} chest)
        {
            var original=NativeProfile.Inventory.Export();var originalFoot=foot;
            var bag=NativePrologueInventory.Restore(original);NativeProfile.Inventory=bag;
            if(chest.IsOpen||Grid.Path(foot,chest.Stand).Length==0)throw new Exception("Coffre de l’annexe inaccessible.");
            Go(chest.Stand);for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            for(int i=0;i<7;i++)Tick(.05f,false);
            if(!chest.IsOpen||!chest.OpenSprite||!bag.SupplyChestOpened(link.Key))throw new Exception("Ouverture réelle du coffre non validée.");
            var after=bag.Export();
            var received=chest.Notice;
            NativeProfile.Inventory=NativePrologueInventory.Restore(after);
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(!NativePrologueInventory.Equivalent(after,NativeProfile.Inventory.Export())||!chest.InteractionLocked||chest.Notice!=received)throw new Exception("Coffre dupliqué ou notification masquée pendant les deux secondes.");
            chest.Tick(2f);_UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(chest.InteractionLocked||chest.Notice!="Le coffre est vide."||!NativePrologueInventory.Equivalent(after,NativeProfile.Inventory.Export()))throw new Exception("Verrou E du coffre non libéré au bout de deux secondes.");
            GD.Print("TEMPLE_CHEST_INTERACTION_LOCK_OK : récompense préservée pendant deux secondes, puis coffre vide.");
            NativeProfile.Inventory=NativePrologueInventory.Restore(original);foot=originalFoot;path.Clear();chest.Tick(5);Layout(0,0);
            GD.Print("TEMPLE_SUPPLY_CHEST_ANNEX_OK : "+link.Id);
        }
        if(gatherables is {} plants)
        {
            var original=NativeProfile.Inventory.Export();var originalFoot=foot;
            var bag=NativePrologueInventory.Restore(original);NativeProfile.Inventory=bag;
            if(plants.Spots.Count!=3||plants.Spots.Any(p=>!p.Piece.Sprite.Visible))throw new Exception("Trois champignons visibles.");
            foreach(var spot in plants.Spots)
            {
                if(Grid.Path(foot,spot.Piece.Foot).Length==0)throw new Exception("Récolte inaccessible : "+spot.Site);
                // Use both actual input paths: click on sprite, then keyboard E.
                if(spot==plants.Spots[0])
                {
                    var p=spot.Piece.Sprite.Position+spot.Piece.Size*.5f;
                    _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*p});
                    for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
                }
                else
                {
                    Go(spot.Piece.Foot);for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
                    _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
                }
                Tick(.05f,false);
                if(!bag.Collected(spot.Site)||spot.Piece.Sprite.Visible)throw new Exception("Récolte réelle non validée : "+spot.Site);
            }
            if(bag.Count(Leds.GameEngine.Domain.Runs.LuminescentMushroom.Key)!=3)throw new Exception("Trois récompenses exactes.");
            var after=bag.Export();NativeProfile.Inventory=NativePrologueInventory.Restore(after);
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});Layout(0,0);
            if(!NativePrologueInventory.Equivalent(after,NativeProfile.Inventory.Export())||plants.Spots.Any(p=>p.Piece.Sprite.Visible))
                throw new Exception("Champignon dupliqué après sauvegarde.");
            NativeProfile.Inventory=NativePrologueInventory.Restore(original);foot=originalFoot;path.Clear();plants.Tick(5);Layout(0,0);
            GD.Print("FERN_MUSHROOMS_NATIVE_OK");
        }
        var save=Checkpoint();
        if(!NativePrologueSave.Valid(save)||!NativePrologueTravel.CanResume(save))throw new Exception("Reprise d'annexe invalide.");
        string tmp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            if(!NativePrologueSave.Write(save,tmp)||NativePrologueSave.Read(tmp) is not {} loaded||loaded.Scene!=link.Key)
                throw new Exception("Sauvegarde d'annexe illisible.");
            GD.Print($"TEMPLE_ANNEX_ROOM_OK : {link.Id}, {scenery.LayerCount} groupes, {scenery.WalkableCells} cases, sauvegarde et déplacement.");
            return loaded;
        }
        finally{System.IO.File.Delete(tmp);}
    }
    internal void VerifyResumedAndReturn(NativePrologueSave.Snapshot save)
    {
        if(!connected||foot!=new Vector2(save.X,save.Y)||!NativePrologueInventory.Equivalent(save.Bag!,NativeProfile.Inventory.Export()))
            throw new Exception("Reprise exacte de l'annexe impossible : "+link.Id);
        GD.Print("TEMPLE_ANNEX_RELOAD_OK : "+link.Id);
        Go(link.Exit);for(int i=0;i<2000&&!transitioning;i++)Tick(.05f,false);
        if(!transitioning)throw new Exception("Retour non déclenché : "+link.Id);
    }
}
