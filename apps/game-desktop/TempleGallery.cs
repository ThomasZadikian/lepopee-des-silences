using Godot;
using System.Text.Json;

// Native gallery: one continuous map with a reversible south passage.
// The unbuilt lower floor remains a context-only boundary.
public partial class TempleGallery : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    const float Speed=185;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly Queue<Vector2> path=new();
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    Node2D world=null!;
    TempleAtriumScenery scenery=null!;
    PicturalCharacterLight light=null!;
    Sprite2D hero=null!;
    Vector2 extent,viewport,foot,entrance,west,junction,stairs,archWest,archEast,archCenter,returnPoint;
    enum RouteEnd { None, Return, Stair, Painting }
    RouteEnd pending;
    bool connected,transitioning,paused,checkingGeometry;
    int campArrival=2;
    string speaker="",sentence="";
    float letterTime;
    Button returnBubble=null!,stairsBubble=null!;
    readonly List<Button> dialogChoices=[];
    Rect2 archPassage;
    Vector2[] wallProof=[];
    bool archPreview;
    readonly List<Polygon2D> archMasks=[];
    float steps;
    int row=3;
    bool flip,preview;
    int previewLeg;
    float previewWait;
    Button notebookButton=null!,artsButton=null!,menuButton=null!;
    Control hud=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette quickGalleryArts=null!;
    NativeConversationOverlay dialog=null!;
    CampGrid Grid=>scenery.Grid;

    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"galerie",()=>foot);
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/gallery.json"));
            var data=doc.RootElement;
            extent=new(data.GetProperty("width").GetSingle(),data.GetProperty("height").GetSingle());
            entrance=Point(data.GetProperty("entrance"));west=Point(data.GetProperty("west"));
            junction=Point(data.GetProperty("junction"));stairs=Point(data.GetProperty("stairs"));
            var arch=data.GetProperty("arch");
            archWest=Point(arch.GetProperty("west"));archEast=Point(arch.GetProperty("east"));archCenter=Point(arch.GetProperty("center"));
            var passage=arch.GetProperty("passage");
            archPassage=new Rect2(Point(passage[0]),Point(passage[1]));
            wallProof=arch.GetProperty("wallProof").EnumerateArray().Select(Point).ToArray();
            returnPoint=Point(data.GetProperty("return"));
            foot=entrance;viewport=GetViewportRect().Size;
            world=new();AddChild(world);
            scenery=new(world,data,extent,reduced);
            // The very same painted atlas supplies occlusion silhouettes for
            // solid cutaway walls, so the hero passes *behind* the masonry.
            foreach(var occlusion in data.GetProperty("occlusions").EnumerateArray())
            {
                var polygon=occlusion.GetProperty("polygon").EnumerateArray().Select(p=>Point(p)*extent).ToArray();
                var mask=new Polygon2D{Polygon=polygon,Texture=scenery.Plate,
                    UV=polygon.Select(p=>p/extent*scenery.Plate.GetSize()).ToArray(),
                    ZIndex=TempleAtriumScenery.Depth(occlusion.GetProperty("depth").GetSingle()*extent.Y)+2,
                    TextureFilter=CanvasItem.TextureFilterEnum.Linear};
                world.AddChild(mask);
                if(occlusion.TryGetProperty("arch",out var isArch)&&isArch.GetBoolean())archMasks.Add(mask);
            }
            BuildPainting(data.GetProperty("painting"));
            light=new(scenery.Plate);
            hero=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"gallery"};
            if(connected)
            {
                NativeProfile.Resume=null;
                NativeProfile.Inventory=NativePrologueInventory.Restore(resume!.Bag);
                NativeProfile.Name=resume.Name??"";
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
                var restored=new Vector2(resume.X,resume.Y);
                foot=restored.DistanceTo(returnPoint)>=22?Grid.Recover(restored,entrance):entrance;
                NativeProfile.Inventory.MarkTemplePresented();
                NativeProfile.Inventory.VisitTempleRoom("gallery");NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.TempleExplorationQuest,foot);
            }
            BuildUi();BuildGalleryEffects();MountGalleryPassages();
            ExplorationEnduranceGauge.Attach(this,()=>hero,()=>connected?NativeProfile.Inventory:null,()=>!transitioning&&!dialog.Visible&&!notebook.IsOpen&&!quickGalleryArts.BlocksMovement);
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.Windowed,()=>foot,
                ()=>connected&&!transitioning&&!dialog.Visible&&!notebook.IsOpen&&!quickGalleryArts.BlocksMovement,
                SaveCheckpoint,()=>WorldTimePresentation.Lamps(scenery),scenery.SetNaturalLight,live:connected,radarGrid:()=>Grid);
            Layout(0,0);
            if(connected){SaveCheckpoint();NativePrologueTravel.Arrive(this,"gallery",false,GalleryLeg(TempleAnnexLinks.ArrivalDoor("gallery",foot,foot.DistanceTo(stairs)<120?stairs:returnPoint),foot));}
            var args=OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Start(this,world,Grid,extent,entrance,"galerie",west,junction,stairs,archWest,archEast,paintingStand,returnPoint))return;
            if(args.Contains("--passage-visual-smoke")){CallDeferred(nameof(VerifyPassageVisual));return;}
            if(args.Contains("--desktop-flow-smoke")&&NativePrologueTravel.Stage(GetTree()) is "gallery-after-temple" or "gallery-after-title" or "gallery-after-lentilles")
            {
                CallDeferred(nameof(VerifyGalleryFlow));return;
            }
            if(NativePrologueTravel.Stage(GetTree())=="gallery-after-temple-smoke")
            {
                if(!connected||foot!=entrance)throw new InvalidOperationException("Arrivée réelle dans la galerie non confirmée.");
                Verify();GD.Print("TEMPLE_GALLERY_ENTRY_OK : vestibule → galerie par passage réel.");GetTree().Quit();return;
            }
            if(args.Contains("--gallery-smoke")){Verify();GetTree().Quit();return;}
            archPreview=args.Contains("--gallery-arch-preview");
            preview=archPreview||args.Contains("--gallery-preview");
            if(preview)
            {
                if(archPreview){foot=archEast;Layout(0,0);}
                previewWait=.8f;hud.QueueRedraw();
            }
            var paintingCapture=Array.IndexOf(args,"--gallery-painting-capture");
            if(paintingCapture>=0)
            {
                foot=paintingStand;Layout(0,0);
                _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
                if(!dialog.Visible)throw new InvalidOperationException("Observation du tableau indisponible.");
                letterTime=999;RefreshDialog();
                CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(paintingCapture+1)??"user://painting.png");
            }
            var capture=Array.IndexOf(args,"--gallery-capture");
            if(capture>=0){foot=archEast;Layout(0,0);CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+1)??"user://gallery.png");}
        }
        catch(Exception ex){GD.PushError("Galerie : "+ex);GetTree().Quit(1);}
    }

    static Vector2 Point(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());

    void BuildUi()
    {
        var canvas=new CanvasLayer{Layer=2};AddChild(canvas);
        hud=new Control{Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore};canvas.AddChild(hud);
        hud.Draw+=()=>{
            if(notebook.IsOpen||dialog.Visible||transitioning)return;
            NativeUi.DrawExplorationTitle(hud,"Galerie du temple");

            NativeUi.DrawVeilTimer(hud,galleryVeil);
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>quickGalleryArts.TogglePalette());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenPause);
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4),SaveCheckpoint,
            ()=>galleryVeil.Unlocked,()=>{if(galleryVeil.Toggle()&&galleryVeil.Active)ExplorationSoundscape.Cue(this,"veil");SaveCheckpoint();},()=>galleryVeil.Active);
        hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue("Explorez la galerie et rejoignez l’escalier du sous-sol.",NativeProfile.Inventory,"Galerie"),()=>!dialog.Visible&&!transitioning&&quickGalleryArts?.BlocksMovement!=true);
        artsButton.Disabled=!NativeProfile.ArtsIntroduced;
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
        returnBubble=NativeUi.ExplorationButton("Vestibule du temple  ›",new Rect2(Vector2.Zero,new Vector2(260,42)),()=>Go(returnPoint,RouteEnd.Return),17);
        stairsBubble=NativeUi.ExplorationButton("Escalier descendant  ›",new Rect2(Vector2.Zero,new Vector2(260,42)),()=>Go(stairs,RouteEnd.Stair),17);
        hud.AddChild(returnBubble);hud.AddChild(stairsBubble);
        BuildPaintingUi();
        dialog=new NativeConversationOverlay(viewport);hud.AddChild(dialog);dialog.Hide();
        dialog.GuiInput+=e=>
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceDialog(false);dialog.AcceptEvent();}
        };
        quickGalleryArts=new ExplorationArtPalette(this,world,hud,()=>!dialog.Visible&&!notebook.IsOpen&&!transitioning,
            ()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4),galleryVeil,SaveCheckpoint,Stop,p=>Grid.Can(p),-1998,1,reduced);
    }

    void OpenPause()=>Present("Menu du prologue","Quitter le prologue ramène au menu. La progression du Temple est enregistrée.",true);
    ExplorationPassageSequence.Walk GalleryLeg(Vector2 from,Vector2 to)=>new(world,hero,Grid,from,to,Light:(s,p)=>light.Apply(s,p/extent,.42f));
    void StairBoundary()
    {
        if(!connected||checkingGeometry){Present("Escalier descendant","La descente vers le niveau inférieur n’est pas encore accessible.",false);return;}
        if(transitioning||!ExplorationPassageSequence.InReach(foot,stairs,Grid))return;
        transitioning=true;Stop();quickGalleryArts.CancelContext();if(galleryVeil.Active)galleryVeil.Toggle();CallDeferred(nameof(PassToLentilles));
    }
    void PassToLentilles()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("lentilles",NativePrologueTravel.LentillesEntrance,4,campArrival),GalleryLeg(foot,stairs));
    void Present(string title,string text,bool pause)
    {
        Stop();paused=pause;speaker=title;sentence=text;letterTime=0;
        foreach(var b in dialogChoices){dialog.Choices.RemoveChild(b);b.QueueFree();}
        dialogChoices.Clear();dialog.Choices.Hide();
        if(pause){dialogChoices.Add(dialog.AddChoice("Sauvegarder",()=>{if(!RevealText())OpenManualSave();}));
            dialogChoices.Add(dialog.AddChoice("Retour au menu",()=>{if(!RevealText())BackToMenu();}));}
        dialogChoices.Add(dialog.AddChoice(pause?"Reprendre":"Fermer",()=>{if(!RevealText())AcceptDialog();}));
        dialog.Show();GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        if(pause){letterTime=999;dialog.PresentPause(notebook,CloseDialog);}
        else RefreshDialog();
        Layout(0,0);
    }
    bool RevealText()
    {
        if(NativeUi.VisibleCharacters(sentence,letterTime)>=sentence.Length)return false;
        letterTime=999;RefreshDialog();return true;
    }
    void AdvanceDialog(bool confirm)
    {
        if(!dialog.Visible||RevealText())return;
        if(!paused){AcceptDialog();return;}
        if(confirm&&GetViewport().GuiGetFocusOwner() is Button b&&dialogChoices.Contains(b))
            b.EmitSignal(Button.SignalName.Pressed);
    }
    void RefreshDialog()
    {
        if(!dialog.Visible||paused)return;
        var count=NativeUi.VisibleCharacters(sentence,letterTime);
        dialog.Present(speaker,sentence[..count],count<sentence.Length?"Entrée / clic : afficher":"",null,count==sentence.Length);
    }
    void AcceptDialog(){CompletePaintingObservation();CloseDialog();}
    void CloseDialog(){dialog.Hide();paintingBackdrop.Hide();paused=false;Layout(0,0);}
    void Stop(){path.Clear();pending=RouteEnd.None;}

    NativePrologueSave.Snapshot Checkpoint()=>NativePrologueTravel.Destination("gallery",foot,4,campArrival);
    bool TrySaveCheckpoint()
    {
        if(NativePrologueSave.SuppressWrites)return true;
        if(!connected||transitioning)return false;
        bool saved=NativePrologueSave.Write(Checkpoint());
        if(!saved)GD.PushWarning("Impossible d’enregistrer la progression dans la galerie.");
        return saved;
    }
    void SaveCheckpoint()=>TrySaveCheckpoint();
    void OpenManualSave()
    {
        if(!connected||preview||transitioning||notebook.IsOpen||quickGalleryArts.BlocksMovement||dialog.Visible&&!paused)return;
        if(dialog.Visible)CloseDialog();
        Stop();NativeManualSaveOverlay.Open(this,Checkpoint());
    }
    void BackToMenu()
    {
        if(!connected||TrySaveCheckpoint())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);
        else Present("Sauvegarde impossible","Impossible d’enregistrer la partie. Réessayez avant de quitter.",true);
    }
    void ReturnToAtrium()
    {
        if(transitioning||!connected||!ExplorationPassageSequence.InReach(foot,returnPoint,Grid))return;
        transitioning=true;Stop();quickGalleryArts.CancelContext();if(galleryVeil.Active)galleryVeil.Toggle();CallDeferred(nameof(PassToAtrium));
    }
    void EnterAnnex(TempleAnnexLinks.Link annex)
    {
        transitioning=true;Stop();quickGalleryArts.CancelContext();if(galleryVeil.Active)galleryVeil.Toggle();
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination(annex.Key,annex.Entry,4,campArrival),GalleryLeg(foot,annex.Threshold));
    }
    void PassToAtrium()
    {
        if(!transitioning)return;
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("temple",NativePrologueTravel.TempleGalleryReturn,4,campArrival),GalleryLeg(foot,returnPoint));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if(connected&&!preview&&!transitioning&&!dialog.Visible&&!notebook.IsOpen&&!quickGalleryArts.BlocksMovement&&explorationCamera.Handle(e,ExplorationCameraProfile.Close)){GetViewport().SetInputAsHandled();return;}
        if(preview||transitioning)return;
        if(dialog.Visible)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k)
            {
                if(k.IsActionPressed(GameControls.Cancel))CloseDialog();
                else if(GameControls.Advance(k))AdvanceDialog(true);
            }
            return;
        }
        if(quickGalleryArts.HandleInput(e)||notebook.HandleHotkey(e)||notebook.IsOpen)return;
        if(e is InputEventKey{Pressed:true,Echo:false} k2)
        {
            // An unconnected/closed frontier can be examined for its
            // explanation, but E never traverses an open passage.
            if(GameControls.Interact(k2)&&(!connected||checkingGeometry)&&InteractionApproach.Reaches(foot,stairs,Grid))StairBoundary();
            else if(GameControls.Interact(k2)&&NearPainting())Go(paintingStand,RouteEnd.Painting);
            else if(k2.IsActionPressed(GameControls.Cancel))OpenPause();
            else if(k2.IsActionPressed(GameControls.Save))OpenManualSave();
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})
        {
            var point=world.GetLocalMousePosition();
            if(connected&&TempleAnnexLinks.At("gallery",point) is {} annex)Go(annex.Threshold);
            else if(connected&&new Rect2(returnPoint-new Vector2(172,48),new(344,96)).HasPoint(point))
                Go(returnPoint,RouteEnd.Return);
            else if(new Rect2(stairs-new Vector2(115,120),new(230,135)).HasPoint(point))
                Go(stairs,RouteEnd.Stair);
            else if(Geometry2D.IsPointInPolygon(point,paintingSurface))Go(paintingStand,RouteEnd.Painting);
            else Go(point);
        }
    }

    void Go(Vector2 at,RouteEnd onArrival=RouteEnd.None)
    {
        if(transitioning||dialog.Visible||notebook.IsOpen||!Grid.Can(at))return;
        var route=Grid.Path(foot,at);
        if(route.Length==0&&foot.DistanceTo(at)>18)return;
        Stop();foreach(var p in route)path.Enqueue(p);
        pending=onArrival;
        if(path.Count==0)Arrive();
    }
    void Arrive()
    {
        var target=pending;pending=RouteEnd.None;
        if(target==RouteEnd.Return)ReturnToAtrium();
        if(target==RouteEnd.Stair)StairBoundary();
        if(target==RouteEnd.Painting)InspectPainting();
    }

    public override void _Process(double delta)
    {
        if(scenery==null||transitioning)return;
        var dt=(float)Math.Min(delta,.08);
        if(preview&&path.Count==0)
        {
            previewWait-=dt;
            if(previewWait<=0&&previewLeg<(archPreview?2:3))
            {
                Go(archPreview?(previewLeg==0?archWest:archEast):previewLeg switch{0=>west,1=>junction,_=>stairs});
                previewLeg++;previewWait=.25f;
            }
        }
        Tick(dt,!preview);
    }

    void Tick(float dt,bool controls)
    {
        if(transitioning)return;
        elapsed+=dt;letterTime+=dt;
        if(!notebook.IsOpen&&!dialog.Visible&&!quickGalleryArts.IsOpen)galleryVeil.Advance(dt);
        var old=foot;
        if(!notebook.IsOpen&&!dialog.Visible&&!quickGalleryArts.BlocksMovement)
        {
            var keys=controls?ExplorationMovement.Direction():Vector2.Zero;
            if(keys!=Vector2.Zero)
            {
                Stop();foot=ExplorationMovement.MovePlayer(foot,keys,Speed*dt,Grid.Can,connected?NativeProfile.Inventory:null,dt:dt);
            }
            else
            {
                foot=ExplorationMovement.FollowPlayer(foot,path,Speed*dt,Grid.Can,out _,connected?NativeProfile.Inventory:null,dt:dt);
                if(path.Count==0&&pending!=RouteEnd.None)Arrive();
            }
            if(connected&&!checkingGeometry&&!transitioning&&!dialog.Visible&&TempleAnnexLinks.Reached("gallery",old,foot,Grid) is {} annex){EnterAnnex(annex);return;}
            if(!transitioning&&!dialog.Visible&&ExplorationPassageSequence.Reached(old,foot,returnPoint,Grid))
                ReturnToAtrium();
            if(connected&&!checkingGeometry&&!transitioning&&!dialog.Visible&&ExplorationPassageSequence.Reached(old,foot,stairs,Grid))StairBoundary();
        }
        var change=foot-old;float travelled=change.Length();
        if(travelled>.01f)
        {
            steps+=travelled;
            row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(change.X),change.Y)*4/Mathf.Pi)];
            flip=change.X<0;
        }
        Layout(travelled,dt);
    }

    void Layout(float moved,float dt)
    {
        float fit=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y);
        if(connected&&!preview)explorationCamera.Apply(world,viewport,extent,foot,dt,reduced,ExplorationCameraProfile.Close);
        else{explorationCamera.Suspend();world.Scale=Vector2.One*fit;world.Position=(viewport-extent*fit)*.5f;}
        float depth=Mathf.Clamp((foot.Y/extent.Y-.33f)/.63f,0,1);
        float size=TempleScene.HeroCellSize*(reduced?1:Mathf.Lerp(1,.8f+.3f*depth,.45f));
        ExplorationCharsets.Place(hero,foot,size,row,ExplorationCharsets.Frame(steps,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        light.Apply(hero,foot/extent,.42f);
        scenery.Update(foot,dt,0,flip);
        quickGalleryArts?.Layout(foot,hero,dt,applyLight:(sprite,at)=>light.Apply(sprite,at/extent,.35f));
        LayoutGalleryEffects();
        bool free=!dialog.Visible&&!notebook.IsOpen&&!transitioning;
        LayoutGalleryPassages(dt,free);
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!dialog.Visible&&!transitioning;
        artsButton.Disabled=!NativeProfile.ArtsIntroduced||transitioning;
        returnBubble.Hide();
        stairsBubble.Visible=free&&(!connected||checkingGeometry)&&InteractionApproach.Reaches(foot,stairs,Grid);
        stairsBubble.Text="E · Escalier fermé";
        LayoutPaintingMarker(free&&quickGalleryArts?.BlocksMovement!=true);
        PutBubble(returnBubble,returnPoint);PutBubble(stairsBubble,stairs);
        RefreshDialog();hud.QueueRedraw();
    }

    void PutBubble(Button button,Vector2 point)
    {
        var p=world.Transform*(point-new Vector2(0,110));
        button.Position=new Vector2(Mathf.Clamp(p.X-button.CustomMinimumSize.X/2,24,viewport.X-button.CustomMinimumSize.X-24),
            Mathf.Clamp(p.Y,115,viewport.Y-145));
    }

    async void VerifyPassageVisual()
    {
        var tree=GetTree();
        try
        {
            // Wait for the real arrival to stage the temporary Porteur; do not
            // claim success merely because the destination scene was built.
            bool passage=false;int max=0,visible=0;
            Input.ParseInputEvent(new InputEventKey{Keycode=Key.Down,PhysicalKeycode=Key.Down,Pressed=true});Input.FlushBufferedEvents();
            for(int i=0;i<360;i++)
            {
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                var troupe=world.GetChildren().OfType<Sprite2D>().Where(s=>s.Name.ToString().StartsWith("Passage_",StringComparison.Ordinal)).ToArray();
                var count=troupe.Length;
                if(troupe.Any(s=>s.Name.ToString()!="Passage_porteur"))throw new Exception("Le passage ordinaire doit afficher uniquement le Porteur.");
                visible=Math.Max(visible,troupe.Count(s=>s.Visible&&s.SelfModulate.A>.2f));
                max=Math.Max(max,count);passage|=count==1;
                if(passage&&count==0)break;
            }
            if(!passage||max!=1||visible<1||ProcessMode!=ProcessModeEnum.Disabled||foot!=entrance)throw new Exception("Marche d’arrivée réelle ou verrouillage non terminé.");
            for(int i=0;i<15;i++)await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            if(foot!=entrance||transitioning||ProcessMode!=ProcessModeEnum.Disabled)throw new Exception("Une direction maintenue ne doit pas faire retraverser le seuil.");
            Input.ParseInputEvent(new InputEventKey{Keycode=Key.Down,PhysicalKeycode=Key.Down,Pressed=false});Input.FlushBufferedEvents();
            for(int i=0;i<60&&ProcessMode==ProcessModeEnum.Disabled;i++)await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            if(ProcessMode==ProcessModeEnum.Disabled||foot!=entrance)throw new Exception("La touche relâchée rend la main.");
            NativePrologueTravel.VerifyBag(tree);
            var before=foot;Input.ParseInputEvent(new InputEventKey{Keycode=Key.Up,PhysicalKeycode=Key.Up,Pressed=true});Input.FlushBufferedEvents();
            for(int i=0;i<100&&foot.DistanceTo(before)<45;i++)await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            Input.ParseInputEvent(new InputEventKey{Keycode=Key.Up,PhysicalKeycode=Key.Up,Pressed=false});Input.FlushBufferedEvents();
            if(foot.DistanceTo(before)<45||transitioning)throw new Exception("La marche clavier n’est pas rendue au joueur.");
            GD.Print("PROLOGUE_PASSAGE_VISUAL_OK : Porteur seul, point de reprise exact, exploration rendue, inventaire intact.");
            for(int i=0;i<40;i++)await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            tree.UnloadCurrentScene();
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            tree.Quit();
        }catch(Exception ex){GD.PushError(ex.ToString());tree.Quit(1);}
    }
    void Verify()
    {
        void Require(bool good,string fact){if(!good)throw new InvalidOperationException(fact);}
        PrologueVisualChecks.VerifyLive(this,"gallery",hero);
        Require(scenery.LayerCount==16,"seize groupes de rendu réellement présents");
        Require(entrance==NativePrologueTravel.GalleryEntrance&&Grid.Can(returnPoint)&&Grid.Can(entrance)&&Grid.Can(west)&&Grid.Can(junction)&&Grid.Can(stairs)&&Grid.Can(NativePrologueTravel.GalleryLensReturn)&&Grid.Path(stairs,NativePrologueTravel.GalleryLensReturn).Length>0,"points de passage au sol");
        Require(Grid.Can(archWest)&&Grid.Can(archEast)&&Grid.Can(archCenter)&&wallProof.All(p=>!Grid.Can(p)),
            "mur infranchissable, seuil traversable");
        VerifyGalleryMasonry();
        var crossing=Grid.Path(archEast,archWest);
        Require(crossing.Length>0&&crossing.Any(p=>archPassage.HasPoint(p)),"le chemin réel passe sous l’arcade");
        // Close only the door on the actual mask: no alternative shortcut
        // behind the dividing wall or through its end.
        var mask=new bool[Grid.Columns*Grid.Rows];
        for(int y=0;y<Grid.Rows;y++)for(int x=0;x<Grid.Columns;x++)
            mask[y*Grid.Columns+x]=Grid.Can(x,y)&&!archPassage.HasPoint(new Vector2(x*Grid.Unit,y*Grid.Unit));
        var shut=new CampGrid(Grid.Columns,Grid.Rows,Grid.Unit,mask);
        Require(shut.Path(entrance,west).Length==0&&shut.Path(stairs,west).Length==0,
            "une fois la porte fermée il ne reste aucun passage dans le mur");
        Require(archMasks.Count==3,"les deux jambages et la voûte doivent avoir trois plans indépendants");
        Require(archMasks.Select(m=>m.ZIndex).Distinct().Count()==3,"chaque plan possède sa propre profondeur");
        bool Overlaps(Polygon2D component,Vector2 p)=>Geometry2D.IsPointInPolygon(p-new Vector2(0,52),component.Polygon);
        var far=archMasks.OrderBy(m=>m.ZIndex).First();
        var near=archMasks.OrderBy(m=>m.ZIndex).Last();
        // These are actual visible stone details on the painted source: the
        // stepped capital sticks out past the shaft. Its edge must occlude
        // the sprite, but the adjacent open passage must stay transparent.
        Vector2 Art(float x,float y)=>new Vector2(x/1672f,y/941f)*extent;
        Require(Geometry2D.IsPointInPolygon(Art(692,632),near.Polygon)&&
            Geometry2D.IsPointInPolygon(Art(687,670),near.Polygon)&&
            !Geometry2D.IsPointInPolygon(Art(704,632),near.Polygon),
            "la moulure saillante et le fût doivent occulter précisément, sans mordre dans l’ouverture");
        Require(crossing.Any(p=>Overlaps(far,p)&&far.ZIndex<TempleAtriumScenery.Depth(p.Y)+1),
            "devant le jambage éloigné : le corps doit apparaître par-dessus la pierre");
        Require(crossing.Any(p=>Overlaps(near,p)&&near.ZIndex>TempleAtriumScenery.Depth(p.Y)+1),
            "derrière le jambage proche : la pierre doit passer devant le corps");
        Require(crossing.Any(p=>archMasks.All(m=>!Overlaps(m,p))),"le corps redevient visible après l’arcade");
        GD.Print("TEMPLE_GALLERY_ARCH_OK : mur solide et unique arcade franchissable.");
        GD.Print("TEMPLE_GALLERY_ARCH_DEPTH_OK : trois plans, devant le jambage éloigné et derrière le proche.");
        Require(!Grid.Can(new Vector2(extent.X*.08f,extent.Y*.94f))&&!Grid.Can(new Vector2(extent.X*.92f,extent.Y*.88f)),"zone hors architecture infranchissable");
        var scene=GetTree().CurrentScene;checkingGeometry=true;
        foreach(var destination in new[]{west,junction,stairs,entrance})
        {
            Require(Grid.Path(foot,destination).Length>0,"liaison réellement praticable "+destination);
            Go(destination);
            for(int i=0;i<2000&&path.Count>0;i++){Tick(.05f,false);Require(Grid.Can(foot),"pas hors zone praticable");}
            Require(foot.DistanceTo(destination)<20&&GetTree().CurrentScene==scene,"trajet continu sans changement de scène");
            if(destination==stairs)
            {
                _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
                for(int i=0;i<60&&!dialog.Visible;i++)Tick(.05f,false);
                Require(dialog.Visible&&!transitioning&&GetTree().CurrentScene==scene,
                    "l'escalier non raccordé reste une frontière honnête");
                _UnhandledInput(new InputEventKey{Keycode=Key.Enter,Pressed=true});
                _UnhandledInput(new InputEventKey{Keycode=Key.Enter,Pressed=true});
                Require(!dialog.Visible&&GetTree().CurrentScene==scene,"la frontière ne bloque pas l’exploration");
            }
        }
        checkingGeometry=false;
        // An optional painting must be reached through the actual walkable room.
        var observationPoint=new Vector2(880,608);var beforeApproach=NativeProfile.Inventory.Export();
        Require(Grid.Can(observationPoint)&&Grid.Path(foot,observationPoint).Length>0,"le tableau est accessible dans la salle ouest");
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        Require(!dialog.Visible,"aucune observation à distance");
        Go(observationPoint);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        Require(foot.DistanceTo(observationPoint)<20,$"approche réelle du tableau : pied={foot}, cible={observationPoint}, transition={transitioning}, dialogue={dialog.Visible}, carnet={notebook.IsOpen}, Arts={quickGalleryArts.BlocksMovement}, chemin={path.Count}");
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        for(int i=0;i<80&&!dialog.Visible;i++)Tick(.05f,false);
        var bagBefore=NativeProfile.Inventory.Export();
        Require(CampDomainProof.EquivalentAfterWalking(beforeApproach,bagBefore),"approche du tableau : récupération uniquement");
        Require(dialog.Visible&&speaker=="Tableau"&&sentence.Replace('\n',' ')=="Ce tableau semble représenter un temple assez ancien qui trône en haut d’une falaise.","observation et légende exacte du tableau");
        var picture=hud.GetNodeOrNull<Control>("PaintingBackdrop");
        Require(picture is {Visible:true},"l’illustration agrandie est affichée au-dessus de la carte");
        Require(picture!.GetNodeOrNull<BackBufferCopy>("SceneCopy") is {CopyMode:BackBufferCopy.CopyModeEnum.Viewport} copy&&copy.IsVisibleInTree()&&
            picture.GetNodeOrNull<ColorRect>("SceneBlur") is {Material:ShaderMaterial} blur&&blur.IsVisibleInTree(),
            "flou du décor en temps réel, sans voile noir");
        var before=foot;Go(west);Tick(.1f,false);Require(foot==before&&path.Count==0,"pas de déplacement pendant l’observation");
        _UnhandledInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        Require(NativePrologueInventory.Equivalent(bagBefore,NativeProfile.Inventory.Export()),"une observation du tableau annulée ne paie rien");
        paintingBubble.EmitSignal(Button.SignalName.Pressed);
        Require(dialog.Visible,"réouverture du tableau après annulation");
        _UnhandledInput(new InputEventKey{Keycode=Key.Enter,Pressed=true});
        _UnhandledInput(new InputEventKey{Keycode=Key.Enter,Pressed=true});
        Require(!dialog.Visible&&!picture!.Visible&&foot==before&&
            !picture.GetNode<ColorRect>("SceneBlur").IsVisibleInTree(),"fermeture restitue le contrôle, la position et un décor net");
        var expectedPainting=NativePrologueInventory.Restore(bagBefore);
        bool newPainting=expectedPainting.RecordObservation(NativePrologueInventory.PaintingObservationId,"Le tableau de la falaise");
        Require(NativePrologueInventory.Equivalent(expectedPainting.Export(),NativeProfile.Inventory.Export())&&
            (!newPainting||NativeProfile.Inventory.LatestDiscovery is {Id:NativePrologueInventory.PaintingObservationId,Percent:.5m,Gains.Count:4}),
            "observation facultative : seule la récompense commune de 0,5 % est ajoutée");
        Require(paintingBubble.Visible&&paintingBubble.Size.X<=40,"loupe compacte, visible après lecture");
        paintingBubble.EmitSignal(Button.SignalName.Pressed);
        Require(dialog.Visible&&picture.Visible,"observation répétable par la bulle");
        _UnhandledInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        Require(!dialog.Visible&&!picture.Visible&&foot==before&&
            NativePrologueInventory.Equivalent(expectedPainting.Export(),NativeProfile.Inventory.Export()),
            "Échap referme le tableau, sans paiement supplémentaire");
        Go(entrance);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        // The close camera deliberately hides remote objects outside the viewport.
        // A marker may not be clamped to a misleading screen border.
        var anchor=new Vector2(paintingSurface.Average(p=>p.X),paintingSurface.Max(p=>p.Y));
        bool projected=NativeUi.TryWorldMarkerBounds(world.Transform,anchor,viewport,paintingBubble.CustomMinimumSize,0,out var bounds);
        Require(paintingBubble is ObservationButton&&paintingBubble.Visible==projected&&
            (!projected||paintingBubble.Position.IsEqualApprox(bounds.Position)),"loupe ancrée au tableau si celui-ci est dans le cadre");
        Require(Grid.Path(foot,observationPoint).Length>0,"le tableau reste accessible malgré le défilement");
        Go(observationPoint);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        for(int i=0;i<15;i++)Tick(.05f,false);
        Require(paintingBubble.Visible&&paintingBubble.Size.X<=40,"la loupe réapparaît à l’approche du tableau");
        Go(entrance);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        Require(foot.DistanceTo(entrance)<20,"retour libre après l’approche caméra");
        GD.Print("TEMPLE_GALLERY_PAINTING_OK : observation facultative, loupe, 0,5 % par héros, annulation et retour libre.");
        Require(scenery.Pieces.Where(p=>p.Radius.X>0).All(p=>!Grid.Can(p.Foot-new Vector2(0,p.Radius.Y*.38f))),"collisions des accessoires au sol");
        GD.Print($"TEMPLE_GALLERY_OK : 16 couches, {scenery.Pieces.Count} accessoires, {scenery.WalkableCells} cellules, entrée → salle ouest → escalier → entrée sans transition.");
    }

    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);
        GD.Print("Galerie capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
