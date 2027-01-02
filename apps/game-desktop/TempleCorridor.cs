using Godot;
using System.Text.Json;

public partial class TempleCorridor : Node2D
{
    const float Speed=132,Cell=104;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    CorridorScenery scenery=null!;
    Node2D world=null!;
    Sprite2D hero=null!,veilGround=null!;
    ShaderMaterial veilMaterial=null!,veilGroundMaterial=null!;
    ColorRect veilTint=null!;
    Control hud=null!;
    Button notebookButton=null!,artsButton=null!,menuButton=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette arts=null!;
    ExplorationVeil veil=null!;
    NativeConversationOverlay menu=null!;
    NativePrologueInventory inventory=new();
    readonly Queue<Vector2> path=new();
    Vector2 foot,focus,viewport;
    bool connected,transitioning,flip,tour,verifyingWalk;
    float distance,clock,distanceSinceSave,zoom=1,filmTail;
    int row,campArrival=2;
    bool CanExplore=>!transitioning&&!notebook.IsOpen&&!menu.Visible;
    ExplorerNotebook.Entry[] Party()=>ExplorerNotebook.Party(connected?NativeProfile.DisplayName:"Porteur",4,inventory);
    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"corridor",()=>foot);
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/corridor.json"));
            world=new Node2D{Name="CorridorPeint"};AddChild(world);
            scenery=new(world,doc.RootElement,reduced);foot=scenery.Arrival;focus=foot;
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"corridor"};
            if(connected)
            {
                if(!NativePrologueSave.Valid(resume)||resume!.Completed)throw new InvalidDataException("Reprise du corridor invalide.");
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
                foot=scenery.Grid.Recover(new(resume.X,resume.Y),scenery.Arrival);
                focus=foot;
            }
            else
            {
                inventory.IntroduceArtsFromStory();inventory.ObserveLensRock();inventory.MoveLensRock();
                inventory.Grotto.Present();inventory.Grotto.Begin();inventory.Grotto.Complete();inventory.Grotto.FinishAftermath();
                inventory.CompleteFernIntro();
            }
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            veil=new(()=>inventory.ArtsIntroduced,()=>inventory);
            BuildUi();
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.None,()=>foot,
                ()=>connected&&CanExplore&&!arts.BlocksMovement,Save,live:connected,radarGrid:()=>scenery.Grid);
            Layout(0,0,true);
            if(connected)NativePrologueTravel.Arrive(this,"corridor",foot.DistanceTo(scenery.Exit)<22,CorridorLeg(scenery.Entrance,foot));
            var args=OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Start(this,world,scenery.Grid,scenery.Extent,scenery.Arrival,"corridor",scenery.Entrance,scenery.Exit))return;
            if(args.Contains("--faille-flow-smoke")&&connected){CallDeferred(nameof(VerifyFlow));return;}
            if(args.Contains("--corridor-smoke")){Verify();GetTree().Quit();return;}
            if(args.Contains("--corridor-tour")){tour=true;Go(scenery.Exit);}
            int capture=Array.IndexOf(args,"--corridor-capture");
            if(capture>=0)
            {
                string kind=args.ElementAtOrDefault(capture+1)??"start";
                foot=kind=="end"?scenery.Exit:kind=="middle"?new Vector2(1464,800):scenery.Arrival;
                if(!scenery.Can(foot))foot=scenery.Arrival;focus=foot;Layout(0,0,true);
                CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+2)??"user://corridor.png");
            }
            else if(connected&&foot.DistanceTo(scenery.Exit)<22)CallDeferred(nameof(BeginConclusion));
        }
        catch(Exception ex){GD.PushError("Corridor : "+ex);GetTree().Quit(1);}
    }
    void BuildUi()
    {
        var canvas=new CanvasLayer{Layer=2};AddChild(canvas);
        hud=new Control{Size=GetViewportRect().Size,MouseFilter=Control.MouseFilterEnum.Ignore};canvas.AddChild(hud);
        hud.Draw+=()=>{
            if(!CanExplore)return;
            NativeUi.DrawExplorationTitle(hud,"Corridor des racines");

            NativeUi.DrawVeilTimer(hud,veil);
            if(!arts.BlocksMovement&&(InteractionApproach.Reaches(foot,scenery.Exit,scenery.Grid)||InteractionApproach.Reaches(foot,scenery.Entrance,scenery.Grid)))
                NativeUi.DrawInteractionHint(hud,hud.Size);
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>arts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,Party,Save,()=>inventory.ArtsIntroduced,()=>{if(veil.Toggle()&&veil.Active)ExplorationSoundscape.Cue(this,"veil");Save();},()=>veil.Active,()=>inventory);hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue("Rejoignez la lumière au bout du corridor.",inventory,"Corridor des racines"),()=>connected&&CanExplore&&!arts.BlocksMovement);
        menu=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(menu);menu.Hide();
        menu.AddChoice("Sauvegarder",OpenManualSave);
        menu.AddChoice("Reprendre",()=>menu.Hide());
        menu.AddChoice("Retour au titre",()=>{if(!connected||TryCheckpoint())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);});
        var tintLayer=new CanvasLayer{Layer=1};AddChild(tintLayer);
        veilMaterial=ExplorationVeilMaterials.Overlay();veilGroundMaterial=ExplorationVeilMaterials.Ground();
        veilTint=new ColorRect{Material=veilMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};tintLayer.AddChild(veilTint);
        veilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veilMaterial.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        var white=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);white.Fill(Colors.White);
        veilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(white),Centered=false,Scale=ExplorationVeil.GroundRadius*1.12f,ZIndex=-1993,Visible=false,Material=veilGroundMaterial};world.AddChild(veilGround);
        arts=new ExplorationArtPalette(this,world,hud,()=>CanExplore,Party,veil,Save,path.Clear,scenery.Can,-1992,1,reduced,()=>inventory);
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
    }
    void OpenManualSave()
    {
        if(!connected||transitioning||notebook.IsOpen||arts.BlocksMovement)return;
        menu.Hide();path.Clear();NativeManualSaveOverlay.Open(this,NativePrologueTravel.Destination("corridor",foot,4,campArrival));
    }
    void OpenMenu()
    {
        if(!CanExplore)return;path.Clear();arts.CancelContext();
        menu.PresentPause(notebook,menu.Hide);
    }
    bool TryCheckpoint()
    {
        if(!connected)return true;
        var checkpoint=NativePrologueTravel.Destination("corridor",foot,4,campArrival);
        if(NativePrologueSave.SuppressWrites)return NativePrologueSave.Valid(checkpoint);
        if(NativePrologueSave.Write(checkpoint)){distanceSinceSave=0;return true;}
        GD.PushWarning("Sauvegarde du corridor impossible.");return false;
    }
    void Save(){if(connected&&!transitioning)TryCheckpoint();}
    ExplorationPassageSequence.Walk CorridorLeg(Vector2 from,Vector2 to)=>new(world,hero,scenery.Grid,from,to);
    void ReturnToFern()
    {
        if(!connected||!CanExplore||arts.BlocksMovement||!ExplorationPassageSequence.InReach(foot,scenery.Entrance,scenery.Grid))return;
        transitioning=true;path.Clear();arts.CancelContext();if(veil.Active)veil.Toggle();CallDeferred(nameof(PassToFern));
    }
    void PassToFern()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("faille",NativePrologueTravel.FernCorridorReturn,4,campArrival),CorridorLeg(foot,scenery.Entrance));
    void BeginConclusion()
    {
        if(!connected||verifyingWalk||!CanExplore||arts.BlocksMovement||!ExplorationPassageSequence.InReach(foot,scenery.Exit,scenery.Grid))return;
        var checkpoint=NativePrologueTravel.Destination("corridor",scenery.Exit,4,campArrival);
        if(!NativePrologueSave.Valid(checkpoint))throw new InvalidOperationException("Fin du prologue inaccessible.");
        // Persist the pending threshold so that a quit during the painting resumes it,
        // never the already completed chapter. Completion is written after the message.
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(checkpoint))
        {
            GD.PushWarning("Sauvegarde du seuil final impossible.");return;
        }
        transitioning=true;path.Clear();arts.CancelContext();if(veil.Active)veil.Toggle();
        NativeProfile.Resume=checkpoint;
        CallDeferred(nameof(OpenConclusion));
    }
    void OpenConclusion()
    {
        NativePrologueTravel.LoadScene(GetTree(),NativeProfile.ConclusionScene,"Acte II",()=>{},CorridorLeg(foot,scenery.Exit));
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(transitioning)return;
        if(menu.Visible){if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})menu.Hide();return;}
        if(notebook.HandleHotkey(e)||notebook.IsOpen||arts.HandleInput(e))return;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.IsActionPressed(GameControls.Cancel)){OpenMenu();return;}
            if(k.IsActionPressed(GameControls.Save)){OpenManualSave();return;}
            if(GameControls.Interact(k)&&InteractionApproach.Reaches(foot,scenery.Exit,scenery.Grid))
            {if(ExplorationPassageSequence.InReach(foot,scenery.Exit,scenery.Grid))BeginConclusion();else Go(scenery.Exit);return;}
            if(GameControls.Interact(k)&&InteractionApproach.Reaches(foot,scenery.Entrance,scenery.Grid))
            {if(ExplorationPassageSequence.InReach(foot,scenery.Entrance,scenery.Grid))ReturnToFern();else Go(scenery.Entrance);return;}
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(new Rect2(0,555,310,430).HasPoint(at))at=scenery.Entrance;
            if(new Rect2(2710,258,362,450).HasPoint(at))at=scenery.Exit;
            Go(at);
        }
    }
    void Go(Vector2 at)
    {
        if(!CanExplore||arts.BlocksMovement||!scenery.Can(at))return;
        var route=scenery.Path(foot,at);if(route.Length==0)return;
        path.Clear();foreach(var cell in route)path.Enqueue(cell);
    }
    void Face(Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];flip=motion.X<0;
    }
    void Tick(float dt,bool controls)
    {
        clock+=dt;var previous=foot;
        if(CanExplore&&!arts.BlocksMovement&&veil.Advance(dt))Save();
        var keys=controls&&CanExplore&&!arts.BlocksMovement?ExplorationMovement.Direction():Vector2.Zero;
        if(keys!=Vector2.Zero)
        {
            path.Clear();foot=ExplorationMovement.Move(foot,keys,Speed*dt,scenery.Can);
        }
        else if(CanExplore&&!arts.BlocksMovement)
        {
            foot=ExplorationMovement.Follow(foot,path,Speed*dt,scenery.Can,out _);
        }
        var motion=foot-previous;distance+=motion.Length();Face(motion);
        if(connected&&CanExplore&&ExplorationPassageSequence.Reached(previous,foot,scenery.Entrance,scenery.Grid)){ReturnToFern();return;}
        if(connected&&!verifyingWalk&&CanExplore&&ExplorationPassageSequence.Reached(previous,foot,scenery.Exit,scenery.Grid)){BeginConclusion();if(transitioning)return;}
        if(connected&&CanExplore&&motion.Length()>0){distanceSinceSave+=motion.Length();if(distanceSinceSave>130)Save();}
        Layout(motion.Length(),dt);
    }
    public override void _Process(double delta)
    {
        if(scenery==null||transitioning)return;
        if(tour&&path.Count==0&&foot.DistanceTo(scenery.Exit)<14&&((filmTail+=(float)delta)>=1.6f)){GetTree().Quit();return;}
        Tick((float)Math.Min(delta,.06),!tour);
    }
    void Layout(float moved,float dt,bool snap=false)
    {
        viewport=GetViewportRect().Size;
        float fit=viewport.Y/scenery.Extent.Y;
        var target=new Vector2(foot.X+(flip?-110:110),scenery.Extent.Y*.57f);
        focus=snap?target:focus.Lerp(target,1-Mathf.Exp(-3.8f*dt));
        zoom=reduced?1:1.13f;
        world.Scale=Vector2.One*(fit*zoom);var min=viewport-scenery.Extent*world.Scale;var want=viewport*.5f-focus*world.Scale;
        world.Position=new(min.X>0?min.X*.5f:Mathf.Clamp(want.X,min.X,0),min.Y>0?min.Y*.5f:Mathf.Clamp(want.Y,min.Y,0));
        ExplorationCharsets.Place(hero,foot,Cell,row,ExplorationCharsets.Frame(distance,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        scenery.PassageMarkersVisible=connected&&CanExplore&&!arts.BlocksMovement;
        scenery.Update(foot,focus,flip,dt);
        scenery.Life.Update(dt,foot,CanExplore);
        hero.Modulate=new Color(.95f,.98f,1f).Lerp(new Color(.83f,.83f,.80f),scenery.LightLevel);
        bool show=CanExplore&&veil.Active&&!arts.IsOpen;veilTint.Visible=veilGround.Visible=show;
        if(show)
        {
            veilGround.Position=foot-ExplorationVeil.GroundRadius*1.12f;
            float pulse=reduced?.75f:.75f+.12f*Mathf.Sin(clock*3.2f);
            veilGroundMaterial.SetShaderParameter("pulse",pulse);veilMaterial.SetShaderParameter("pulse",pulse);
            veilMaterial.SetShaderParameter("foot",world.Transform*foot/viewport);veilMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale.X/viewport);
        }
        arts.Layout(foot,hero,dt);
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!transitioning&&!menu.Visible;
        hud.QueueRedraw();
    }
    void Verify()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        scenery.Life.Verify(AmbientLife.Room.Corridor);
        Require(scenery.LayerCount==16&&scenery.Can(scenery.Arrival)&&scenery.Can(scenery.Exit)&&!scenery.Can(new Vector2(1300,300)),"Calques, seuils et parois du corridor.");
        verifyingWalk=true;float first=scenery.LightLevel,firstX=world.Position.X,last=first;
        var bag=inventory.Export();int steps=0;
        _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.Exit});
        for(int i=0;i<3000&&path.Count>0;i++)
        {
            var prev=foot;Tick(.04f,false);Require(scenery.Can(foot),"Sortie du masque.");
            if(foot.X>=prev.X)Require(scenery.LightLevel+1e-5f>=last,"La lumière doit croître vers l’issue.");
            last=scenery.LightLevel;steps++;
        }
        Require(foot.DistanceTo(scenery.Exit)<14&&steps>250&&scenery.LightLevel>first+.60f&&world.Position.X<firstX-500,"Traversée longue, camera horizontale et luminosité progressive.");
        Require(NativePrologueInventory.Equivalent(bag,inventory.Export())&&!transitioning&&CanExplore,"Le corridor n’ajoute ni rencontre ni événement.");
        verifyingWalk=false;
        GD.Print("CORRIDOR_WALK_OK : seize calques, chemin continu, caméra horizontale et lumière croissante.");
    }
    void VerifyFlow()
    {
        try
        {
            if(NativePrologueTravel.Stage(GetTree())=="corridor-finale"&&connected)
            {
                NativePrologueTravel.VerifyBag(GetTree());
                _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.Exit});
                for(int i=0;i<3000&&path.Count>0&&!transitioning;i++)Tick(.04f,false);
                if(!transitioning||NativeProfile.Resume is not {Scene:"corridor",Completed:false,X:2928,Y:682})
                    throw new InvalidOperationException("La marche réelle doit déclencher l’Acte II au seuil final.");
                return;
            }
            if(NativePrologueTravel.Stage(GetTree())!="corridor-enter"||!connected||!inventory.FernIntroComplete)
                throw new InvalidOperationException("Arrivée réelle depuis la Faille non confirmée.");
            NativePrologueTravel.VerifyBag(GetTree());NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("corridor",foot,4,campArrival));
            Verify();NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("corridor",foot,4,campArrival));
            NativePrologueTravel.SetStage(GetTree(),"corridor-return");
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.Entrance});
            for(int i=0;i<3000&&path.Count>0&&!transitioning;i++)Tick(.04f,false);
            if(!transitioning)throw new InvalidOperationException("Le retour du corridor doit conduire à la Faille.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);GD.Print("Corridor capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
