using Godot;
using System.Text.Json;

public partial class TempleGrotto : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    const float Speed=132,Cell=104;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    GrottoScenery scenery=null!;
    Node2D world=null!;
    Sprite2D hero=null!,veilGround=null!;
    ColorRect veilTint=null!;
    ShaderMaterial veilMaterial=null!,veilGroundMaterial=null!;
    Control hud=null!;
    Button doorNotice=null!,notebookButton=null!,artsButton=null!,menuButton=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette arts=null!;
    ExplorationVeil veil=null!;
    NativePrologueInventory inventory=new();
    Vector2 foot,focus,viewport;
    readonly Queue<Vector2> path=new();
    int row;
    bool flip,overview,connected,transitioning,arriving,checkFailed;
    float distance,zoom=1,arrivalTime,clock,distanceSinceSave;
    bool tour;int tourIndex,campArrival=2;
    bool CanExplore=>!arriving&&!arrivalDialogue.Active&&!transitioning&&!StoryBusy&&!inventory.Grotto.Pending&&!inventory.Grotto.AftermathPending&&!notebook.IsOpen&&!menu.Visible;
    ExplorerNotebook.Entry[] Party()=>ExplorerNotebook.Party(connected?NativeProfile.DisplayName:"Porteur",4,inventory);
    bool FlowProof=>OS.GetCmdlineUserArgs().Contains("--grotte-flow-smoke");

    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"grotte",()=>foot);
            using var document=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/grotte.json"));
            world=new Node2D{Name="GrottePeinte"};AddChild(world);
            scenery=new(world,document.RootElement,reduced);
            foot=scenery.Entrance;focus=scenery.Extent*.5f;
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"grotte"};
            if(connected)
            {
                if(!NativePrologueSave.Valid(resume))throw new InvalidDataException("Sauvegarde de la grotte invalide.");
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                inventory.VisitTempleRoom("grotte");inventory.AnchorDiscovery(NativePrologueInventory.TempleExplorationQuest,scenery.Entrance);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
                foot=scenery.Grid.Recover(new(resume.X,resume.Y),scenery.Arrival);
            }
            else
            {
                inventory.IntroduceArtsFromStory();inventory.Grotto.Present();
                inventory.ObserveLensNote();inventory.ReadLensNote();inventory.ObserveLensRock();inventory.MoveLensRock();
            }
            veil=new(()=>inventory.ArtsIntroduced,()=>inventory);
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            BuildUi();BuildStory();
            arrivalDialogue=new(this,world,hud,scenery.Grid,Cell,reduced,p=>scenery.Grid.Can(p)&&!scenery.IsWater(p));
            bool auditOpen=ExplorationMapAudit.Requested&&OS.GetCmdlineUserArgs().Contains("--map-audit-open");
            if(auditOpen){inventory.Grotto.Begin();inventory.Grotto.Complete();inventory.Grotto.FinishAftermath();}
            if(inventory.Grotto.PlantTriggered){scenery.MarkPlantEmerged();scenery.SetRed(1);}
            if(inventory.Grotto.AftermathComplete){scenery.SetGas(.36f);scenery.SetDoorOpen(1);}
            ExplorationEnduranceGauge.Attach(this,()=>hero,()=>connected?inventory:null,()=>CanExplore&&!arts.BlocksMovement);
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.None,()=>foot,
                ()=>connected&&CanExplore&&!arts.BlocksMovement,SaveGrotto,live:connected,radarGrid:()=>scenery.Grid,radarExtra:p=>!scenery.IsWater(p));
            Face(scenery.Arrival-foot);Layout(0,0);
            var args=OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Start(this,world,scenery.Grid,scenery.Extent,scenery.Arrival,auditOpen?"canaux-ouvert":"canaux",scenery.Entrance,scenery.DoorApproach,new(540,660),new(1130,655),new(1130,440)))return;
            if(connected)
            {
                NativePrologueTravel.Arrive(this,"grotte",!inventory.Grotto.Presented||inventory.Grotto.Pending||inventory.Grotto.AftermathPending,GrottoLeg(foot.DistanceTo(scenery.DoorApproach)<160?scenery.DoorApproach:scenery.Entrance,foot));
                if(inventory.Grotto.Presented&&inventory.CompleteTempleExpedition())
                {inventory.AnchorDiscovery(NativePrologueInventory.ExpeditionStoryQuest,scenery.Entrance);SaveGrotto();}
                if(inventory.Grotto.Pending){CallDeferred(nameof(OpenSalamanderBattle));return;}
                if(inventory.Grotto.AftermathPending)StartAftermath();
                else if(!inventory.Grotto.Presented)StartArrival();
                // The flow check must observe the same arrival / aftermath
                // trigger as the ordinary game, rather than starting it itself.
                if(FlowProof)CallDeferred(nameof(VerifyConnectedFlow));
                return;
            }
            if(args.Contains("--faille-flow-smoke")){CallDeferred(nameof(BeginFernProof));return;}
            if(args.Contains("--grotte-smoke")){Verify();GetTree().Quit();return;}
            if(args.Contains("--grotte-story-smoke")){VerifyStoryOrder();GetTree().Quit();return;}
            if(args.Contains("--grotte-aftermath-smoke")||args.Contains("--grotte-aftermath-preview")||args.Contains("--grotte-aftermath-film"))
            {
                inventory.Grotto.Begin();inventory.Grotto.Complete();scenery.MarkPlantEmerged();scenery.SetRed(1);
                foot=PlantStand;overview=args.Contains("--grotte-aftermath-preview");StartAftermath();
                if(args.Contains("--grotte-aftermath-smoke")){VerifyAftermathProof();GetTree().Quit();}
                return;
            }
            if(args.Contains("--grotte-arrival-preview")){StartArrival();return;}
            if(args.Contains("--grotte-story-preview"))
            {
                foot=PlantStand;overview=true;StartPlantStory();Layout(0,0);return;
            }
            if(args.Contains("--grotte-tour"))
            {
                tour=true;overview=true;foot=new Vector2(380,440);
                Go(new Vector2(435,626));Layout(0,0);
            }
            int capture=Array.IndexOf(args,"--grotte-capture");
            if(capture>=0)
            {
                overview=true;
                foot=args.Contains("--grotte-door")?scenery.DoorApproach:new Vector2(535,432);
                if(!scenery.Grid.Can(foot))foot=scenery.Arrival;
                focus=scenery.Extent*.5f;Layout(0,0);
                if(args.Contains("--grotte-red")){scenery.SetRed(1);scenery.MarkPlantEmerged();}
                CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+1)??"user://grotte.png");
            }
        }
        catch(Exception ex){GD.PushError("Grotte : "+ex);GetTree().Quit(1);}
    }

    NativeConversationOverlay menu=null!;
    ExplorationArrivalDialogue arrivalDialogue=null!;
    void BuildUi()
    {
        var layer=new CanvasLayer{Layer=2};AddChild(layer);
        hud=new Control{Size=GetViewportRect().Size,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(hud);
        hud.Draw+=()=>{
            if(checkFailed&&!arriving&&!arrivalDialogue.Active&&!transitioning&&!StoryBusy&&!notebook.IsOpen&&!menu.Visible)
            {
                NativeUi.DrawPanel(hud,NativeUi.ExplorationNotification);
                hud.DrawString(ThemeDB.FallbackFont,NativeUi.ExplorationNotification.Position+new Vector2(14,32),"Sauvegarde impossible · F5 pour réessayer.",HorizontalAlignment.Left,NativeUi.ExplorationNotification.Size.X-28,NativeTypography.Body,NativeUi.Text);
            }
            if(!CanExplore)return;
            NativeUi.DrawExplorationTitle(hud,connected?"Grotte souterraine":"Grotte · Aperçu");

            NativeUi.DrawVeilTimer(hud,veil);
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>arts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,Party,SaveGrotto,()=>inventory.ArtsIntroduced,()=>{if(veil.Toggle()&&veil.Active)ExplorationSoundscape.Cue(this,"veil");SaveGrotto();},()=>veil.Active,()=>inventory);
        hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue(inventory.Grotto.DoorUnlocked?"Franchissez la porte ouverte.":inventory.Grotto.PlantTriggered?"Survivez à la salamandre géante.":"Explorez la grotte et cherchez comment ouvrir la porte.",inventory,"Grotte de la Salamandre"),()=>connected&&CanExplore&&!arts.BlocksMovement);
        menu=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(menu);menu.Hide();
        menu.AddChoice("Sauvegarder",OpenManualSave);
        menu.AddChoice("Reprendre",()=>menu.Hide());
        menu.AddChoice("Retour au titre",()=>{if(!connected||TryCheckpoint())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);});
        doorNotice=NativeUi.ExplorationButton("Porte fermée",new Rect2(Vector2.Zero,new Vector2(188,41)),font:18);
        doorNotice.MouseFilter=Control.MouseFilterEnum.Ignore;doorNotice.FocusMode=Control.FocusModeEnum.None;
        hud.AddChild(doorNotice);doorNotice.Hide();
        var tintLayer=new CanvasLayer{Layer=1};AddChild(tintLayer);
        veilMaterial=ExplorationVeilMaterials.Overlay();
        veilTint=new ColorRect{Material=veilMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};tintLayer.AddChild(veilTint);
        veilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veilMaterial.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        var white=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);white.Fill(Colors.White);
        veilGroundMaterial=ExplorationVeilMaterials.Ground();
        veilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(white),Centered=false,Scale=ExplorationVeil.GroundRadius*1.12f,
            ZIndex=-1996,Visible=false,Material=veilGroundMaterial};world.AddChild(veilGround);
        arts=new ExplorationArtPalette(this,world,hud,()=>CanExplore,Party,veil,SaveGrotto,()=>{path.Clear();pendingTarget=null;},p=>scenery.Grid.Can(p)&&!scenery.IsWater(p),-1995,1,reduced,()=>inventory);
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
    }

    void OpenManualSave()
    {
        if(!connected||arriving||arrivalDialogue.Active||transitioning||StoryBusy||inventory.Grotto.Pending||inventory.Grotto.AftermathPending||notebook.IsOpen||arts.BlocksMovement)return;
        menu.Hide();path.Clear();pendingTarget=null;NativeManualSaveOverlay.Open(this,NativePrologueTravel.Destination("grotte",foot,4,campArrival));
    }
    void OpenMenu()
    {
        if(!CanExplore)return;
        path.Clear();pendingTarget=null;arts.CancelContext();
        menu.PresentPause(notebook,menu.Hide);
    }
    void StartArrival()
    {
        arriving=true;arrivalTime=0;foot=scenery.Entrance;
        path.Clear();foreach(var cell in scenery.Grid.Path(foot,scenery.Arrival))path.Enqueue(cell);
    }
    ExplorationArrivalDialogue.Line[] WelcomeLines()=>[
        new(connected?NativeProfile.DisplayName:"Porteur","De l’eau courante… à cette profondeur ? Je me demande d’où elle provient.","porteur"),
        new("Satyr Omoncul","Et toute cette végétation qui se développe en l’absence de lumière naturelle… Décidément, cet endroit soulève davantage de questions qu’il n’apporte de réponses.","thomas"),
        new("Mina Omoncul","Regarde, grand frère ! On dirait qu’il y a des étoiles jusque dans l’eau.","mina"),
        new("Hizumi Mastore","C’est magnifique… Mais ne nous laissons pas distraire.","mane"),
        new(connected?NativeProfile.DisplayName:"Porteur","La porte semble fermée. Observons les alentours, il doit bien y avoir un moyen de l’ouvrir.","porteur"),
        new("","L’air ambiant revigore le groupe.")
    ];
    void FinishArrival()
    {
        arriving=false;path.Clear();foot=scenery.Arrival;
        arrivalDialogue.Begin(foot,[foot+new Vector2(-60,-31),foot+new Vector2(59,-46),foot+new Vector2(96,0)],
            WelcomeLines(),()=>{
                inventory.Grotto.Present();
                inventory.RestoreAtInn(["porteur","mina","thomas","mane"]);
                if(connected&&inventory.CompleteTempleExpedition())inventory.AnchorDiscovery(NativePrologueInventory.ExpeditionStoryQuest,foot);
                SaveGrotto();Layout(0,0);
            },new Vector2(310,480));
        Layout(0,0);
    }
    bool TryCheckpoint()
    {
        if(!connected)return true;
        var checkpoint=NativePrologueTravel.Destination("grotte",foot,4,campArrival);
        if(NativePrologueSave.SuppressWrites)return NativePrologueSave.Valid(checkpoint);
        if(NativePrologueSave.Write(checkpoint)){distanceSinceSave=0;return true;}
        GD.PushWarning("Sauvegarde de la grotte impossible.");return false;
    }
    void SaveGrotto(){if(connected&&!arriving&&!arrivalDialogue.Active&&!transitioning&&!StoryBusy&&!inventory.Grotto.Pending)TryCheckpoint();}
    void ReturnToFolie()
    {
        if(!connected||!CanExplore||!ExplorationPassageSequence.InReach(foot,scenery.Entrance,scenery.Grid))return;
        transitioning=true;path.Clear();pendingTarget=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(PassToFolie));
    }
    void EnterFern()
    {
        if(!connected||!CanExplore||!inventory.Grotto.DoorUnlocked||arts.BlocksMovement||!ExplorationPassageSequence.InReach(foot,scenery.DoorApproach,scenery.Grid))return;
        transitioning=true;path.Clear();pendingTarget=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(PassToFern));
    }
    void PassToFern()
    {
        // Keep a separate compatible checkpoint at the last reversible room.
        // Do not overwrite or automatically restore the user's active save.
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(
            NativePrologueTravel.Destination("grotte",NativePrologueTravel.GrottoFernReturn,4,campArrival),
            NativePrologueSave.PreFernPath))GD.PushWarning("Sauvegarde de retour avant la Faille non disponible.");
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("faille",NativePrologueTravel.FernArrival,4,campArrival),GrottoLeg(foot,scenery.DoorApproach));
    }
    void BeginFernProof()
    {
        try{
            connected=true;NativeProfile.Name="Alix";NativeProfile.Inventory=inventory;
            Go(scenery.DoorApproach);for(int i=0;i<2000&&path.Count>0;i++)Tick(.04f,false);
            if(transitioning||!ExplorationPassageSequence.InReach(foot,scenery.DoorApproach,scenery.Grid)||NativePrologueSave.Valid(NativePrologueTravel.Destination("faille",NativePrologueTravel.FernArrival,4,campArrival)))
                throw new InvalidOperationException("La porte ne doit pas mener à la Faille avant la scène finale.");
            // The player was already standing at the closed door. Step
            // back before opening it, then prove E no longer traverses it and
            // a real approach does. No synthetic transition.
            var approach=InteractionApproach.NearestRing(scenery.DoorApproach,82,32,foot,
                p=>scenery.Grid.Can(p)&&ExplorationMovement.Clear(p,scenery.DoorApproach,scenery.Grid.Can)&&scenery.Grid.Path(foot,p).Length>0).First();
            Go(approach);for(int i=0;i<2000&&path.Count>0;i++)Tick(.04f,false);
            if(foot.DistanceTo(approach)>4)throw new InvalidOperationException("Recul devant la porte impossible.");
            inventory.Grotto.Begin();inventory.Grotto.Complete();inventory.Grotto.FinishAftermath();scenery.MarkPlantEmerged();scenery.SetRed(1);scenery.SetDoorOpen(1);
            NativePrologueTravel.BeginProof(GetTree());NativePrologueTravel.SetStage(GetTree(),"fern-enter");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(transitioning||path.Count!=0)throw new InvalidOperationException("E traverse encore la porte ouverte.");
            Go(scenery.DoorApproach);for(int i=0;i<2000&&!transitioning&&path.Count>0;i++)Tick(.04f,false);
            if(!transitioning)throw new InvalidOperationException("La porte ouverte doit mener à la Faille par contact.");
        }catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void PassToFolie()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("folie",NativePrologueTravel.FolieGrottoReturn,4,campArrival),GrottoLeg(foot,scenery.Entrance));

    public override void _UnhandledInput(InputEvent e)
    {
        if(CanExplore&&!arts.BlocksMovement&&explorationCamera.Handle(e,ExplorationCameraProfile.Close)){GetViewport().SetInputAsHandled();return;}
        if(transitioning)return;
        if(inventory.Grotto.Pending)
        {
            if(checkFailed&&e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.F5})OpenSalamanderBattle();
            return;
        }
        if(arriving)
        {
            if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Enter or Key.Space or Key.Escape})FinishArrival();
            return;
        }
        if(arrivalDialogue.HandleInput(e)||HandleStoryInput(e))return;
        if(menu.Visible)
        {
            if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})menu.Hide();
            return;
        }
        if(notebook.HandleHotkey(e)||notebook.IsOpen||arts.HandleInput(e))return;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.IsActionPressed(GameControls.Cancel)){OpenMenu();return;}
            if(k.IsActionPressed(GameControls.Save)){OpenManualSave();return;}
            if(GameControls.Interact(k)&&TryStoryNear())return;
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(TryStoryClick(at))return;
            if(new Rect2(1377,160,119,240).HasPoint(at))at=scenery.DoorApproach;
            Go(at);
        }
    }

    ExplorationPassageSequence.Walk GrottoLeg(Vector2 from,Vector2 to)=>new(world,hero,scenery.Grid,from,to);
    void Go(Vector2 at)
    {
        if(!CanExplore||arts.BlocksMovement||!scenery.Grid.Can(at))return;
        pendingTarget=null;var route=scenery.Grid.Path(foot,at);
        if(route.Length==0)return;
        path.Clear();foreach(var cell in route)path.Enqueue(cell);
    }
    void Face(Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];flip=motion.X<0;
    }
    void Tick(float dt,bool controls)
    {
        clock+=dt;
        if(arrivalDialogue.Active){arrivalDialogue.Tick(dt);Layout(0,dt);return;}
        if(StoryBusy){TickStory(dt);Layout(0,dt);return;}
        if(transitioning||inventory.Grotto.Pending){Layout(0,dt);return;}
        if(arriving)arrivalTime+=dt;
        var previous=foot;
        if(CanExplore&&!arts.BlocksMovement&&veil.Advance(dt))SaveGrotto();
        var keys=controls&&CanExplore&&!arts.BlocksMovement?ExplorationMovement.Direction():Vector2.Zero;
        if(keys!=Vector2.Zero)
        {
            path.Clear();pendingTarget=null;foot=ExplorationMovement.MovePlayer(foot,keys,Speed*dt,p=>scenery.Grid.Can(p)&&!scenery.IsWater(p),connected?inventory:null,dt:dt);
        }
        else if(CanExplore&&!arts.BlocksMovement||arriving&&arrivalTime>1.3f)
        {
            foot=ExplorationMovement.FollowPlayer(foot,path,Speed*dt,p=>scenery.Grid.Can(p)&&!scenery.IsWater(p),out _,connected&&!arriving?inventory:null,dt:dt);
        }
        var motion=foot-previous;distance+=motion.Length();Face(motion);
        if(arriving&&arrivalTime>=3.0f&&path.Count==0){FinishArrival();return;}
        if(CanExplore&&pendingTarget!=null&&foot.DistanceTo(Stand(pendingTarget))<24)
        {var target=pendingTarget;pendingTarget=null;Interact(target);}
        if(connected&&CanExplore&&inventory.Grotto.DoorUnlocked&&ExplorationPassageSequence.Reached(previous,foot,scenery.DoorApproach,scenery.Grid)){EnterFern();return;}
        if(connected&&CanExplore&&ExplorationPassageSequence.Reached(previous,foot,scenery.Entrance,scenery.Grid)){ReturnToFolie();return;}
        if(connected&&CanExplore&&motion.Length()>0){distanceSinceSave+=motion.Length();if(distanceSinceSave>130)SaveGrotto();}
        Layout(motion.Length(),dt);
    }
    public override void _Process(double delta)
    {
        if(scenery==null)return;
        if(tour&&path.Count==0&&!StoryBusy)
        {
            Vector2[] marks=[new(1110,650),new(1300,440),new(530,430),new(435,626)];Go(marks[tourIndex++%marks.Length]);
        }
        Tick((float)Math.Min(delta,.06),!tour);
    }
    void Layout(float moved,float dt)
    {
        viewport=GetViewportRect().Size;float fit=Math.Min(viewport.X/scenery.Extent.X,viewport.Y/scenery.Extent.Y);
        if(reduced||overview){focus=scenery.Extent*.5f;zoom=1;}
        else
        {
            float ease=1-Mathf.Exp(-3.8f*dt);
            var desired=StoryBusy?StoryCameraFocus:(scenery.Extent*.5f).Lerp(foot,.65f);
            focus=focus.Lerp(desired,ease);
            zoom=Mathf.Lerp(zoom,StoryBusy?StoryZoom:arriving?1.02f:1.08f,ease);
        }
        world.Scale=Vector2.One*(fit*zoom);var min=viewport-scenery.Extent*world.Scale;var want=viewport*.5f-focus*world.Scale;
        world.Position=new(min.X>0?min.X*.5f:Mathf.Clamp(want.X,min.X,0),min.Y>0?min.Y*.5f:Mathf.Clamp(want.Y,min.Y,0));
        if(connected&&!overview&&!StoryBusy&&!arriving&&!arrivalDialogue.Active)explorationCamera.Apply(world,viewport,scenery.Extent,foot,dt,reduced,ExplorationCameraProfile.Close);
        else explorationCamera.Suspend();
        ExplorationCharsets.Place(hero,foot,Cell,row,ExplorationCharsets.Frame(distance,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        scenery.PassageMarkersVisible=connected&&CanExplore&&!arts.BlocksMovement;
        scenery.FernPassageAvailable=inventory.Grotto.DoorUnlocked;
        scenery.Update(foot,focus,flip,dt);
        scenery.Life.Update(dt,foot,CanExplore&&scenery.RedMix<.01f&&!scenery.PlantEmerged);
        doorNotice.Visible=CanExplore&&!inventory.Grotto.DoorUnlocked&&foot.DistanceTo(scenery.DoorApproach)<76;
        doorNotice.Text="Porte fermée";
        if(doorNotice.Visible)doorNotice.Position=world.Transform*scenery.DoorApproach-new Vector2(94,142);
        bool showVeil=CanExplore&&veil.Active&&!arts.IsOpen;
        veilTint.Visible=veilGround.Visible=showVeil;
        if(showVeil)
        {
            veilGround.Position=foot-ExplorationVeil.GroundRadius*1.12f;
            float pulse=reduced?.75f:.75f+.12f*Mathf.Sin(clock*3.2f);
            veilGroundMaterial.SetShaderParameter("pulse",pulse);veilMaterial.SetShaderParameter("pulse",pulse);
            veilMaterial.SetShaderParameter("foot",world.Transform*foot/viewport);
            veilMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale.X/viewport);
        }
        arts.Layout(foot,hero,dt,arts.ContextOwner=="thomas"&&!inventory.Grotto.RunesAnalyzed?[RuneStand]:[]);
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!arriving&&!arrivalDialogue.Active&&!StoryBusy&&!inventory.Grotto.Pending&&!inventory.Grotto.AftermathPending&&!transitioning&&!menu.Visible;
        LayoutStory();hud.QueueRedraw();
    }
    void Verify()
    {
        var before=NativeProfile.Inventory.Export();scenery.Verify();
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        Vector2[] marks=[scenery.Arrival,new(540,660),new(1130,655),new(1130,440),scenery.DoorApproach,scenery.Entrance];
        foreach(var at in marks)
        {
            var clicked=at==scenery.DoorApproach?new Vector2(1430,260):at;
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*clicked});
            for(int i=0;i<2000&&path.Count>0;i++){Tick(.05f,false);Require(scenery.Grid.Can(foot)&&!scenery.IsWater(foot),"Le Porteur ne traverse que les ponts.");}
            Require(foot.DistanceTo(at)<12,"Le trajet réel doit atteindre le point "+at);
        }
        Require(scenery.DoorClosed&&NativePrologueInventory.Equivalent(before,NativeProfile.Inventory.Export()),"La prévisualisation ne modifie pas la progression.");
        GD.Print("GROTTO_PREVIEW_OK : marche dans les quatre quartiers, porte fermée, aller-retour et inventaire isolé.");
    }
    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);GD.Print("Grotte capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
