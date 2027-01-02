using Godot;
using System.Text.Json;
using Leds.GameEngine.Domain.Runs;

public partial class TempleFern : Node2D
{
    const float Speed=132,Cell=104;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    FernScenery scenery=null!;
    Node2D world=null!;
    Sprite2D hero=null!,veilGround=null!;
    ColorRect veilTint=null!;
    ShaderMaterial veilMaterial=null!,veilGroundMaterial=null!;
    Control hud=null!;
    Button notebookButton=null!,artsButton=null!,menuButton=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette arts=null!;
    ExplorationVeil veil=null!;
    NativeConversationOverlay menu=null!,observationDialog=null!;
    enum FernObservation { Rune, Plant }
    readonly record struct ObservationSpot(Vector2 Stand,Rect2 Surface,Vector2 Anchor,string Caption,int Actor,string Text);
    // These are the existing engraved rock beneath the giant fern and the
    // prehistoric cycad in the southwest. No newly placed puzzle or asset.
    static readonly ObservationSpot[] ObservationSpots=[
        new(new(1088,424),new(1060,265,165,135),new(1120,333),"E · Observer la gravure",2,
            "Ces signes… J’en reconnais certains. Mais je ne les ai jamais vus associés de cette manière. Je ne saurais pas dire ce qu’ils signifient ensemble."),
        new(new(320,632),new(180,665,320,131),new(350,716),"E · Observer la plante",3,
            "Cette plante… Sa forme m’est familière. J’ai presque l’impression de l’avoir déjà vue dans un de mes rêves. Mais je ne sais pas pourquoi.")
    ];
    Button[] observationBubbles=[];
    sealed record FernFind(string Site,Vector2 Foot,Sprite2D Sprite,Button Bubble);
    readonly List<FernFind> hiddenFinds=[];
    FernFind? pendingFind;
    string findNotice="";
    float noticeEnd,chestLockUntil;
    FernObservation? pendingObservation,activeObservation;
    string[] observationPages=[];
    int observationPage;
    float observationLetter;
    NativePrologueInventory inventory=new();
    Vector2 foot,focus,viewport;
    readonly Queue<Vector2> path=new();
    int row,tourIndex,campArrival=2;
    bool flip,connected,transitioning,overview,tour;
    float distance,zoom=1,clock,distanceSinceSave,filmTail,objectivePulseTime;
    string FernObjective=>inventory.FernIntroComplete?"Rejoignez le passage au fond de la grotte":NativeProfile.TempleDepthObjective;
    bool CanExplore=>!StoryActive&&!transitioning&&!notebook.IsOpen&&!menu.Visible&&observationDialog?.Visible!=true;
    ExplorerNotebook.Entry[] Party()=>ExplorerNotebook.Party(connected?NativeProfile.DisplayName:"Porteur",4,inventory);
    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"faille",()=>foot);
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/faille.json"));
            world=new Node2D{Name="FaillePeinte"};AddChild(world);
            scenery=new(world,doc.RootElement,reduced);
            focus=scenery.Extent*.5f;foot=scenery.Arrival;
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"faille"};
            if(connected)
            {
                if(!NativePrologueSave.Valid(resume))throw new InvalidDataException("Reprise Faille invalide.");
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;foot=scenery.Grid.Recover(new(resume.X,resume.Y),scenery.Arrival);
            }
            else
            {
                inventory.IntroduceArtsFromStory();inventory.ObserveLensNote();inventory.ReadLensNote();inventory.ObserveLensRock();inventory.MoveLensRock();
                inventory.Grotto.Present();inventory.Grotto.Begin();inventory.Grotto.Complete();inventory.Grotto.FinishAftermath();
            }
            veil=new(()=>inventory.ArtsIntroduced,()=>inventory);
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);hero.Modulate=new(.76f,.83f,.91f);world.AddChild(hero);
            BuildUi();BuildFernStory();BuildFernFinds();
            MountFernAnnexPassages();
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.None,()=>foot,
                ()=>connected&&CanExplore&&!arts.BlocksMovement,Save,live:connected,radarGrid:()=>scenery.Grid);
            Layout(0,0);
            var args=OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Requested)
            {
                collapsed=true;scenery.BlockEntrance();foreach(var chunk in rubble)chunk.Sprite.Show();
                inventory.CompleteFernIntro();Layout(0,0);
                ExplorationMapAudit.Start(this,world,scenery.Grid,scenery.Extent,scenery.Arrival,"faille",scenery.Exit,scenery.ReturnStand,new(520,424),new(1200,480),new(1472,704));return;
            }
            if(connected)NativePrologueTravel.Arrive(this,"faille",!inventory.FernIntroComplete,FernLeg(TempleAnnexLinks.ArrivalDoor("faille",foot,foot.DistanceTo(scenery.Exit)<160?scenery.Exit:scenery.Entrance),foot));
            if(connected&&!inventory.FernIntroComplete)StartFernStory();
            if(args.Contains("--faille-flow-smoke")&&connected){CallDeferred(nameof(VerifyFlow));return;}
            if(args.Any(a=>a is "--faille-story-preview" or "--faille-story-film" or "--faille-story-smoke"))
            {
                if(!StoryActive)StartFernStory();
                if(args.Contains("--faille-story-smoke")){VerifyFernStory();GetTree().Quit();}
                return;
            }
            if(args.Contains("--faille-smoke")){Verify();GetTree().Quit();return;}
            if(args.Contains("--faille-tour")){tour=true;overview=true;}
            int capture=Array.IndexOf(args,"--faille-capture");
            if(capture>=0){overview=true;Layout(0,0);CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+1)??"user://faille.png");}
        }
        catch(Exception ex){GD.PushError("Faille : "+ex);GetTree().Quit(1);}
    }
    void BuildUi()
    {
        var layer=new CanvasLayer{Layer=2};AddChild(layer);
        hud=new Control{Size=GetViewportRect().Size,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(hud);
        hud.Draw+=()=>{
            if(!CanExplore)return;
            NativeUi.DrawExplorationTitle(hud,"Faille des fougères");

            NativeUi.DrawVeilTimer(hud,veil);
            if(!arts.BlocksMovement&&(CorridorAvailable&&(TempleAnnexLinks.Near("faille",foot,scenery.Grid)!=null||InteractionApproach.Reaches(foot,scenery.Exit,scenery.Grid))||
                !scenery.EntranceBlocked&&InteractionApproach.Reaches(foot,scenery.Entrance,scenery.Grid)))NativeUi.DrawInteractionHint(hud,hud.Size);
            if(clock<noticeEnd)
            {
                NativeUi.DrawPanel(hud,NativeUi.ExplorationNotification);
                hud.DrawString(ThemeDB.FallbackFont,NativeUi.ExplorationNotification.Position+new Vector2(14,32),findNotice,HorizontalAlignment.Left,NativeUi.ExplorationNotification.Size.X-28,NativeTypography.Body,NativeUi.Text);
            }
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>arts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,Party,Save,()=>inventory.ArtsIntroduced,()=>{if(veil.Toggle()&&veil.Active)ExplorationSoundscape.Cue(this,"veil");Save();},()=>veil.Active,()=>inventory);hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue(FernObjective,inventory,"Faille des fougères"),()=>connected&&CanExplore&&!arts.BlocksMovement);
        menu=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(menu);menu.Hide();
        menu.AddChoice("Sauvegarder",OpenManualSave);
        menu.AddChoice("Reprendre",()=>menu.Hide());
        menu.AddChoice("Retour au titre",()=>{if(!connected||TryCheckpoint())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);});
        BuildObservationUi();
        var tintLayer=new CanvasLayer{Layer=1};AddChild(tintLayer);
        veilMaterial=ExplorationVeilMaterials.Overlay();
        veilTint=new ColorRect{Material=veilMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};tintLayer.AddChild(veilTint);
        veilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veilMaterial.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        var white=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);white.Fill(Colors.White);
        veilGroundMaterial=ExplorationVeilMaterials.Ground();
        veilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(white),Centered=false,Scale=ExplorationVeil.GroundRadius*1.12f,ZIndex=-1993,Visible=false,Material=veilGroundMaterial};
        world.AddChild(veilGround);
        arts=new ExplorationArtPalette(this,world,hud,()=>CanExplore,Party,veil,Save,StopFernMovement,scenery.Can,-1992,1,reduced,()=>inventory);
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
    }
    void OpenManualSave()
    {
        if(!connected||transitioning||StoryActive||notebook.IsOpen||arts.BlocksMovement||observationDialog?.Visible==true)return;
        menu.Hide();StopFernMovement();NativeManualSaveOverlay.Open(this,NativePrologueTravel.Destination("faille",foot,4,campArrival));
    }
    void OpenMenu()
    {
        if(!CanExplore)return;StopFernMovement();arts.CancelContext();
        menu.PresentPause(notebook,menu.Hide);
    }
    bool TryCheckpoint()
    {
        if(!connected)return true;
        var checkpoint=NativePrologueTravel.Destination("faille",foot,4,campArrival);
        if(NativePrologueSave.SuppressWrites)return NativePrologueSave.Valid(checkpoint);
        if(NativePrologueSave.Write(checkpoint)){distanceSinceSave=0;return true;}
        GD.PushWarning("Sauvegarde de la Faille impossible.");return false;
    }
    void Save(){if(connected&&!transitioning&&!StoryActive)TryCheckpoint();}
    ExplorationPassageSequence.Walk FernLeg(Vector2 from,Vector2 to)=>new(world,hero,scenery.Grid,from,to);
    void ReturnToGrotto()
    {
        if(!connected||!CanExplore||scenery.EntranceBlocked||arts.BlocksMovement||!ExplorationPassageSequence.InReach(foot,scenery.Entrance,scenery.Grid))return;
        transitioning=true;path.Clear();arts.CancelContext();if(veil.Active)veil.Toggle();CallDeferred(nameof(PassToGrotto));
    }
    void PassToGrotto()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("grotte",NativePrologueTravel.GrottoFernReturn,4,campArrival),FernLeg(foot,scenery.Entrance));
    bool CorridorAvailable=>connected&&inventory.FernIntroComplete&&CanExplore&&!arts.BlocksMovement;
    void EnterFernAnnex(TempleAnnexLinks.Link link)
    {
        if(!CorridorAvailable||link.Parent!="faille")return;
        transitioning=true;StopFernMovement();arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(PassToFernAnnex),link.Key);
    }
    void PassToFernAnnex(string key)
    {
        var link=TempleAnnexLinks.Find(key)!;
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination(key,link.Entry,4,campArrival),FernLeg(foot,link.Threshold));
    }
    void EnterCorridor()
    {
        if(!CorridorAvailable||!ExplorationPassageSequence.InReach(foot,scenery.Exit,scenery.Grid))return;
        transitioning=true;StopFernMovement();arts.CancelContext();if(veil.Active)veil.Toggle();CallDeferred(nameof(PassToCorridor));
    }
    void PassToCorridor()
    {
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(
            NativePrologueTravel.Destination("faille",NativePrologueTravel.FernCorridorReturn,4,campArrival),
            NativePrologueSave.PreCorridorPath))GD.PushWarning("Sauvegarde de retour avant le corridor non disponible.");
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("corridor",NativePrologueTravel.CorridorEntrance,4,campArrival),FernLeg(foot,scenery.Exit));
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(transitioning||HandleFernStoryInput(e)||HandleObservationInput(e))return;
        if(menu.Visible){if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})menu.Hide();return;}
        if(notebook.HandleHotkey(e)||notebook.IsOpen||arts.HandleInput(e))return;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.IsActionPressed(GameControls.Cancel)){OpenMenu();return;}
            if(k.IsActionPressed(GameControls.Save)){OpenManualSave();return;}
            if(GameControls.Interact(k)&&clock<chestLockUntil)return;
            if(GameControls.Interact(k)&&FindNear() is { } find){CollectFernFind(find,true);return;}
            if(GameControls.Interact(k)&&NearbyObservation() is { } observation){GoObservation(observation);return;}
            if(GameControls.Interact(k)&&CorridorAvailable&&TempleAnnexLinks.Near("faille",foot,scenery.Grid) is {} annex){Go(annex.Threshold);return;}
            if(GameControls.Interact(k)&&CorridorAvailable&&InteractionApproach.Reaches(foot,scenery.Exit,scenery.Grid)){if(ExplorationPassageSequence.InReach(foot,scenery.Exit,scenery.Grid))EnterCorridor();else Go(scenery.Exit);return;}
            if(GameControls.Interact(k)&&!scenery.EntranceBlocked&&InteractionApproach.Reaches(foot,scenery.Entrance,scenery.Grid)){if(ExplorationPassageSequence.InReach(foot,scenery.Entrance,scenery.Grid))ReturnToGrotto();else Go(scenery.Entrance);return;}
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(new Rect2(31,332,147,189).HasPoint(at)){if(scenery.EntranceBlocked)return;at=scenery.Entrance;}
            if(FindAt(at) is { } find){ApproachFind(find);return;}
            if(inventory.FernIntroComplete)
                for(int i=0;i<ObservationSpots.Length;i++)
                    if(ObservationSpots[i].Surface.HasPoint(at)){GoObservation((FernObservation)i);return;}
            if(CorridorAvailable&&TempleAnnexLinks.At("faille",at) is {} annex){Go(annex.Threshold);return;}
            if(new Rect2(1450,130,131,180).HasPoint(at))at=scenery.Exit;
            Go(at);
        }
    }
    void Go(Vector2 at)
    {
        if(!CanExplore||arts.BlocksMovement||!scenery.Can(at))return;
        var route=scenery.Path(foot,at);if(route.Length==0){if(foot.DistanceTo(at)<12)StopFernMovement();return;}
        StopFernMovement();foreach(var cell in route)path.Enqueue(cell);
    }
    void Face(Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];flip=motion.X<0;
    }
    void Tick(float dt,bool controls)
    {
        clock+=dt;objectivePulseTime=Mathf.Max(0,objectivePulseTime-dt);if(StoryActive){TickFernStory(dt);Layout(0,dt);return;}
        if(observationDialog.Visible){observationLetter+=dt;RefreshObservation();Layout(0,dt);return;}
        var previous=foot;
        if(CanExplore&&!arts.BlocksMovement&&veil.Advance(dt))Save();
        var keys=controls&&CanExplore&&!arts.BlocksMovement?ExplorationMovement.Direction():Vector2.Zero;
        if(keys!=Vector2.Zero)
        {
            StopFernMovement();foot=ExplorationMovement.Move(foot,keys,Speed*dt,scenery.Can);
        }
        else if(CanExplore&&!arts.BlocksMovement)
        {
            foot=ExplorationMovement.Follow(foot,path,Speed*dt,scenery.Can,out _);
        }
        var motion=foot-previous;distance+=motion.Length();Face(motion);
        if(pendingFind is { } found&&(!FindVisible(found)||arts.BlocksMovement))StopFernMovement();
        if(CanExplore&&!arts.BlocksMovement&&path.Count==0&&pendingFind is { } loot)
        {
            pendingFind=null;CollectFernFind(loot);
        }
        if(CanExplore&&!arts.BlocksMovement&&path.Count==0&&pendingObservation is { } arrived)
        {
            pendingObservation=null;
            if(foot.DistanceTo(ObservationSpots[(int)arrived].Stand)<18)OpenObservation(arrived);
        }
        if(CorridorAvailable&&TempleAnnexLinks.Reached("faille",previous,foot,scenery.Grid) is {} annex){EnterFernAnnex(annex);return;}
        if(CorridorAvailable&&ExplorationPassageSequence.Reached(previous,foot,scenery.Exit,scenery.Grid)){EnterCorridor();return;}
        if(connected&&CanExplore&&ExplorationPassageSequence.Reached(previous,foot,scenery.Entrance,scenery.Grid)){ReturnToGrotto();return;}
        if(connected&&CanExplore&&motion.Length()>0){distanceSinceSave+=motion.Length();if(distanceSinceSave>130)Save();}
        Layout(motion.Length(),dt);
    }
    public override void _Process(double delta)
    {
        if(scenery==null)return;
        if(Film&&inventory.FernIntroComplete&&!StoryActive&&((filmTail+=(float)delta)>=1.6f)){GetTree().Quit();return;}
        if(tour&&path.Count==0)
        {
            Vector2[] marks=[new(400,336),new(480,296),new(616,284),new(820,410),new(720,408),new(580,440),new(860,680),new(1056,664),new(1224,640),scenery.Exit,new(245,545)];
            Go(marks[tourIndex++%marks.Length]);
        }
        Tick((float)Math.Min(delta,.06),!tour);
    }
    void Layout(float moved,float dt)
    {
        viewport=GetViewportRect().Size;float fit=Math.Min(viewport.X/scenery.Extent.X,viewport.Y/scenery.Extent.Y);
        if(reduced||overview){focus=scenery.Extent*.5f;zoom=1;}
        else
        {
            float ease=1-Mathf.Exp(-3.8f*dt);focus=focus.Lerp(StoryActive?FernStoryFocus:(scenery.Extent*.5f).Lerp(foot,.65f),ease);zoom=Mathf.Lerp(zoom,StoryActive?FernStoryZoom:1.08f,ease);
        }
        world.Scale=Vector2.One*(fit*zoom);var min=viewport-scenery.Extent*world.Scale;var want=viewport*.5f-focus*world.Scale;
        world.Position=new(min.X>0?min.X*.5f:Mathf.Clamp(want.X,min.X,0),min.Y>0?min.Y*.5f:Mathf.Clamp(want.Y,min.Y,0));
        if(StoryActive)world.Position+=FernShake;
        ExplorationCharsets.Place(hero,foot,Cell,row,ExplorationCharsets.Frame(distance,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;LayoutFernStoryActors();scenery.ExitConnected=inventory.FernIntroComplete&&!StoryActive;scenery.PassageMarkersVisible=connected&&CanExplore&&!arts.BlocksMovement;scenery.Update(foot,focus,flip,dt);
        LayoutFernAnnexPassages(dt);
        scenery.Life.Update(dt,foot,CanExplore);
        LayoutFernFinds();
        bool show=CanExplore&&veil.Active&&!arts.IsOpen;veilTint.Visible=veilGround.Visible=show;
        if(show)
        {
            veilGround.Position=foot-ExplorationVeil.GroundRadius*1.12f;
            float pulse=reduced?.75f:.75f+.12f*Mathf.Sin(clock*3.2f);
            veilGroundMaterial.SetShaderParameter("pulse",pulse);veilMaterial.SetShaderParameter("pulse",pulse);
            veilMaterial.SetShaderParameter("foot",world.Transform*foot/viewport);veilMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale.X/viewport);
            var markers=hiddenFinds.Where(FindVisible).Select(f=>world.Transform*(f.Foot-new Vector2(0,f.Sprite.Texture.GetHeight()*f.Sprite.Scale.Y/2))/viewport)
                .Concat(Enumerable.Repeat(new Vector2(-10,-10),5)).Take(5).ToArray();
            veilMaterial.SetShaderParameter("revealed",markers);
        }
        arts.Layout(foot,hero,dt,applyLight:(sprite,_)=>sprite.Modulate=new(.76f,.83f,.91f));
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!StoryActive&&!transitioning&&!menu.Visible&&!observationDialog.Visible;
        LayoutObservationBubbles();
        hud.QueueRedraw();
    }
    void Verify()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        scenery.Life.Verify(AmbientLife.Room.Fern);
        Require(scenery.LayerCount==16,"Seize calques effectifs requis.");
        Require(scenery.Can(scenery.Entrance)!=scenery.EntranceBlocked&&scenery.Can(scenery.Arrival)&&scenery.Can(scenery.Exit),"Seuils cohérents avec l’éboulement.");
        Require(!scenery.Can(new(780,480))&&!scenery.Can(new(1100,350)),"Ruisseau et racines non praticables.");
        // Each route uses actual clicks and movement. No repositioning through water.
        foreach(var at in new[]{new Vector2(400,336),new(480,296),new(616,284),new(820,410),new(720,408),new(580,440),new(860,680),new(1056,664),new(1224,640),connected?new Vector2(1370,400):scenery.Exit,scenery.Arrival})
        {
            Require(scenery.Can(at),"Repère inaccessible "+at);
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*at});
            for(int i=0;i<1800&&path.Count>0;i++){Tick(.04f,false);Require(scenery.Can(foot),"Sortie du masque.");}
            Require(foot.DistanceTo(at)<14,"Marche réelle incomplète vers "+at+" : "+foot);
        }
        GD.Print("FERN_WALK_OK : seize couches, déplacements, eau et obstacles.");
    }
    void VerifyFlow()
    {
        try
        {
            if(!inventory.Grotto.AftermathComplete||!connected)throw new InvalidOperationException("Entrée avant la fin de la grotte.");
            NativePrologueTravel.VerifyBag(GetTree());
            if(NativePrologueTravel.Stage(GetTree())=="corridor-return")
            {
                if(foot.DistanceTo(NativePrologueTravel.FernCorridorReturn)>1||StoryActive||!inventory.FernIntroComplete||inventory.FernRingOwner!="mina")
                    throw new InvalidOperationException("Reprise Faille depuis le corridor incohérente.");
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("faille",foot,4,campArrival));
                GD.Print("CORRIDOR_FLOW_OK : passage après scène, lumière, sauvegarde et retour sans nouvelle cinématique.");
                GD.Print("FERN_FLOW_OK : porte de la Salamandre, scène, reprise sans répétition, exploration bloquée côté entrée.");
                NativePrologueTravel.SetStage(GetTree(),"corridor-finale");
                _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.Exit});
                for(int i=0;i<2000&&path.Count>0&&!transitioning;i++)Tick(.04f,false);
                if(!transitioning)throw new InvalidOperationException("Repartir vers l’issue du corridor après le retour.");
                return;
            }
            if(NativePrologueTravel.Stage(GetTree())=="fern-resume")
            {
                if(FernObjective!="Rejoignez le passage au fond de la grotte"||inventory.FernRingOwner!="mina"||!inventory.HasOldRing||hiddenFinds.Any(f=>f.Sprite.Visible)||!inventory.FernRuneObserved||!inventory.FernPlantObserved||!inventory.FernIntroComplete||!scenery.EntranceBlocked||StoryActive||!CanExplore||rubble.Any(c=>!c.Sprite.Visible)||actors.Skip(1).Any(a=>a.Visible))
                    throw new InvalidOperationException("Reprise : éboulement durable sans rejouer la scène.");
                // Reprise possible près d'une observation : tester E au seuil
                // condamné et non à portée d'une interaction facultative.
                _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.ReturnStand});
                for(int i=0;i<1800&&path.Count>0;i++)Tick(.04f,false);
                if(foot.DistanceTo(scenery.ReturnStand)>=14)throw new InvalidOperationException("Reprise : accès au seuil condamné.");
                _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.Entrance});
                _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
                for(int i=0;i<60;i++)Tick(.04f,false);
                if(transitioning||!scenery.EntranceBlocked||scenery.Grid.Can(scenery.Entrance))throw new InvalidOperationException("Retour interdit après l’éboulement.");
                Verify();NativePrologueTravel.SetStage(GetTree(),"corridor-enter");
                _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*scenery.Exit});
                for(int i=0;i<2000&&path.Count>0&&!transitioning;i++)Tick(.04f,false);
                if(!transitioning)throw new InvalidOperationException("La sortie de la Faille doit conduire au corridor.");
                return;
            }
            NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("faille",foot,4,campArrival));
            VerifyFernStory();
            VerifyFernObservations();
            VerifyFernLoot();
            var checkpoint=NativePrologueTravel.Destination("faille",foot,4,campArrival);
            NativePrologueTravel.VerifyCheckpoint(checkpoint);
            NativePrologueTravel.UpdateProofBag(GetTree());
            NativePrologueTravel.SetStage(GetTree(),"fern-resume");
            NativePrologueTravel.Pass(GetTree(),checkpoint);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void BuildFernFinds()
    {
        foreach(var (site,at,texture,width) in new[]{
            (NativePrologueInventory.FernRedSites[0],new Vector2(520,424),"res://assets/temple/atrium/pierre-rouge.webp",43f),
            (NativePrologueInventory.FernRedSites[1],new Vector2(1200,480),"res://assets/temple/atrium/pierre-rouge.webp",43f),
            (NativePrologueInventory.FernChestSite,new Vector2(1472,704),"res://assets/scene/tones/interior/trunk.webp",73f)})
        {
            if(!scenery.Can(at)||scenery.Path(scenery.Arrival,at).Length==0)
                throw new InvalidDataException("Objet caché inaccessible : "+site);
            var tex=GD.Load<Texture2D>(texture);
            var sprite=new Sprite2D{Name=site,Texture=tex,Centered=false,Scale=Vector2.One*(width/tex.GetWidth()),
                Visible=false,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            world.AddChild(sprite);PlaceProp(sprite,at,0);
            var label=site==NativePrologueInventory.FernChestSite?"E · Examiner le coffre":"E · Pierre gravée rouge";
            var bubble=NativeUi.ExplorationButton(label,new Rect2(Vector2.Zero,new Vector2(260,42)),
                ()=>ApproachFind(hiddenFinds.Single(f=>f.Site==site)),17);
            hud.AddChild(bubble);bubble.Hide();hiddenFinds.Add(new(site,at,sprite,bubble));
        }
    }
    bool FindVisible(FernFind f)=>inventory.FernIntroComplete&&CanExplore&&veil.Active&&!arts.IsOpen&&
        ExplorationVeil.Contains(foot,f.Foot)&&!inventory.Collected(f.Site);
    bool FindAvailable(FernFind f)=>FindVisible(f)&&!arts.BlocksMovement;
    FernFind? FindNear()=>hiddenFinds.Where(f=>FindAvailable(f)&&InteractionApproach.Reaches(foot,f.Foot,scenery.Grid))
        .OrderBy(f=>foot.DistanceSquaredTo(f.Foot)).FirstOrDefault();
    FernFind? FindAt(Vector2 at)=>hiddenFinds.Where(f=>FindAvailable(f)&&
        new Rect2(f.Sprite.Position,f.Sprite.Texture.GetSize()*f.Sprite.Scale).Grow(12).HasPoint(at))
        .OrderBy(f=>at.DistanceSquaredTo(f.Foot)).FirstOrDefault();
    void ApproachFind(FernFind f)
    {
        if(!FindAvailable(f))return;
        if(foot.DistanceTo(f.Foot)<=22){CollectFernFind(f);return;}
        Go(f.Foot);if(path.Count>0)pendingFind=f;
    }
    void CollectFernFind(FernFind f,bool keyboard=false)
    {
        if(!FindAvailable(f)||!(keyboard?InteractionApproach.Reaches(foot,f.Foot,scenery.Grid):foot.DistanceTo(f.Foot)<=22))return;
        StopFernMovement();
        var item=f.Site==NativePrologueInventory.FernChestSite?inventory.OpenFernChest():inventory.Collect(f.Site);
        if(item==null)
        {
            if(f.Site==NativePrologueInventory.FernChestSite){findNotice="Le coffre est verrouillé. Il faut une clé.";noticeEnd=clock+4.5f;hud.QueueRedraw();}
            return;
        }
        inventory.AnchorDiscovery(f.Site,f.Foot);
        if(f.Site==NativePrologueInventory.FernChestSite)chestLockUntil=clock+InteractionApproach.ChestLockSeconds;
        if(f.Site==NativePrologueInventory.FernChestSite)ExplorationSoundscape.Cue(this,"door");
        f.Sprite.Hide();f.Bubble.Hide();findNotice="";noticeEnd=0;Save();
    }
    void LayoutFernFinds()
    {
        foreach(var f in hiddenFinds)
        {
            f.Sprite.Visible=FindVisible(f);
            f.Bubble.Visible=FindAvailable(f)&&InteractionApproach.Reaches(foot,f.Foot,scenery.Grid)&&clock>=chestLockUntil;
            if(!f.Bubble.Visible)continue;
            var at=world.Transform*(f.Foot-new Vector2(0,85))-new Vector2(f.Bubble.Size.X/2,f.Bubble.Size.Y);
            f.Bubble.Position=new(Mathf.Clamp(at.X,12,viewport.X-f.Bubble.Size.X-12),Mathf.Clamp(at.Y,105,viewport.Y-f.Bubble.Size.Y-12));
        }
    }
    void VerifyFernLoot()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        Require(hiddenFinds.Count==3&&hiddenFinds.All(f=>!f.Sprite.Visible)&&!inventory.HasOldRing,"Trois objets cachés, aucun cadeau au départ.");
        Require(inventory.Collect(NativePrologueInventory.FernChestSite)==null&&inventory.OpenFernChest()==null,"Le coffre ne se ramasse pas directement et exige la clé.");
        int redBefore=inventory.Count(EngravedStones.RedKey);
        void KeyPress(Key key)=>_UnhandledInput(new InputEventKey{Pressed=true,Keycode=key});
        void Click(Vector2 point)=>_UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*point});
        void Walk()
        {
            for(int i=0;i<1800&&path.Count>0;i++){Tick(.04f,false);Require(scenery.Can(foot),"Trouvaille hors du sol praticable.");}
        }
        foreach(var f in hiddenFinds)
        {
            Require(!veil.Active,"Le Voile doit être désactivé entre les trouvailles.");
            Click(f.Foot);Walk();Require(foot.DistanceTo(f.Foot)<14,"Approche de l’objet caché : "+f.Site+" "+foot+" vers "+f.Foot);
            KeyPress(Key.E);Require(!inventory.Collected(f.Site)&&!f.Sprite.Visible,"Impossible de ramasser sans le Voile.");
            veil.Advance(10);Require(veil.Toggle(),"Activation de l'Art.");Layout(0,0);
            Require(f.Sprite.Visible&&hiddenFinds.Where(other=>other!=f).All(other=>!other.Sprite.Visible),"Le Voile révèle seulement ce qui est à portée.");
            if(f.Site==NativePrologueInventory.FernChestSite)
            {
                KeyPress(Key.E);Require(!inventory.HasOldRing&&findNotice.Contains("verrouillé"),"Coffre verrouillé sans la vieille clé.");
                // La collecte réelle de la clé est testée dans la Folie.
                Require(inventory.Collect(NativePrologueInventory.FolieKeySite)!=null,"Fixture clé de la Folie.");
            }
            Click(f.Sprite.Position+f.Sprite.Texture.GetSize()*f.Sprite.Scale/2);Walk();Layout(0,0);
            Require(inventory.Collected(f.Site)&&!f.Sprite.Visible,"Collecte réelle unique de "+f.Site);
            CollectFernFind(f);Require(veil.Toggle(),"Désactivation de l'Art.");Layout(0,0);
        }
        Require(inventory.Count(EngravedStones.RedKey)==redBefore+2&&inventory.Count(FernFinds.OldRingKey)==1&&inventory.Count(FolieFinds.OldKey)==0,
            "Deux pierres rouges, une bague unique et clé utilisée.");
        Require(inventory.Items.Single(i=>i.DefinitionKey==FernFinds.OldRingKey).Type==RunItemType.Equipment&&inventory.OpenFernChest()==null,
            "Équipement unique, pas de duplication du coffre.");
        notebook.VerifyOldRingEquipment();
        var saved=inventory.Export();var restored=NativePrologueInventory.Restore(saved);
        Require(restored.FernRingOwner=="mina"&&NativePrologueInventory.Equivalent(saved,restored.Export())&&
            !NativePrologueInventory.Valid(saved with{FernRingOwner="fantome"}),"Transfert de la bague conservé à la reprise.");
        Require(!NativePrologueInventory.Valid(saved with{Pickups=saved.Pickups.Where(p=>p.Site!=NativePrologueInventory.FolieKeySite).ToArray()}),"Pas de coffre ouvert sans clé.");
        GD.Print("FERN_LOOT_OK : trois trouvailles au Voile, clé, coffre unique, bague, équipement et sauvegarde.");
    }

    void StopFernMovement(){path.Clear();pendingObservation=null;pendingFind=null;}

    void BuildObservationUi()
    {
        observationBubbles=ObservationSpots.Select((spot,i)=>
            ObservationMarker.Create(spot.Caption,()=>GoObservation((FernObservation)i))).ToArray();
        foreach(var bubble in observationBubbles){bubble.Hide();hud.AddChild(bubble);}
        observationDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(observationDialog);observationDialog.Hide();
        observationDialog.GuiInput+=e=>
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceObservation();observationDialog.AcceptEvent();}
        };
    }

    bool ObservationsAvailable=>inventory.FernIntroComplete&&CanExplore&&!arts.BlocksMovement;
    FernObservation? NearbyObservation()
    {
        if(!ObservationsAvailable)return null;
        return Enumerable.Range(0,ObservationSpots.Length)
            .Where(i=>InteractionApproach.Reaches(foot,ObservationSpots[i].Stand,scenery.Grid))
            .OrderBy(i=>foot.DistanceTo(ObservationSpots[i].Stand))
            .Select(i=>(FernObservation?)i).FirstOrDefault();
    }
    void LayoutObservationBubbles()
    {
        for(int i=0;i<observationBubbles.Length;i++)
        {
            var bubble=observationBubbles[i];var spot=ObservationSpots[i];
            ObservationMarker.Place(bubble,world.Transform,spot.Anchor,viewport,ObservationsAvailable,
                i==0?inventory.FernRuneObserved:inventory.FernPlantObserved,near:InteractionApproach.Reaches(foot,spot.Stand,scenery.Grid));
        }
    }
    void GoObservation(FernObservation observation)
    {
        if(!ObservationsAvailable)return;
        var stand=ObservationSpots[(int)observation].Stand;
        if(!scenery.Can(stand))return;
        if(foot.DistanceTo(stand)<12){OpenObservation(observation);return;}
        var route=scenery.Path(foot,stand);
        if(route.Length==0)return;
        StopFernMovement();foreach(var p in route)path.Enqueue(p);
        pendingObservation=observation;
    }
    void OpenObservation(FernObservation observation)
    {
        if(!ObservationsAvailable||foot.DistanceTo(ObservationSpots[(int)observation].Stand)>=18)return;
        StopFernMovement();arts.CancelContext();
        var spot=ObservationSpots[(int)observation];
        Face(spot.Anchor-foot);activeObservation=observation;
        observationPages=NativeUi.Paginate(spot.Text).ToArray();observationPage=0;observationLetter=0;
        observationDialog.Show();RefreshObservation();Layout(0,0);
    }
    void RefreshObservation()
    {
        if(!observationDialog.Visible||activeObservation is not { } observation)return;
        var spot=ObservationSpots[(int)observation];string page=observationPages[observationPage];
        int n=NativeUi.VisibleCharacters(page,observationLetter);
        observationDialog.Present(StoryName(spot.Actor),page[..n],
            n<page.Length?"Entrée / clic : afficher":"Entrée / clic : continuer",portraits[actorKeys[spot.Actor]],false);
    }
    void CloseObservation(bool record)
    {
        if(activeObservation is not { } observation)return;
        observationDialog.Hide();activeObservation=null;
        if(record)
        {
            bool added=observation==FernObservation.Rune?inventory.ObserveFernRune():inventory.ObserveFernPlant();
            if(added){inventory.AnchorDiscovery(observation==FernObservation.Rune?"fern.rune":"fern.plant",ObservationSpots[(int)observation].Anchor);Save();}
        }
        Layout(0,0);
    }
    void AdvanceObservation()
    {
        if(!observationDialog.Visible)return;
        var page=observationPages[observationPage];
        if(NativeUi.VisibleCharacters(page,observationLetter)<page.Length){observationLetter=999;RefreshObservation();return;}
        if(observationPage+1<observationPages.Length){observationPage++;observationLetter=0;RefreshObservation();return;}
        CloseObservation(true);
    }
    bool HandleObservationInput(InputEvent e)
    {
        if(!observationDialog.Visible)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.IsActionPressed(GameControls.Cancel))CloseObservation(false);
            else if(GameControls.Advance(k))AdvanceObservation();
        }
        return true;
    }

    void VerifyFernObservations()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        var before=inventory.Export();
        Require(!inventory.FernRuneObserved&&!inventory.FernPlantObserved,"Observations strictement facultatives.");
        Require(!NativePrologueInventory.Valid(before with {FernIntroComplete=false,FernRuneObserved=true}),"Aucune note avant la fin de la scène.");
        void KeyPress(Key key)=>_UnhandledInput(new InputEventKey{Pressed=true,Keycode=key});
        void Click(Vector2 point)=>_UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*point});
        void Walk()
        {
            for(int i=0;i<1800&&path.Count>0;i++){Tick(.04f,false);Require(scenery.Can(foot),"Les observations utilisent le masque réel.");}
        }
        void Read()
        {
            var at=foot;
            for(int i=0;i<24&&observationDialog.Visible;i++){KeyPress(Key.Enter);Tick(.04f,false);}
            Require(CanExplore&&foot.DistanceTo(at)<1,"La lecture verrouille les déplacements puis rend la main.");
        }
        Click(ObservationSpots[(int)FernObservation.Rune].Stand);Walk();
        Require(foot.DistanceTo(ObservationSpots[(int)FernObservation.Rune].Stand)<14,"La gravure doit être accessible en marchant.");
        KeyPress(Key.E);Walk();
        Require(!CanExplore&&activeObservation==FernObservation.Rune,"La gravure doit ouvrir une observation au clavier.");
        KeyPress(Key.Escape);
        Require(CanExplore&&!inventory.FernRuneObserved,"Une observation annulée n'est pas consignée.");
        KeyPress(Key.E);Walk();Read();
        Require(inventory.FernRuneObserved&&!inventory.FernPlantObserved,"La note de Satyr seule est consignée.");
        Click(ObservationSpots[(int)FernObservation.Plant].Anchor);Walk();
        Require(!CanExplore&&activeObservation==FernObservation.Plant,"La plante doit ouvrir la réplique de Mina après le déplacement réel.");
        Read();Require(inventory.FernPlantObserved,"La note de Mina est consignée.");
        Click(ObservationSpots[(int)FernObservation.Plant].Anchor);Walk();Read();
        var expected=NativePrologueInventory.Restore(before);
        expected.ObserveFernRune();expected.ObserveFernPlant();
        Require(NativePrologueInventory.Equivalent(expected.Export(),inventory.Export()),"XP unique, aucun PM, objet ou changement de quête en observant, même plusieurs fois.");
        Require(inventory.Experience.HasDiscovery("fern.rune")&&inventory.Experience.HasDiscovery("fern.plant")&&
            inventory.LatestDiscovery is {Percent:.5m,Gains.Count:4},"Deux observations, 0,5 % par héros.");
        // Old saves already paid 2% for the rune and nothing for the plant.
        // Revisiting either must not pay again or reduce any existing total.
        var old=NativePrologueInventory.Restore(before);
        old.Experience.Discover("fern.rune",Leds.GameEngine.Application.Progression.DiscoveryKind.Lore,["porteur","mina","thomas","mane"]);
        var legacy=old.Export() with{FernRuneObserved=true,FernPlantObserved=true};
        var legacyBag=NativePrologueInventory.Restore(legacy);
        Require(!legacyBag.ObserveFernRune()&&!legacyBag.ObserveFernPlant()&&
            NativePrologueInventory.Equivalent(legacy,legacyBag.Export()),"Anciennes observations : aucun recalcul ni replay.");
        var restored=NativePrologueInventory.Restore(inventory.Export());
        var notes=NativeDiscoveries.Read(restored).Where(e=>e.Key.StartsWith("temple.faille-")).ToArray();
        Require(notes.Length==2&&notes.All(n=>!n.Resolved)&&FernObjective=="Rejoignez le passage au fond de la grotte","Seules les deux observations figurent au carnet et le passage reste l'objectif.");
        Require(scenery.Path(foot,scenery.Exit).Length>0,"Aucune observation ne ferme la sortie.");
        GD.Print("FERN_OBSERVATIONS_OK : deux observations facultatives, souris et clavier, annulation, carnet, sauvegarde et ressources.");
    }

    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);GD.Print("Faille capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
