using Godot;
using System.Text.Json;

// The same painted scene becomes playable after the one resolved encounter.
public partial class ClearingIntro
{
    const string ReturnDialogue = "Je ne m’attendais pas à devoir tuer un loup dès l’aube. Je devrais retourner au camp avant que d’autres ne reviennent.";
    const string CampDialogue = "Le camp est vers l’Est.";
    const string MovementLessonText = "Vous pouvez vous déplacer en utilisant les touches ZQSD, le pavé directionnel ou simplement cliquer sur le sol avec votre souris. Vous pouvez également cliquer directement sur l’élément avec lequel vous voulez interagir pour vous déplacer et lancer l’interaction.";
    int movementLessonPage;
    string[] MovementLessonPages=>NativeUi.Paginate(MovementLessonText).ToArray();
    void ShowMovementLesson()
    {
        said=false;Say("Déplacements",MovementLessonPages[movementLessonPage]);
    }
    ExplorationPassageMarker? clearingCampMarker;
    static readonly Vector2 CampExitPoint = new(1632,288);
    static readonly Rect2 CampExit = new(1570,230,92,124);
    readonly Queue<Vector2> freeRoute = new();
    CampGrid navigation = null!;
    bool afterCombat;
    int returnCampPhase,returnCampArrival;
    ExplorerNotebook? freeNotebook;
    ExplorationArtPalette? quickClearingArts;
    readonly ExplorationVeil freeVeil=new(()=>NativeProfile.ArtsIntroduced);
    Sprite2D? freeVeilGround;
    ColorRect? freeVeilTint;
    ShaderMaterial? freeVeilGroundShader,freeVeilTintShader;
    bool FreeVeilVisible=>beat==Beat.FreeWalk&&freeVeil.Active&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true&&quickClearingArts?.IsOpen!=true;
    void BuildFreeVeil()
    {
        var image=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);image.Fill(Colors.White);
        freeVeilGroundShader=ExplorationVeilMaterials.Ground();
        freeVeilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(image),Centered=false,Scale=ExplorationVeil.GroundRadius*1.12f,
            ZIndex=-900,Material=freeVeilGroundShader,Visible=false};
        world.AddChild(freeVeilGround);
        var layer=new CanvasLayer{Layer=0};AddChild(layer);
        freeVeilTintShader=ExplorationVeilMaterials.Overlay();
        freeVeilTint=new ColorRect{Material=freeVeilTintShader,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(freeVeilTint);freeVeilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }
    void LayoutFreeVeil()
    {
        if(freeVeilGround==null||freeVeilTint==null)return;
        freeVeilGround.Visible=freeVeilTint.Visible=FreeVeilVisible;
        if(!FreeVeilVisible)return;
        freeVeilGround.Position=heroFoot-ExplorationVeil.GroundRadius*1.12f;
        freeVeilGroundShader!.SetShaderParameter("pulse",.79f);
        freeVeilTintShader!.SetShaderParameter("foot",world.GetGlobalTransformWithCanvas()*heroFoot/mapSize);
        freeVeilTintShader.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale/mapSize);
        freeVeilTintShader.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        freeVeilTintShader.SetShaderParameter("pulse",.65f);
    }
    Button? freeNotebookButton,freeArtsButton,freeMenuButton;
    NativeConversationOverlay? freePause;

    internal static void OpenAfterBattle(SceneTree tree)
    {
        var scene=GD.Load<PackedScene>(NativeProfile.ClearingScene).Instantiate<ClearingIntro>();
        scene.afterCombat=true;
        var error=tree.ChangeSceneToNode(scene);
        if(error!=Error.Ok){scene.Free();throw new InvalidOperationException($"Retour dans la clairière impossible : {error}");}
    }

    void ShowCutHerb()
    {
        herb.Texture=cutStalks;
        var size=cutStalks.GetSize();const float width=52;
        herb.Scale=Vector2.One*(width/size.X);
        herb.Position=new Vector2(890-width/2,388-size.Y*herb.Scale.Y);
        herb.Modulate=Colors.White;herb.Show();
    }

    void PrepareReturn(NativePrologueSave.Snapshot? resume=null)
    {
        heroFoot=finalStop;wolfVisible=false;collected=true;ShowCutHerb();
        navigation=BuildNavigation();
        if(!navigation.Can(heroFoot)||!navigation.Can(CampExitPoint))
            throw new InvalidOperationException("Les points de retour de la clairière ne sont pas praticables.");
        clearingCampMarker=new(world,"Camp",NativePrologueTravel.ClearingEast,CampExitPoint,navigation,reducedMotion);
        if(!CampExit.HasPoint(clearingCampMarker.Node.Position))throw new InvalidOperationException("Repère hors de la zone de sortie de la clairière.");
        Face(Vector2.Left);zoom=1;cameraFocus=mapSize/2;veil.Color=Colors.Black;
        if(resume is {Scene:"clearing"})
        {
            NativeProfile.Inventory=NativePrologueInventory.Restore(resume.Bag);
            returnCampPhase=resume.Phase;returnCampArrival=resume.CampArrival;
            var saved=new Vector2(resume.X,resume.Y);
            heroFoot=navigation.Recover(saved,NativePrologueTravel.ClearingEast);
            if(!navigation.Can(heroFoot)||CampExit.HasPoint(heroFoot))heroFoot=NativePrologueTravel.ClearingEast;
            if(!navigation.Can(heroFoot)||CampExit.HasPoint(heroFoot))throw new InvalidOperationException("Arrivée de retour dans la clairière impraticable.");
            veil.Color=Colors.Transparent;Enter(Beat.FreeWalk);
        }
        else Enter(Beat.ReturnFade);
    }

    string FreeObjective=>returnCampArrival==0?"Retournez au camp":returnCampPhase switch
    {
        0=>"Allez voir le maître d’œuvre Basile",1=>"Recrutez Hizumi",2=>"Recrutez Satyr et Mina",
        3=>"Aller voir Basile",_=>NativeProfile.TempleDepthObjective
    };

    NativePrologueSave.Snapshot FreeCheckpoint()=>NativePrologueTravel.Destination("clearing",heroFoot,returnCampPhase,returnCampArrival);
    bool TrySaveFree()
    {
        if(NativePrologueSave.SuppressWrites)return true;
        if(beat!=Beat.FreeWalk)return false;
        bool saved=NativePrologueSave.Write(FreeCheckpoint());
        if(!saved)GD.PushWarning("Impossible d’enregistrer la clairière.");
        return saved;
    }
    void SaveFree()=>TrySaveFree();
    void OpenManualSave()
    {
        if(beat!=Beat.FreeWalk||freeNotebook?.IsOpen==true||quickClearingArts?.BlocksMovement==true)return;
        if(freePause?.Visible==true)CloseFreePause();
        freeRoute.Clear();moving=false;NativeManualSaveOverlay.Open(this,FreeCheckpoint());
    }

    void BuildFreeNotebook(CanvasLayer ui)
    {
        freeNotebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        freeNotebookButton.TooltipText=$"Ouvrir le Carnet des explorateurs ({GameControls.Label(GameControls.Book)})";
        freeNotebookButton.Hide();ui.AddChild(freeNotebookButton);
        freeNotebook=new ExplorerNotebook(freeNotebookButton,()=>ExplorerNotebook.Party(NativeProfile.DisplayName,returnCampPhase),SaveFree,
            ()=>freeVeil.Unlocked,()=>{if(freeVeil.Toggle()&&freeVeil.Active)ExplorationSoundscape.Cue(this,"veil");SaveFree();},()=>freeVeil.Active);
        BuildFreeVeil();
        ui.AddChild(freeNotebook);
        freeNotebook.BindExplorationXp(()=>heroFoot,p=>world.GetGlobalTransformWithCanvas()*p);
        freeNotebook.BindQuests(()=>QuestRegistry.Prologue(FreeObjective,NativeProfile.Inventory,"La Clairière",returnCampPhase),
            ()=>beat==Beat.FreeWalk&&freePause?.Visible!=true&&quickClearingArts?.BlocksMovement!=true);
        freeArtsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>quickClearingArts?.TogglePalette());
        freeArtsButton.Disabled=!NativeProfile.ArtsIntroduced;freeArtsButton.TooltipText=NativeProfile.ArtsLockedReason;
        freeArtsButton.Hide();ui.AddChild(freeArtsButton);
        freeMenuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenFreePause);
        freeMenuButton.TooltipText="Ouvrir le menu du prologue (Échap)";
        freeMenuButton.Hide();ui.AddChild(freeMenuButton);
        freeNotebookButton.VisibilityChanged+=()=>{freeArtsButton.Visible=freeNotebookButton.Visible;freeMenuButton.Visible=freeNotebookButton.Visible;};
        freePause=new NativeConversationOverlay(mapSize);
        ui.AddChild(freePause);freePause.Hide();
        freePause.AddChoice("Sauvegarder",OpenManualSave);
        freePause.AddChoice("Retour au menu",ReturnFreeToTitle);
        freePause.AddChoice("Reprendre",CloseFreePause);
        quickClearingArts=new ExplorationArtPalette(this,world,ui,()=>beat==Beat.FreeWalk&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true,
            ()=>ExplorerNotebook.Party(NativeProfile.DisplayName,returnCampPhase),freeVeil,SaveFree,()=>freeRoute.Clear(),p=>navigation.Can(p),-900,0,reducedMotion);
        if(!HasNode("EnduranceHUD"))ExplorationEnduranceGauge.Attach(this,()=>hero,()=>NativeProfile.Inventory,()=>beat==Beat.FreeWalk&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true&&quickClearingArts?.BlocksMovement!=true);
        NativeUi.VerifyExplorationNavigation(freeNotebookButton,freeArtsButton,freeMenuButton);
    }

    void OpenFreePause()
    {
        if(beat!=Beat.FreeWalk||freeNotebook?.IsOpen==true||freePause==null)return;
        freeRoute.Clear();moving=false;freePause.Show();
        freeNotebookButton!.Disabled=true;freeArtsButton!.Disabled=true;freeMenuButton!.Disabled=true;
        freePause.PresentPause(freeNotebook!,CloseFreePause);
    }
    void CloseFreePause()
    {
        freePause?.Hide();freeNotebookButton!.Disabled=false;freeMenuButton!.Disabled=false;
        freeArtsButton!.Disabled=!NativeProfile.ArtsIntroduced;freeMenuButton.GrabFocus();
    }
    void ReturnFreeToTitle()
    {
        if(TrySaveFree()){NativeProfile.NewPrologue=false;GetTree().ChangeSceneToFile(NativeProfile.MenuScene);}
        else freePause?.Present("Sauvegarde impossible","Réessayez avant de quitter.","",null,true);
    }

    // Walkable contact plane painted by the existing foreground path. The rock beds,
    // tree bases and dense forest remain outside; wide decorative branches occlude
    // the actor naturally instead of becoming physical walls in the air.
    static CampGrid BuildNavigation()
    {
        const int unit=16, columns=105, rows=59;
        Vector2[] outline = [new(192,494),new(246,435),new(341,418),new(494,407),new(626,350),new(755,350),
            new(885,365),new(979,383),new(1090,374),new(1216,379),new(1288,410),new(1382,416),
            new(1488,386),new(1558,322),new(1585,258),new(1650,235),new(1656,353),new(1571,430),
            new(1511,472),new(1451,549),new(1370,606),new(1260,660),new(1218,743),new(1092,792),
            new(1004,902),new(724,902),new(628,810),new(542,744),new(396,706),new(254,690),new(180,609),new(142,554)];
        // Solid tree root and stump at ground level, plus the small rock bed on the east.
        Rect2[] obstacles = [new(1288,329,197,67),new(1195,386,94,58),new(1320,610,93,43),new(1459,497,91,55)];
        bool Walkable(Vector2 point)=>Geometry2D.IsPointInPolygon(point,outline)&&!obstacles.Any(o=>o.HasPoint(point));
        var mask=new bool[columns*rows];
        for(int y=0;y<rows;y++)for(int x=0;x<columns;x++)
        {
            var point=new Vector2(x*unit,y*unit);
            mask[y*columns+x]=Walkable(point);
        }
        return new CampGrid(columns,rows,unit,mask,Walkable);
    }

    void TickReturn(float dt)
    {
        switch(beat)
        {
            case Beat.ReturnFade:
                veil.Color=new Color(0,0,0,1-Smooth(U(1.25f)));
                if(U(1.25f)>=1)Enter(Beat.ReturnLine);
                break;
            case Beat.ReturnLook:
                Face(elapsed switch { <.72f=>Vector2.Down,<1.44f=>Vector2.Left,<2.16f=>Vector2.Up,_=>Vector2.Right });
                if(elapsed>=2.88f)Enter(Beat.CampLine);
                break;
            case Beat.FreeWalk:
                if(beat==Beat.FreeWalk&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true&&quickClearingArts?.IsOpen!=true)freeVeil.Advance(dt);
                if(freeNotebook?.IsOpen==true||freePause?.Visible==true||quickClearingArts?.BlocksMovement==true)break;
                if(auto && elapsed>1 && freeRoute.Count==0)GoFree(CampExitPoint);
                Vector2 dir=ExplorationMovement.Direction();
                WalkFree(dt,dir);
                break;
            case Beat.ExitFade:
                if(!smoke&&!handoff){handoff=true;veil.Color=Colors.Transparent;OpenCamp();break;}
                veil.Color=new Color(0,0,0,Smooth(U(.75f)));
                if(U(.75f)>=1&&!handoff)
                {
                    handoff=true;
                    if(!smoke)OpenCamp();
                }
                break;
        }
    }

    bool HandleFreeInput(InputEvent e)
    {
        if(freePause?.Visible==true)
        {
            if(e.IsActionPressed(GameControls.Cancel))CloseFreePause();
            return true;
        }
        if(quickClearingArts?.HandleInput(e)==true||freeNotebook?.HandleHotkey(e)==true||freeNotebook?.IsOpen==true)return true;
        if(e.IsActionPressed(GameControls.Cancel)){OpenFreePause();return true;}
        if(e.IsActionPressed(GameControls.Save)){OpenManualSave();return true;}
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} click)
        {
            if(new[]{freeNotebookButton,freeArtsButton,freeMenuButton}.Any(b=>b?.GetGlobalRect().HasPoint(click.Position)==true))
                return true;
            GoFree(ExitBubbleVisible&&ExitBubbleRect.HasPoint(GetGlobalMousePosition())?CampExitPoint:world.GetLocalMousePosition());return true;
        }
        return false;
    }

    void GoFree(Vector2 target)
    {
        if(beat!=Beat.FreeWalk||freePause?.Visible==true)return;
        if(CampExit.HasPoint(target))target=CampExitPoint;
        var path=navigation.Path(heroFoot,target);
        if(path.Length==0)return;
        freeRoute.Clear();foreach(var step in path)freeRoute.Enqueue(step);
    }

    void WalkFree(float dt,Vector2 dir)
    {
        if(beat!=Beat.FreeWalk||freePause?.Visible==true)return;
        var previous=heroFoot;
        float budget=178*dt;
        if(dir!=Vector2.Zero)
        {
            freeRoute.Clear();heroFoot=ExplorationMovement.MovePlayer(heroFoot,dir,budget,navigation.Can,NativeProfile.Inventory,NativePrologueInventory.ExplorationParty(returnCampPhase),dt:dt);
        }
        else heroFoot=ExplorationMovement.FollowPlayer(heroFoot,freeRoute,budget,navigation.Can,out _,NativeProfile.Inventory,NativePrologueInventory.ExplorationParty(returnCampPhase),dt:dt);
        var movement=heroFoot-previous;
        moving=movement.LengthSquared()>.0001f;
        if(moving){Face(movement);stride+=movement.Length();}
        if(CampExit.HasPoint(heroFoot)){freeRoute.Clear();Face(Vector2.Right);Enter(Beat.ExitFade);}
    }

    void FrameReturn(float dt)
    {
        clearingCampMarker?.Update(atmosphereTime,beat==Beat.FreeWalk&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true&&quickClearingArts?.BlocksMovement!=true);
        const float targetZoom=1;
        zoom=Mathf.MoveToward(zoom,targetZoom,dt*1.5f);
        world.Scale=Vector2.One*zoom;
        world.Position=(mapSize/2-heroFoot*zoom).Clamp(mapSize*(1-zoom),Vector2.Zero);
        if(beat==Beat.FreeWalk)explorationCamera.Apply(world,mapSize,mapSize,heroFoot,dt,reducedMotion,ExplorationCameraProfile.Middle);
        else explorationCamera.Suspend();
        var targetTrack=(heroFoot-mapSize/2)*new Vector2(.105f,.061f);
        track=reducedMotion?Vector2.Zero:track.Lerp(targetTrack,1-Mathf.Exp(-dt*3.4f));
        ApplyDecorTravel();
    }

    bool ExitBubbleVisible=>heroFoot.DistanceTo(CampExitPoint)<220||CampExit.HasPoint(world.GetLocalMousePosition());
    Rect2 ExitBubbleRect
    {
        get
        {
            var at=world.ToGlobal(CampExitPoint)-new Vector2(0,68);
            return new Rect2(Mathf.Clamp(at.X-98,22,1450),Mathf.Clamp(at.Y,112,795),196,42);
        }
    }

    void DrawFreeHud(Control canvas)
    {
        if(freePause?.Visible==true)return;
        NativeUi.DrawExplorationTitle(canvas,"La Clairière");
        NativeUi.DrawVeilTimer(canvas,freeVeil);
    }

    ExplorationPassageSequence.Walk ClearingLeg(Vector2 from,Vector2 to)=>new(world,hero,navigation,from,to,
        Depth:p=>hero.ZIndex,Light:(s,p)=>characterLight.Apply(s,p/mapSize,.45f));
    void OpenCamp()
    {
        if(freeVeil.Active)freeVeil.Toggle();
        if(returnCampArrival==2)
        {
            NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("camp",NativePrologueTravel.CampWest,returnCampPhase,returnCampArrival),ClearingLeg(heroFoot,CampExitPoint));return;
        }
        NativeProfile.Resume=null;NativeProfile.ResumeCamp=false;NativeProfile.ArrivingFromClearing=true;NativeProfile.NewPrologue=true;
        NativePrologueTravel.LoadScene(GetTree(),NativeProfile.CampScene,"Camp des fouilles",()=>{},ClearingLeg(heroFoot,CampExitPoint));
    }

    void VerifyRevisitedClearing()
    {
        try
        {
            NativePrologueTravel.VerifyBag(GetTree());
            if(beat!=Beat.FreeWalk||heroFoot!=NativePrologueTravel.ClearingEast||wolfVisible||!collected||
                returnCampPhase!=4||returnCampArrival!=2||InDialogue||zoom!=1)
                throw new Exception("La clairière revisitée doit être libre, sans loup ni tutoriel et sans zoom.");
            var snapshot=NativePrologueTravel.Destination("clearing",heroFoot,returnCampPhase,returnCampArrival);
            NativePrologueTravel.VerifyCheckpoint(snapshot);
            if(NativePrologueTravel.Stage(GetTree())=="clearing-after-camp")
            {
                var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"iw-revisit-{Guid.NewGuid():N}.json");
                // An older saved camera-follow flag must not restore player zoom.
                if(!NativePrologueSave.Write(snapshot with{Follow=true},path))
                    throw new Exception("Le checkpoint de retour à la clairière est invalide.");
                GetTree().Root.SetMeta("prologue_backtrack_save",path);
                NativePrologueTravel.SetStage(GetTree(),"title-after-clearing");
                NativeProfile.Resume=null;NativeProfile.Name="";NativeProfile.Inventory=new();
                var error=GetTree().ChangeSceneToFile(NativeProfile.MenuScene);
                if(error!=Error.Ok)throw new Exception("Retour au titre de test impossible.");
                return;
            }
            GD.Print("CLEARING_RELAUNCH_OK : Reprendre au titre ouvre la clairière revisitée sans loup, zoom ni tutoriel.");
            if(!NativeProfile.ArtsIntroduced||freeNotebook==null)throw new InvalidOperationException("Arts après le retour à la clairière.");
            if(quickClearingArts==null)throw new InvalidOperationException("Palette de la clairière absente.");
            quickClearingArts.VerifyKeyboardPalette("thomas");Layout(0);
            if(!quickClearingArts.Projected||!quickClearingArts.Caster.Visible)throw new InvalidOperationException("Palette disponible dans la clairière revisitée.");
            quickClearingArts.CancelContext();Layout(0);
            int manaBefore=NativeProfile.Inventory.Mana;
            freeVeil.Advance(10);freeNotebook.VerifyVeilCommand();LayoutFreeVeil();
            if(!FreeVeilVisible||freeVeilGround?.Visible!=true||freeVeilTint?.Visible!=true||
                NativeProfile.Inventory.Mana!=manaBefore)throw new InvalidOperationException("Voile local et PM de la clairière revisitée.");
            freeNotebook.VerifyVeilCommand();LayoutFreeVeil();
            if(FreeVeilVisible)throw new InvalidOperationException("Le Voile doit pouvoir s'arrêter.");
            NativePrologueTravel.UpdateProofBag(GetTree());
            GoFree(CampExitPoint);
            for(int i=0;i<160&&beat==Beat.FreeWalk;i++)WalkFree(.05f,Vector2.Zero);
            if(beat!=Beat.ExitFade||!CampExit.HasPoint(heroFoot))throw new Exception("Sortie de la clairière revisitée inaccessible.");
            for(int i=0;i<30&&!handoff;i++)Tick(.05f);
            if(!handoff)throw new Exception("Fondu de retour incomplet.");
            NativePrologueTravel.SetStage(GetTree(),"camp-after-clearing");
            OpenCamp();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    void VerifyReturn()
    {
        PrologueVisualChecks.VerifyLive(this,"return",hero,world);
        if(heroFoot!=finalStop||wolfVisible||!herb.Visible||herb.Texture!=cutStalks)
            throw new Exception("Retour au lieu du duel ou état des objets incorrect.");
        for(int i=0;i<30&&beat==Beat.ReturnFade;i++){Tick(.05f);Layout(.05f);}
        if(beat!=Beat.ReturnLine||string.Join(" ",line.Split('\n'))!=ReturnDialogue)throw new Exception("Première réplique du retour absente.");
        GoFree(CampExitPoint);WalkFree(1,Vector2.Right);
        if(heroFoot!=finalStop||freeRoute.Count!=0)throw new Exception("Le joueur se déplace pendant le dialogue.");
        Advance();if(beat!=Beat.ReturnLine)throw new Exception("La réplique doit d’abord se révéler.");
        Advance();
        var directions=new HashSet<(int,bool)>();
        for(int i=0;i<70&&beat==Beat.ReturnLook;i++){Tick(.05f);Layout(.05f);directions.Add((direction,heroFlip));}
        if(beat!=Beat.CampLine||line!=CampDialogue||directions.Count!=4||direction!=2||heroFlip)
            throw new Exception("Le Porteur doit regarder dans les quatre directions avant de retrouver l’Est.");
        Advance();Advance();
        if(beat!=Beat.MovementLesson||!InDialogue||heroFoot!=finalStop)
            throw new Exception("L’aide aux commandes doit précéder la reprise du contrôle.");
        var instruction=new List<string>();
        while(beat==Beat.MovementLesson)
        {
            instruction.Add(line);GoFree(CampExitPoint);WalkFree(1,Vector2.Right);
            if(heroFoot!=finalStop||freeRoute.Count!=0)throw new Exception("Déplacement accepté pendant l’aide aux commandes.");
            Advance();Advance();
        }
        if(string.Join(" ",instruction).Replace('\n',' ')!=MovementLessonText||instruction.Count!=MovementLessonPages.Length)
            throw new Exception("L’aide doit présenter les commandes et les interactions directes.");
        if(beat!=Beat.FreeWalk||InDialogue||heroFoot!=finalStop)throw new Exception("Contrôle libre non rendu après le dernier dialogue.");
        if(freeNotebookButton?.Visible!=true||freeArtsButton?.Visible!=true||freeMenuButton?.Visible!=true||
            freeArtsButton.Disabled!=!NativeProfile.ArtsIntroduced)
            throw new InvalidOperationException("Navigation commune absente ou verrou Arts incorrect.");
        freeMenuButton.EmitSignal(Button.SignalName.Pressed);
        var frozen=heroFoot;WalkFree(.1f,Vector2.Right);
        if(freePause?.Visible!=true||heroFoot!=frozen)throw new InvalidOperationException("La pause de la clairière doit bloquer les déplacements.");
        HandleFreeInput(new InputEventKey{Pressed=true,Keycode=Key.Escape});
        if(freePause.Visible||freeNotebookButton.Disabled)throw new InvalidOperationException("La pause de la clairière doit rendre les commandes.");
        GD.Print("CLEARING_MOVEMENT_LESSON_OK : aide ZQSD, flèches, clic au sol et interactions, double validation.");
        HandleFreeInput(new InputEventKey{Pressed=true,Keycode=Key.V});
        FrameReturn(.5f);if(zoom!=1f)throw new Exception("Le zoom manuel de la clairière doit être retiré.");
        // Movement and routing exercise the same functions as keyboard and mouse controls.
        WalkFree(.05f,Vector2.Down);if(heroFoot.Y<=finalStop.Y)throw new Exception("Clavier bloqué en exploration.");
        GoFree(new Vector2(32,32));if(freeRoute.Count!=0)throw new Exception("Le joueur peut traverser les bois impénétrables.");
        GoFree(CampExitPoint);if(freeRoute.Count<2||handoff)throw new Exception("L’Est doit être rejoignable sans téléportation depuis le centre.");
        var initial=heroFoot;WalkFree(.05f,Vector2.Zero);
        if(heroFoot==initial||CampExit.HasPoint(heroFoot))throw new Exception("Le clic doit déplacer progressivement le Porteur.");
        for(int i=0;i<400&&beat==Beat.FreeWalk;i++)
        {
            WalkFree(.05f,Vector2.Zero);Layout(.05f);
            if(!navigation.Can(heroFoot))throw new Exception("Le trajet coupe un obstacle.");
        }
        if(beat!=Beat.ExitFade||!CampExit.HasPoint(heroFoot)||handoff)throw new Exception("Le chemin du Camp doit déclencher son fondu uniquement à l’Est.");
        for(int i=0;i<30&&!handoff;i++)Tick(.05f);
        if(!handoff||veil.Color.A<.999f)throw new Exception("Transition de sortie incomplète.");
        GD.Print("CLEARING_FREE_RETURN_OK : dialogues, 4 orientations, contrôle libre, trajet Est, sortie unique.");
    }
}
