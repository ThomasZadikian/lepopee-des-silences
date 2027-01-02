using Godot;
using System.Text.Json;

// Native basement exploration and one-time introduction to the four Arts.
public partial class TempleLentilles : Node2D
{
    const float Speed=185;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly bool reduced=PlayerPreferences.Current.Reduced;
    readonly Queue<Vector2> path=new();
    Node2D world=null!;
    TempleAtriumScenery scenery=null!;
    TempleLensLights lights=null!;
    TempleSupplyChest? supplyChest;
    Sprite2D hero=null!;
    Vector2 extent,viewport,foot,entrance,exit,unblocked,blocked;
    float steps,previewWait=.8f;
    int row=3,leg;
    bool flip,preview;
    Control hud=null!;
    ExplorerNotebook notebook=null!;
    ExplorationArtPalette quickArts=null!;
    NativeConversationOverlay dialog=null!;
    Button notebookButton=null!,artsButton=null!,menuButton=null!;
    string dialogTitle="",dialogText="";
    float letterTime;
    CampGrid Grid=>dynamicGrid??scenery.Grid;

    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"lentilles",()=>foot);
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/lentilles.json"));
            var data=doc.RootElement;
            extent=new(data.GetProperty("width").GetSingle(),data.GetProperty("height").GetSingle());
            entrance=Point(data.GetProperty("entrance"));exit=Point(data.GetProperty("exit"));
            foot=entrance;viewport=GetViewportRect().Size;
            var resume=NativeProfile.Resume;
            connected=resume is {Scene:"lentilles"};
            if(connected)
            {
                NativeProfile.Resume=null;NativeProfile.Name=resume!.Name??"";
                NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
                NativeProfile.Inventory.VisitTempleRoom("lentilles");NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.TempleExplorationQuest,entrance);
                campArrival=resume.CampArrival==0?2:resume.CampArrival;
            }
            world=new Node2D{Name="ChambrePeinte"};AddChild(world);
            scenery=new(world,data,extent,reduced);
            foreach(var o in data.GetProperty("occlusions").EnumerateArray())
            {
                var polygon=o.GetProperty("polygon").EnumerateArray().Select(p=>Point(p)*extent).ToArray();
                world.AddChild(new Polygon2D{Name=o.GetProperty("role").GetString()!,Polygon=polygon,Texture=scenery.Plate,
                    UV=polygon.Select(p=>p/extent*scenery.Plate.GetSize()).ToArray(),
                    ZIndex=TempleAtriumScenery.Depth(o.GetProperty("depth").GetSingle()*extent.Y)+2,
                    TextureFilter=CanvasItem.TextureFilterEnum.Linear});
            }
            lights=new(world,scenery,data,extent,reduced);
            hero=new Sprite2D{Name="Porteur",Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            var demonstration=lights.Lenses[2];
            // Cross its ray with the real character, leaving the other four
            // independently lit. Locate suitable feet in the actual grid.
            var middle=demonstration.Source.Lerp(demonstration.Aim,.56f);
            blocked=NearestWalkable(middle+new Vector2(0,40));
            unblocked=NearestWalkable(middle+new Vector2(0,160));
            bool auditOpen=ExplorationMapAudit.Requested&&OS.GetCmdlineUserArgs().Contains("--map-audit-open");
            if(auditOpen){NativeProfile.Inventory.IntroduceArtsFromStory();NativeProfile.Inventory.ObserveLensRock();NativeProfile.Inventory.MoveLensRock();}
            BuildUi();BuildArrival(data.GetProperty("arrival"));BuildStory(data);BuildPuzzle(data.GetProperty("sealedPassage"));
            quickArts=new ExplorationArtPalette(this,world,hud,()=>PuzzleFree,()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4),lensVeil,SaveLens,()=>{path.Clear();pendingPuzzle=null;},p=>Grid.Can(p),-1997,1,reduced);
            PlaceBlock(NativeProfile.ArtsIntroduced?blockEnd:blockStart);BuildTempleRat();
            supplyChest=TempleSupplyChest.Mount("lentilles",this,world,hud,scenery,()=>foot,()=>Grid,
                ()=>PuzzleFree&&!quickArts.BlocksMovement,()=>path.Count==0,Go,()=>{path.Clear();pendingPuzzle=null;},SaveLens);
            quickArts.AllowContextualSoothe=()=>!NativeProfile.Inventory.LensRatHealed;
            folieMarker=new ExplorationPassageMarker(world,"Folie",rockStand,exit,scenery.Grid,reduced);
            folieMarker.Update(0,false);
            MountLensPassages();
            if(connected&&NativeProfile.ArtsIntroduced)
            {
                var restored=new Vector2(resume!.X,resume.Y);
                foot=restored==NativePrologueTravel.LentillesFolieReturn&&NativeProfile.Inventory.LensRockMoved
                    ?FindFolieReturn():Grid.Recover(restored,entrance);
            }
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.None,()=>foot,
                ()=>connected&&PuzzleFree&&!quickArts.BlocksMovement,SaveLens,live:connected,radarGrid:()=>Grid);
            Layout(0,0);
            if(connected)NativePrologueTravel.Arrive(this,"lentilles",!NativeProfile.ArtsIntroduced,LensLeg(TempleAnnexLinks.ArrivalDoor("lentilles",foot,foot.DistanceTo(exit)<200?exit:entrance),foot));
            var args=OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Start(this,world,Grid,extent,entrance,auditOpen?"lentilles-ouvert":"lentilles",
                auditOpen?[blocked,unblocked,rockStand,exit]:[blocked,unblocked,rockStand]))return;
            if((args.Contains("--folie-flow-smoke")||args.Contains("--folie-encounter-flow-smoke"))&&connected)
            {CallDeferred(nameof(VerifyFoliePassage));return;}
            if(args.Contains("--lentilles-quick-input-smoke")){BeginPhysicalQuickSmoke();return;}
            if(args.Contains("--lentilles-smoke")){Verify();VerifyArrival();VerifyArtCosts();VerifyStory();VerifyPuzzle();GetTree().Quit();return;}
            int arrivalCapture=Array.IndexOf(args,"--lentilles-arrival-capture");
            int puzzleCapture=Array.IndexOf(args,"--lentilles-puzzle-capture");
            if(puzzleCapture>=0){CallDeferred(nameof(ExportPuzzleCapture),args.ElementAtOrDefault(puzzleCapture+1)??"user://lentilles-puzzle.png",args.ElementAtOrDefault(puzzleCapture+2)??"note");return;}
            if(args.Contains("--desktop-flow-smoke")&&NativePrologueTravel.Stage(GetTree())=="lentilles-after-gallery")
            {CallDeferred(nameof(VerifyLensFlow));return;}
            int storyCapture=Array.IndexOf(args,"--lentilles-story-capture");
            if((connected&&!NativeProfile.ArtsIntroduced)||args.Contains("--lentilles-story-preview")||storyCapture>=0)
            {
                storyMode=true;storyAutoplay=args.Contains("--lentilles-story-preview");
                if(storyCapture>=0){storyCapturePath=args.ElementAtOrDefault(storyCapture+1);storyCaptureCue=args.ElementAtOrDefault(storyCapture+2)??"dialogue";}
                StartArrival(null);return;
            }
            if(args.Contains("--lentilles-arrival-preview")||arrivalCapture>=0)
            {
                StartArrival(arrivalCapture<0?null:args.ElementAtOrDefault(arrivalCapture+1)??"user://lentilles-arrival.png");return;
            }
            preview=args.Contains("--lentilles-preview");
            if(preview){foot=unblocked;Layout(0,0);}
            int capture=Array.IndexOf(args,"--lentilles-capture");
            if(capture>=0)
            {
                foot=args.ElementAtOrDefault(capture+2) switch {"ombre"=>blocked,"ensemble"=>NearestWalkable(new(1296,1056)),"derriere"=>NearestWalkable(new(1904,528)),_=>unblocked};
                Layout(0,0);CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+1)??"user://lentilles.png");
            }
        }
        catch(Exception e){GD.PushError("Lentilles : "+e);GetTree().Quit(1);}
    }
    static Vector2 Point(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());
    Vector2 NearestWalkable(Vector2 p)
    {
        return Enumerable.Range(0,Grid.Rows).SelectMany(y=>Enumerable.Range(0,Grid.Columns)
            .Where(x=>Grid.Can(x,y)).Select(x=>new Vector2(x*Grid.Unit,y*Grid.Unit)))
            .OrderBy(x=>x.DistanceSquaredTo(p)).First();
    }
    void BuildUi()
    {
        var layer=new CanvasLayer{Layer=2};AddChild(layer);
        hud=new Control{Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(hud);
        hud.Draw+=()=>{
            if(notebook.IsOpen||dialog.Visible||arrivalActive||PuzzleBusy||transitioning)return;
            if(storyNotice!=""&&arrivalClock<noticeUntil)
            {
                NativeUi.DrawPanel(hud,NativeUi.ExplorationNotification);
                hud.DrawString(ThemeDB.FallbackFont,NativeUi.ExplorationNotification.Position+new Vector2(14,32),storyNotice,HorizontalAlignment.Left,NativeUi.ExplorationNotification.Size.X-28,NativeTypography.Body,NativeUi.Text);
            }
            NativeUi.DrawExplorationTitle(hud,"Chambre des lentilles voilées");

            NativeUi.DrawVeilTimer(hud,lensVeil);
            if(PuzzleFree&&!quickArts.BlocksMovement&&connected&&(InteractionApproach.Reaches(foot,entrance,Grid)||
                CanEnterFolie&&InteractionApproach.Reaches(foot,exit,Grid)||NativeProfile.ArtsIntroduced&&TempleAnnexLinks.Near("lentilles",foot,Grid)!=null))
                NativeUi.DrawInteractionHint(hud,hud.Size);
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>quickArts.TogglePalette());artsButton.Disabled=!NativeProfile.ArtsIntroduced;
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenMenu);
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4),SaveLens,()=>lensVeil.Unlocked,()=>{
            if(!lensVeil.Toggle()){storyNotice=lensVeil.UnavailableReason;noticeUntil=arrivalClock+3;}
            else if(lensVeil.Active)ExplorationSoundscape.Cue(this,"veil");
            SaveLens();
        },()=>lensVeil.Active);
        hud.AddChild(notebook);
        notebook.BindExplorationXp(()=>foot,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue(NativeProfile.Inventory.LensRockMoved?"Descendez au bas de l’escalier.":"Cherchez un moyen de libérer l’accès aux souterrains.",NativeProfile.Inventory,"Chambre des Arts"),()=>!dialog.Visible&&!arrivalActive&&!PuzzleBusy&&!transitioning&&quickArts?.BlocksMovement!=true);
        dialog=new NativeConversationOverlay(viewport);hud.AddChild(dialog);dialog.Hide();
        dialog.AddChoice("Sauvegarder",()=>{if(!RevealText())OpenManualSave();});
        dialog.AddChoice("Retour au titre",()=>{if(!RevealText()){
            if(!connected||TrySaveLens())GetTree().ChangeSceneToFile(NativeProfile.MenuScene);
            else{dialogTitle="Sauvegarde impossible";dialogText="Réessayez avant de quitter.";letterTime=999;RefreshDialog();}
        }});
        dialog.AddChoice("Reprendre",()=>{if(!RevealText())dialog.Hide();});
        dialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){if(arrivalActive&&storyMode)AdvanceLensLine();else RevealOrClose();dialog.AcceptEvent();}};
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
    }
    void OpenMenu()
    {
        if(arrivalActive||PuzzleBusy)return;
        path.Clear();pendingPuzzle=null;dialogTitle="Menu";dialogText="Revenir à l’écran titre ou poursuivre la visite de la chambre ?";
        letterTime=999;dialog.PresentPause(notebook,dialog.Hide);
    }
    void RefreshDialog()
    {
        if(!dialog.Visible||dialogTitle=="Menu")return;
        int n=NativeUi.VisibleCharacters(dialogText,letterTime);
        dialog.Present(dialogTitle,dialogText[..n],n<dialogText.Length?"Entrée / clic : afficher":"",null,n==dialogText.Length);
    }
    bool RevealText(){if(NativeUi.VisibleCharacters(dialogText,letterTime)>=dialogText.Length)return false;letterTime=999;RefreshDialog();return true;}
    void RevealOrClose(){RevealText();}
    public override void _UnhandledInput(InputEvent e)
    {
        if(arrivalActive)
        {
            if(arrivalReady&&e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))
            {if(storyMode)AdvanceLensLine();else FinishArrivalPreview();}
            return;
        }
        if(preview||transitioning||HandlePuzzleInput(e)||quickArts.HandleInput(e))return;
        if(dialog.Visible)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k)
            {if(k.IsActionPressed(GameControls.Cancel))dialog.Hide();else if(GameControls.Advance(k))
            {if(!RevealText()&&GetViewport().GuiGetFocusOwner() is Button b)b.EmitSignal(Button.SignalName.Pressed);}}
            return;
        }
        if(notebook.HandleHotkey(e)||notebook.IsOpen)return;
        if(supplyChest?.InteractionLocked==true&&GameControls.Interact(e))return;
        if(TryQuickTargetInput(e)||supplyChest?.HandleInput(e)==true)return;
        if(e is InputEventKey{Pressed:true,Echo:false} key)
        {
            if(key.IsActionPressed(GameControls.Cancel))OpenMenu();
            if(key.IsActionPressed(GameControls.Save))OpenManualSave();
            if(GameControls.Interact(key)&&connected&&NativeProfile.ArtsIntroduced&&TempleAnnexLinks.Near("lentilles",foot,Grid) is {} annex)Go(annex.Threshold);
            else if(GameControls.Interact(key)&&!TryPuzzleNear()&&connected)
            {
                if(InteractionApproach.Reaches(foot,entrance,Grid))Go(entrance);
                else if(CanEnterFolie&&InteractionApproach.Reaches(foot,exit,Grid))Go(exit);
            }
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} m)
            {
                var at=world.GetGlobalTransformWithCanvas().AffineInverse()*m.Position;
                if(connected&&NativeProfile.ArtsIntroduced&&TempleAnnexLinks.At("lentilles",at) is {} annex){Go(annex.Threshold);return;}
                if(TryPuzzleClick(at))return;
                if(connected&&at.DistanceTo(entrance)<90)Go(entrance);
                else if(connected&&CanEnterFolie&&IsFolieLanding(at))Go(Grid.Can(at)?at:exit);
                else Go(at);
            }
    }
    ExplorationPassageSequence.Walk LensLeg(Vector2 from,Vector2 to)=>new(world,hero,Grid,from,to);
    void EnterAnnex(TempleAnnexLinks.Link annex)
    {
        transitioning=true;path.Clear();pendingPuzzle=null;quickArts.CancelContext();if(lensVeil.Active)lensVeil.Toggle();
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination(annex.Key,annex.Entry,4,campArrival),LensLeg(foot,annex.Threshold));
    }
    void Go(Vector2 at)
    {
        if(arrivalActive||PuzzleBusy||transitioning||dialog.Visible||notebook.IsOpen||!Grid.Can(at))return;
        pendingPuzzle=null;
        var route=Grid.Path(foot,at);if(route.Length==0)return;
        path.Clear();foreach(var p in route)path.Enqueue(p);
    }
    public override void _Process(double delta)
    {
        if(scenery==null||transitioning)return;
        float dt=(float)Math.Min(delta,.08);
        if(arrivalActive){TickArrival(dt);return;}
        if(PuzzleBusy){TickPhysicalQuickSmoke();TickPuzzle(dt);TickRat(dt);return;}
        if(preview&&path.Count==0)
        {
            previewWait-=dt;
            if(previewWait<=0&&leg<3)
            {
                Go(leg switch{0=>blocked,1=>unblocked,_=>entrance});leg++;previewWait=1.15f;
            }
        }
        Tick(dt,!preview);TickPhysicalQuickSmoke();
    }
    void Tick(float dt,bool controls)
    {
        var old=foot;letterTime+=dt;arrivalClock+=dt;
        if(!arrivalActive&&!notebook.IsOpen&&!dialog.Visible&&!transitioning&&!PuzzleBusy&&!quickArts.IsOpen)lensVeil.Advance(dt);
        if(!notebook.IsOpen&&!dialog.Visible&&!quickArts.BlocksMovement)
        {
            var keys=controls?ExplorationMovement.Direction():Vector2.Zero;
            if(keys!=Vector2.Zero)
            {
                supplyChest?.Cancel();path.Clear();pendingPuzzle=null;foot=ExplorationMovement.Move(foot,keys,Speed*dt,Grid.Can);
            }
            else
            {
                foot=ExplorationMovement.Follow(foot,path,Speed*dt,Grid.Can,out _);
            }
        }
        supplyChest?.Tick(dt);
        if(path.Count==0&&pendingPuzzle is string target&&!PuzzleBusy)
        {pendingPuzzle=null;InteractPuzzle(target);}
        if(PuzzleBusy){Layout(0,0);return;}
        if(connected&&NativeProfile.ArtsIntroduced&&PuzzleFree&&TempleAnnexLinks.Reached("lentilles",old,foot,Grid) is {} annex){EnterAnnex(annex);return;}
        if(connected&&ExplorationPassageSequence.Reached(old,foot,entrance,Grid)){ReturnToGallery();return;}
        if(connected&&CanEnterFolie&&AtFolieThreshold(foot)){EnterFolie();return;}
        var change=foot-old;float moved=change.Length();
        if(moved>.01f){steps+=moved;row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(change.X),change.Y)*4/Mathf.Pi)];flip=change.X<0;}
        TickRat(dt);Layout(moved,dt);
    }
    void Layout(float moved,float dt)
    {
        float fit=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y);
        world.Scale=Vector2.One*fit;world.Position=(viewport-extent*fit)*.5f;
        float depth=Mathf.Clamp((foot.Y/extent.Y-.33f)/.63f,0,1);
        float size=TempleScene.HeroCellSize*(reduced?1:Mathf.Lerp(1,.8f+.3f*depth,.45f));
        ExplorationCharsets.Place(hero,foot,size,row,ExplorationCharsets.Frame(steps,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        // The real light pass colours the original pixels directly. No baked
        // tint sampled from the dark painting and no replacement of the atlas.
        scenery.Update(foot,dt,0,flip);
        lights.Update(foot,size/128,flip,dt);
        if(quickArts!=null)
        {
            quickArts.Layout(foot,hero,dt,QuickTargetPositions());
            lights.UpdateCompanions(world,quickArts.Caster.Visible?[(quickArts.CasterFoot,quickArts.Caster.Scale.X)]:[]);
        }
        else lights.UpdateCompanions(world,[]);
        notebookButton.Visible=artsButton.Visible=menuButton.Visible=!dialog.Visible&&!transitioning&&!PuzzleBusy;
        artsButton.Disabled=!NativeProfile.ArtsIntroduced;
        if(lessonHalo!=null)
        {
            folieMarker?.Update(arrivalClock,connected&&CanEnterFolie&&PuzzleFree);LayoutLensPassages();
            LayoutPuzzleHints();LayoutRatHint();supplyChest?.Layout();RenderLessonEffects();NativeBlessingAura.Place(blessingAura,hero,arrivalClock,reduced);
            returnBubble.Visible=connected&&!dialog.Visible&&!notebook.IsOpen&&!transitioning&&!PuzzleBusy&&InteractionApproach.Reaches(foot,entrance,Grid);
            var p=world.Transform*(entrance-new Vector2(0,110));
            returnBubble.Position=new(Mathf.Clamp(p.X-122,24,viewport.X-269),Mathf.Clamp(p.Y,115,viewport.Y-145));
        }
        RefreshDialog();hud.QueueRedraw();
    }
    void Verify()
    {
        void Require(bool condition,string error){if(!condition)throw new InvalidOperationException(error);}
        PrologueVisualChecks.VerifyLive(this,"lentilles",hero);
        VerifyStairMasonry();
        Require(scenery.LayerCount==16,"Seize groupes de décor requis.");
        Require(!quickArts.HandleInput(new InputEventKey{Pressed=true,Keycode=Key.R})&&!quickArts.IsOpen,"Le raccourci des Arts reste verrouillé avant la leçon.");
        Require(Grid.Can(entrance)&&Grid.Can(exit)&&Grid.Path(entrance,exit).Length==0,"Le rocher doit bloquer réellement l’accès à l’escalier sud-ouest.");
        Require(lights.Lenses.Count==5&&lights.Lenses.All(p=>p.Light.ShadowEnabled&&p.Light.Texture!=null&&p.Source.DistanceTo(p.Aim)<600),"Chaque projecteur a besoin d'une lumière locale et de sa propre ombre.");
        var front=lights.Lenses[2];foot=blocked;Layout(0,0);
        Require(lights.CanWalkerOcclude(front)&&lights.WalkerBlocks(front,front.Aim),"Le Porteur doit intercepter le rayon du projecteur.");
        Require(!lights.WalkerBlocks(lights.Lenses[1],lights.Lenses[1].Aim),"Une ombre ne doit pas bloquer les autres projecteurs.");
        Go(unblocked);for(int i=0;i<500&&path.Count>0;i++){Tick(.05f,false);Require(Grid.Can(foot),"Sortie du masque de marche.");}
        Require(foot.DistanceTo(unblocked)<20&&!lights.WalkerBlocks(front,front.Aim),"Le rayon doit revenir lorsqu'il n'est plus obstrué.");
        // The real route passes immediately behind the fourth projector. Its
        // projected sprite can overlap the lens despite standing behind it.
        var rearLamp=lights.Lenses[3];
        var rearBase=scenery.Pieces.Single(p=>p.Id==rearLamp.Id).Foot;
        var rearPoints=Grid.Path(foot,entrance).Where(p=>p.Y<rearBase.Y-12&&p.DistanceTo(rearBase)<110).ToArray();
        Require(rearPoints.Length>0,"Le trajet de référence doit passer derrière le projecteur.");
        foreach(var p in rearPoints)
        {
            foot=p;Layout(0,0);
            Require(!lights.WalkerBlocks(rearLamp,rearLamp.Aim),$"Le Porteur derrière le projecteur coupe son rayon : {p} / support {rearBase}.");
            if(p==new Vector2(1904,528))
                Require(!lights.CanWalkerOcclude(rearLamp),"Le masque GPU du projecteur arrière doit réellement exclure le Porteur.");
        }
        // The continuous floor can select a slightly different route than the
        // old rounded-cell A*. Still exercise the original observed defect.
        var knownRear=new Vector2(1904,528);
        Require(Grid.Can(knownRear)&&Grid.Path(foot,knownRear).Length>0||foot==knownRear,"Le point exact du défaut reste accessible.");
        foot=knownRear;Layout(0,0);
        Require(!lights.WalkerBlocks(rearLamp,rearLamp.Aim)&&!lights.CanWalkerOcclude(rearLamp),"Le point exact du défaut coupe encore la lumière.");
        foot=unblocked;Layout(0,0);
        var lanternBefore=lights.Lantern.Position;
        Require(lights.Lantern.ShadowItemCullMask==1&&lights.Lantern.TextureScale*lights.Lantern.Texture!.GetWidth()<220,
            "La lanterne doit éclairer seulement son entourage, indépendamment des projecteurs.");
        Go(rockStand);for(int i=0;i<1500&&path.Count>0;i++){Tick(.05f,false);Require(Grid.Can(foot),"Collision non respectée.");}
        Require(foot.DistanceTo(rockStand)<20&&artsButton.Disabled,"Aucun déblocage prématuré des Arts.");
        Require(lights.Lantern.Position.DistanceTo(foot)<65&&lights.Lantern.Position.DistanceTo(lanternBefore)>300,
            "La lumière de la lanterne doit suivre le Porteur pendant tout le trajet.");
        GD.Print("LENTILLES_DEPTH_LANTERN_OK : passage arrière, masque par projecteur, lanterne mobile indépendante.");
        GD.Print($"TEMPLE_LENTILLES_OK : {scenery.LayerCount} groupes, {scenery.WalkableCells} cellules, {lights.Lenses.Count} projecteurs indépendants, masque joueur mobile.");
        GD.Print($"LENTILLES_PROOF : clair {unblocked} ombre {blocked} cible {front.Aim} source {front.Source}");
    }
    void VerifyArtCosts()
    {
        var original=NativeProfile.Inventory;
        var originalCycle=NativeProfile.VeilCycle;
        try
        {
            NativeProfile.Inventory=new NativePrologueInventory(55,0);
            var art=new ExplorationVeil(()=>NativeProfile.ArtsIntroduced,cycle:new());
            if(art.Toggle())throw new InvalidOperationException("Voile bloqué avant son introduction.");
            NativeProfile.Inventory.IntroduceArtsFromStory();
            if(!art.Toggle()||NativeProfile.Inventory.Mana!=0||!art.Active)
                throw new InvalidOperationException("Le Voile doit être utilisable sans aucun PM.");
            art.Advance(4.99);
            if(!art.Active||NativeProfile.Inventory.Mana!=0)throw new InvalidOperationException("Durée active de cinq secondes.");
            art.Advance(.01);
            if(art.Active||art.Toggle())throw new InvalidOperationException("Fin du Voile et début de la recharge.");
            art.Advance(9.99);
            if(art.Toggle())throw new InvalidOperationException("Recharge de dix secondes non terminée.");
            art.Advance(.01);
            if(!art.Toggle()||!art.Active)throw new InvalidOperationException("Réactivation après dix secondes.");
            art.Toggle();
            if(art.Toggle())throw new InvalidOperationException("L’annulation manuelle ne contourne pas la recharge.");
            var bag=NativeProfile.Inventory;
            int hizumi=bag.ManaFor("mane"),satyr=bag.ManaFor("thomas"),mina=bag.ManaFor("mina");
            if(bag.Soothe("porteur")!=10||bag.Vitality!=65||bag.ManaFor("mane")!=hizumi-7||bag.Soothe("mina")!=0||
               bag.TryApplyContextualArt("thomas","move-heavy-object",()=>true)||bag.TryApplyContextualArt("thomas","read-ancient-text",()=>false)||
               bag.ManaFor("thomas")!=satyr||!bag.TryApplyContextualArt("thomas","read-ancient-text",()=>true)||bag.ManaFor("thomas")!=satyr-10||
               !bag.TryApplyContextualArt("mina","move-heavy-object",()=>true)||bag.ManaFor("mina")!=mina-10)
                throw new InvalidOperationException("Les Arts consomment les PM de leur utilisateur et Apaisement ne gaspille rien sur une cible saine.");
            while(bag.ManaFor("thomas")>=10)if(!bag.TryApplyContextualArt("thomas","read-ancient-text",()=>true))throw new InvalidOperationException("Art valide refusé.");
            bool invalidApplied=false;
            if(bag.TryApplyContextualArt("thomas","read-ancient-text",()=>{invalidApplied=true;return true;})||invalidApplied)
                throw new InvalidOperationException("Un Art sans Mana ne doit pas appliquer son effet.");
            var saved=bag.Export();
            if(!NativePrologueInventory.Equivalent(saved,NativePrologueInventory.Restore(saved).Export()))
                throw new InvalidOperationException("Ressources individuelles non conservées.");
            NativeProfile.Inventory=new NativePrologueInventory();NativeProfile.Inventory.IntroduceArtsFromStory();
            NativeProfile.VeilCycle=new();
            var timer=new ExplorationVeil(()=>NativeProfile.ArtsIntroduced);
            if(!timer.Toggle())throw new InvalidOperationException("Activation du Voile impossible.");
            timer.Advance(6);
            var nextMap=new ExplorationVeil(()=>NativeProfile.ArtsIntroduced);
            if(NativeProfile.Inventory.Mana!=85||nextMap.Active||nextMap.Toggle()||Math.Abs(nextMap.CooldownRemaining-9)>0.001)
                throw new InvalidOperationException("Recharge commune à deux cartes, aucun coût, même au franchissement de la limite.");
            nextMap.Advance(9);
            if(!nextMap.Toggle())throw new InvalidOperationException("Le changement de carte ne bloque pas la recharge.");
            GD.Print("EXPLORATION_ART_MANA_OK : Voile gratuit 5 s, recharge 10 s commune, 10/10/7, soin ciblé 10 PV, reprise des ressources.");

        }
        finally{NativeProfile.Inventory=original;NativeProfile.VeilCycle=originalCycle;}
    }
    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);
        GD.Print("Lentilles capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
