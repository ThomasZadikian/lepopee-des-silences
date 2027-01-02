using Godot;

public partial class ClearingIntro : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    // The scenario encounter owns combat rules; this scene only choreographs the introduction.
    [Signal] public delegate void CombatRequestedEventHandler();
    enum Beat { FadeIn, OpeningPause, Walk1, Look1, Walk2, LookWest, FirstLine, Walk3, LookCenter,
        Walk4, LookEast, Walk5, MemoryLine, Walk6, Zoom, RevealHerb, Notice, ApproachHerb,
        InspectHerb, Pick, InspectPicked, PickLine, Listening, WolfEnter, Recoil, StandOff, Growl,
        Hesitate, ApproachWolf, InspectWolf, WoundedLine, FinalHesitation, FinalStep, Crouch, Lunge, FadeOut, Handoff,
        ReturnFade, ReturnLine, ReturnLook, CampLine, MovementLesson, FreeWalk, ExitFade }
    readonly List<string> observed = [];
    readonly List<(Sprite2D Sprite, Vector2 Origin, float Drift, bool Trunk)> movingDecor = [];
    readonly Vector2 mapSize = new(1672,941);
    readonly Vector2 heroStart=new(795,805), firstStop=new(490,740), secondStop=new(345,570),
        centerStop=new(685,650), eastStop=new(1180,655), memoryStop=new(1070,520),
        searchStop=new(925,490), herbStand=new(901,447), recoilStop=new(1035,475),
        cautiousStop=new(960,461), finalStop=new(890,450), wolfStart=new(420,265), wolfStop=new(704,438);
    Node2D world=null!;
    Sprite2D hero=null!, wolf=null!, herb=null!;
    Texture2D heroPortrait=null!, wolfPortrait=null!, herbIcon=null!, cutStalks=null!;
    const int WalkFrames = 8;
    const float WolfStride = 84f*ExpressiveBattlePoses.WolfScale;
    readonly Texture2D[] wolfSteps = new Texture2D[WalkFrames];
    Texture2D wolfRest = null!, wolfGrowl = null!, wolfCrouch = null!, wolfLunge = null!;
    int walkIndex = -1;
    bool reducedMotion, wideShot;
    Sprite2D fern = null!;
    Vector2 fernOrigin, fernPivot;
    readonly MapAtmosphere.Body[] contacts = new MapAtmosphere.Body[2];
    IntroHud hud=null!;
    MapAtmosphere atmosphere=null!;
    AmbientLife clearingLife=null!;
    int livingPlants;
    PicturalCharacterLight characterLight=null!;
    ColorRect veil=null!;
    Beat beat;
    float elapsed, stride, zoom=1, dialogueTime, atmosphereTime;
    Vector2 heroFoot, wolfFoot, cameraFocus, track;
    int direction;
    bool heroFlip, moving, said, collected, wolfVisible, handoff, auto, smoke;
    Leds.GameEngine.Domain.Runs.RunItem? pickedHerb;
    float heroLift, wolfLift;
    string speaker="", line="";
    static Texture2D Tex(string name)=>GD.Load<Texture2D>("res://assets/clairiere/"+name+".webp")
        ?? throw new InvalidOperationException(name);

    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"clairiere",()=>heroFoot);
            var args=OS.GetCmdlineUserArgs();
            var clearingResume=NativeProfile.Resume is {Scene:"clearing"}?NativeProfile.Resume:null;
            if(clearingResume!=null){afterCombat=true;NativeProfile.Resume=null;}
            smoke=args.Any(a=>a is "--clearing-intro-smoke" or "--desktop-flow-smoke");
            auto=args.Contains("--clearing-intro-autoplay");
            wideShot=args.Contains("--clearing-wide");
            reducedMotion=PlayerPreferences.Current.Reduced;
            world=GD.Load<PackedScene>("res://ClairiereDecor.tscn").Instantiate<Node2D>();
            AddChild(world);
            if(world.GetChildCount()!=17)throw new InvalidOperationException("La clairière doit conserver ses 17 groupes.");
            var herbs=world.GetNode<Node2D>("medicinales").GetChildren().OfType<Sprite2D>().ToArray();
            herb=herbs.Single(x=>x.Name.ToString().StartsWith("medicinale-violette-",StringComparison.Ordinal));
            foreach(var item in herbs)item.Hide();
            var shadows = new List<MapAtmosphere.Pool>();
            foreach (var layer in world.GetChildren().OfType<Node2D>())
            foreach (var prop in layer.GetChildren().OfType<Sprite2D>().Where(s=>s.HasMeta("parallax")))
            {
                float drift = prop.GetMeta("parallax").AsSingle();
                if (drift != 0)
                {
                    if (!reducedMotion) movingDecor.Add((prop, prop.Position, drift, layer.Name=="grands-arbres"));
                    continue;
                }
                var extent = prop.Texture.GetSize() * prop.Scale;
                if (extent.X < 56 || herbs.Contains(prop)) continue;
                var center = prop.Position + extent * new Vector2(.42f, .93f);
                shadows.Add(new(center, new(extent.X * .69f, Mathf.Min(47, extent.X * .18f)),
                    -.08f, new Color(.07f,.05f,.14f,.51f)));
            }
            herbIcon=herb.Texture!;
            cutStalks=Tex("tiges-coupees");
            fern=world.GetNode<Sprite2D>("fougeres-herbes/fougere-26");
            fernOrigin=fern.Position;
            fernPivot=fern.Texture.GetSize()*fern.Scale*new Vector2(.5f,1);
            wolfRest=Tex("loup-stand");
            wolfGrowl=Tex("loup-growl");
            wolfCrouch=Tex("loup-crouch");
            wolfLunge=Tex("loup-lunge");
            var sheet=Tex("loup-walk");
            if (sheet.GetSize()!=new Vector2(1280,320)) throw new InvalidOperationException("Atlas du loup invalide.");
            for (int i=0;i<WalkFrames;i++)
                wolfSteps[i]=new AtlasTexture { Atlas=sheet, Region=new Rect2((i%4)*320,(i/4)*160,320,160), FilterClip=true };
            heroPortrait=GD.Load<Texture2D>("res://assets/porteur-neutral.webp");
            wolfPortrait=Tex("loup-portrait");
            hero=new Sprite2D { Centered=false, Texture=new AtlasTexture {
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")), Region=new Rect2(0,0,128,128) }};
            wolf=new Sprite2D { Centered=false,Texture=wolfRest,Visible=false };
            ExplorationCharsets.Configure(hero);ExplorationCharsets.Configure(wolf);
            characterLight=new(Tex("sous-bois"));
            livingPlants=AmbientFoliage.Attach(world.GetChildren().OfType<Node2D>()
                .SelectMany(layer=>layer.GetChildren().OfType<Sprite2D>())
                .Where(prop=>prop!=fern&&(prop.Name.ToString().StartsWith("fougere-")||
                    prop.Name.ToString().StartsWith("herbe-")||prop.Name.ToString().StartsWith("fleurs-sauvages-"))),
                reducedMotion,maximum:12);
            clearingLife=new(world,AmbientLife.Room.Clearing,mapSize,reducedMotion,paintedLight:characterLight);
            world.AddChild(hero);world.AddChild(wolf);
            // All pools use the same direction as the sun breaks painted into the path.
            atmosphere=new MapAtmosphere(world,
                [new(new(1440,354),new(420,65),-.42f,new Color(1,.70f,.34f,.09f)),
                 new(new(919,548),new(520,62),-.26f,new Color(1,.69f,.32f,.08f)),
                 new(new(1160,741),new(410,62),-.35f,new Color(1,.67f,.28f,.07f))],
                [new(new(1610,80),new(330,210),0,new Color(1,.63f,.25f,.13f)),
                 new(new(1515,117),new(517,56),-.53f,new Color(1,.70f,.33f,.105f)),
                 new(new(1490,74),new(422,15),-.55f,new Color(1,.76f,.41f,.08f))],
                count:24,groundZ:-1800,backZ:235,frontZ:1400,reducedMotion:reducedMotion,
                fixedShadows:shadows.ToArray());
            var ui=new CanvasLayer{Layer=2};AddChild(ui);
            hud=new IntroHud(this){MouseFilter=Control.MouseFilterEnum.Ignore};ui.AddChild(hud);
            veil=new ColorRect{Color=Colors.Black,Size=mapSize,MouseFilter=Control.MouseFilterEnum.Ignore};ui.AddChild(veil);
            heroFoot=heroStart;wolfFoot=wolfStart;cameraFocus=mapSize/2;
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.Outdoor,()=>heroFoot,
                ()=>beat==Beat.FreeWalk&&!handoff&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true&&quickClearingArts?.BlocksMovement!=true,
                SaveFree,naturalLight:atmosphere.SetNaturalLight,radarGrid:()=>navigation);
            if(ExplorationMapAudit.Requested)
            {
                afterCombat=true;BuildFreeNotebook(ui);PrepareReturn();veil.Color=Colors.Transparent;Enter(Beat.FreeWalk);Layout();
                ExplorationMapAudit.Start(this,world,navigation,mapSize,heroFoot,"clairiere",CampExitPoint,new(540,600),new(900,600));return;
            }
            if(afterCombat)
            {
                BuildFreeNotebook(ui);PrepareReturn(clearingResume);Layout();
                NativePrologueTravel.Arrive(this,"clearing",clearingResume==null,ClearingLeg(CampExitPoint,heroFoot));
                if(smoke&&clearingResume==null){VerifyReturn();OpenCamp();}
                else if(smoke&&NativePrologueTravel.Stage(GetTree()) is "clearing-after-camp" or "clearing-after-title"){CallDeferred(nameof(VerifyRevisitedClearing));return;}
            }
            else
            {
                Enter(Beat.FadeIn); Layout();
                if(smoke){ Verify();OpenEncounter(); }
            }
        }
        catch(Exception ex){ GD.PushError(ex.ToString());GetTree().Quit(1); }
    }

    void Enter(Beat next)
    {
        if(auto)GD.Print($"Film {Engine.GetProcessFrames()} {next}");
        beat=next;elapsed=0;dialogueTime=0;said=false;line="";speaker="";
        moving=false;heroLift=wolfLift=0;
        observed.Add(beat.ToString());
        switch(beat)
        {
            case Beat.FirstLine: Say(NativeProfile.DisplayName,"J’étais persuadé d’avoir vu des herbes médicinales à cet endroit.");break;
            case Beat.MemoryLine: Say(NativeProfile.DisplayName,"Je crois me souvenir que c’était par ici.");break;
            case Beat.RevealHerb: herb.Modulate=new Color(1.23f,1.08f,1.32f);herb.Show();break;
            case Beat.PickLine: Say(NativeProfile.DisplayName,"Ah, je savais bien que je ne m’étais pas trompé !");break;
            case Beat.WolfEnter: wolfVisible=true;wolf.Show();walkIndex=0;ExplorationSoundscape.Cue(this,"foliage",wolfStart,-13);break;
            case Beat.Lunge: ExplorationSoundscape.Cue(this,"impact",wolfStop,-16);atmosphere.KickUp(wolfStop-new Vector2(24,0),finalStop-wolfStop);break;
            case Beat.Growl: ExplorationSoundscape.Cue(this,"growl",wolfStop,-9);Say("Loup","Grrr ! grrr !");break;
            case Beat.WoundedLine: Say(NativeProfile.DisplayName,"Ce loup semble blessé…");break;
            case Beat.ReturnLine: Say(NativeProfile.DisplayName,string.Join("\n", NativeUi.Paginate(ReturnDialogue)));break;
            case Beat.CampLine: Face(Vector2.Right);Say(NativeProfile.DisplayName,CampDialogue);break;
            case Beat.MovementLesson: movementLessonPage=0;ShowMovementLesson();break;
            case Beat.FreeWalk: Face(Vector2.Right);if(freeNotebookButton!=null)freeNotebookButton.Show();SaveFree();break;
            case Beat.ExitFade:freeNotebookButton?.Hide();break;
            case Beat.Handoff:
                if(handoff)throw new InvalidOperationException("Combat déclenché deux fois.");
                handoff=true;EmitSignal(SignalName.CombatRequested);
                if(!smoke) OpenEncounter();
                break;
        }
    }
    void OpenEncounter()
    {
        if(pickedHerb==null)throw new InvalidOperationException("L’herbe doit avoir été ramassée avant le combat.");
        BattleScreen.OpenClearingTutorial(GetTree(),pickedHerb);
    }

    void Say(string who,string text){speaker=who;line=text; dialogueTime=0;}
    bool InDialogue=>line.Length!=0;
    int VisibleCharacters=>said?line.Length:NativeUi.VisibleCharacters(line,dialogueTime,NativeUi.CinematicCharacterRate);
    void Advance()
    {
        if(!InDialogue)return;
        if(!said && VisibleCharacters<line.Length){said=true;return;}
        if(beat==Beat.MovementLesson&&movementLessonPage+1<MovementLessonPages.Length)
        {movementLessonPage++;ShowMovementLesson();return;}
        Enter(beat switch{Beat.FirstLine=>Beat.Walk3,Beat.MemoryLine=>Beat.Walk6,Beat.PickLine=>Beat.Listening,
            Beat.Growl=>Beat.Hesitate,Beat.WoundedLine=>Beat.FinalHesitation,
            Beat.ReturnLine=>Beat.ReturnLook,Beat.CampLine=>Beat.MovementLesson,Beat.MovementLesson=>Beat.FreeWalk,_=>throw new InvalidOperationException()});
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(afterCombat&&beat==Beat.FreeWalk&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true&&quickClearingArts?.BlocksMovement!=true&&explorationCamera.Handle(e,ExplorationCameraProfile.Middle)){GetViewport().SetInputAsHandled();return;}
        if(afterCombat&&beat==Beat.ExitFade)return;
        if(afterCombat&&beat==Beat.FreeWalk&&HandleFreeInput(e))return;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.IsActionPressed(GameControls.Cancel)){if(afterCombat&&beat==Beat.FreeWalk)SaveFree();NativeProfile.NewPrologue=false;GetTree().ChangeSceneToFile(NativeProfile.MenuScene);return;}
            if(GameControls.Advance(k))Advance();
        }
        else if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})Advance();
    }
    static float Smooth(float t)=>t*t*(3-2*t);
    float U(float duration)=>Mathf.Clamp(elapsed/duration,0,1);
    void Step(Vector2 a,Vector2 b,float duration,Beat next,bool faceMotion=true,float hop=0)
    {
        float t=U(duration);
        var previous=heroFoot;
        heroFoot=a.Lerp(b,t);
        heroLift=hop*Mathf.Sin(t*Mathf.Pi);
        if(t<1 && faceMotion){moving=true;Face(b-a);stride+=previous.DistanceTo(heroFoot);}
        if(t>=1){heroFoot=b;Enter(next);}
    }
    void Face(Vector2 delta)
    {
        heroFlip=delta.X<0;
        if(Math.Abs(delta.X)>Math.Abs(delta.Y)*1.5f)direction=2;
        else if(Math.Abs(delta.X)<Math.Abs(delta.Y)*.35f){direction=delta.Y<0?3:0;heroFlip=false;}
        else direction=delta.Y<0?4:1;
    }
    void Tick(float dt)
    {
        if(handoff)return;
        elapsed+=dt;atmosphereTime+=dt;
        if(InDialogue)
        {
            dialogueTime+=dt;
            // Presentation mode only, outside the normal scenario: keep each line readable.
            if(auto && dialogueTime>=line.Length/(float)NativeUi.CinematicCharacterRate+2.35f){said=true;Advance();}
            return;
        }
        if(afterCombat){TickReturn(dt);return;}
        switch(beat)
        {
            case Beat.FadeIn:veil.Color=new Color(0,0,0,1-Smooth(U(2.6f)));if(U(2.6f)>=1)Enter(Beat.OpeningPause);break;
            case Beat.OpeningPause:Face(new Vector2(-1,-.2f));if(elapsed>=1.15f)Enter(Beat.Walk1);break;
            case Beat.Walk1:Step(heroStart,firstStop,2.7f,Beat.Look1);break;
            case Beat.Look1:
                if(elapsed<.8f){direction=0;heroFlip=false;}
                else if(elapsed<1.6f){direction=2;heroFlip=true;}
                else{direction=3;heroFlip=false;}
                if(elapsed>=2.4f)Enter(Beat.Walk2);break;
            case Beat.Walk2:Step(firstStop,secondStop,2.2f,Beat.LookWest);break;
            case Beat.LookWest:Face(elapsed<.7f?new Vector2(-1,-.4f):new Vector2(0,-1));if(elapsed>=1.6f)Enter(Beat.FirstLine);break;
            case Beat.Walk3:Step(secondStop,centerStop,3.0f,Beat.LookCenter);break;
            case Beat.LookCenter:Face(elapsed<.6f?new Vector2(0,1):new Vector2(1,-.2f));if(elapsed>=1.3f)Enter(Beat.Walk4);break;
            case Beat.Walk4:Step(centerStop,eastStop,4.0f,Beat.LookEast);break;
            case Beat.LookEast:Face(elapsed<1?new Vector2(1,0):new Vector2(-1,-.5f));if(elapsed>=2.1f)Enter(Beat.Walk5);break;
            case Beat.Walk5:Step(eastStop,memoryStop,1.7f,Beat.MemoryLine);break;
            case Beat.Walk6:Step(memoryStop,searchStop,1.65f,Beat.Zoom);break;
            case Beat.Zoom:
                zoom=Mathf.Lerp(1,1.48f,Smooth(U(1.9f)));cameraFocus=(mapSize/2).Lerp(new Vector2(865,478),Smooth(U(1.9f)));
                if(U(1.9f)>=1)Enter(Beat.RevealHerb);break;
            case Beat.RevealHerb:Face(herbStand-heroFoot);if(elapsed>=.85f)Enter(Beat.Notice);break;
            case Beat.Notice:Face(herbStand-heroFoot);if(elapsed>=1.3f)Enter(Beat.ApproachHerb);break;
            case Beat.ApproachHerb:Step(searchStop,herbStand,1.15f,Beat.InspectHerb);break;
            case Beat.InspectHerb:direction=3;heroFlip=false;if(elapsed>=.9f)Enter(Beat.Pick);break;
            case Beat.Pick:
                direction=3;heroFlip=false;heroLift=-13*Mathf.Sin(U(1.75f)*Mathf.Pi);
                if(elapsed>=.96f && !collected)
                {
                    collected=true;pickedHerb=ClearingEncounter.CreateHerb();ShowCutHerb();ExplorationSoundscape.Cue(this,"foliage",herbStand,-18);NativePickupSound.ScriptedPickup(this); // Cinematic pickup: no acquisition toast, including after the duel.
                }
                if(U(1.75f)>=1)Enter(Beat.InspectPicked);break;
            case Beat.InspectPicked:direction=0;heroFlip=false;if(elapsed>=.95f)Enter(Beat.PickLine);break;
            case Beat.Listening:Face(elapsed<.7f?new Vector2(0,-1):new Vector2(-1,-.25f));if(elapsed>=1.4f)Enter(Beat.WolfEnter);break;
            case Beat.WolfEnter:
                float u=U(2.05f);
                // Ease into the stop. Phase is tied to ground distance, independent of frame rate.
                float progress=u<.8f?u/.9f:1-Mathf.Pow(1-u,2)/.36f;
                wolfFoot=wolfStart.Lerp(wolfStop,progress);
                walkIndex=(int)(wolfStart.DistanceTo(wolfFoot)/WolfStride*WalkFrames)%WalkFrames;
                if(u>=1){walkIndex=-1;wolfFoot=wolfStop;Face(wolfFoot-heroFoot);Enter(Beat.Recoil);}break;
            case Beat.Recoil:Step(herbStand,recoilStop,.66f,Beat.StandOff,false,25);break;
            case Beat.StandOff:Face(wolfFoot-heroFoot);if(elapsed>=1.3f)Enter(Beat.Growl);break;
            case Beat.Hesitate:if(elapsed>=.9f)Enter(Beat.ApproachWolf);break;
            case Beat.ApproachWolf:Step(recoilStop,cautiousStop,1.2f,Beat.InspectWolf);break;
            case Beat.InspectWolf:if(elapsed>=1.1f)Enter(Beat.WoundedLine);break;
            case Beat.FinalHesitation:if(elapsed>=1.25f)Enter(Beat.FinalStep);break;
            case Beat.FinalStep:Step(cautiousStop,finalStop,1.05f,Beat.Crouch);break;
            case Beat.Crouch:if(elapsed>=.95f)Enter(Beat.Lunge);break;
            case Beat.Lunge:
                wolfFoot=wolfStop.Lerp(finalStop-new Vector2(27,0),1-Mathf.Pow(1-U(.42f),1.35f));
                wolfLift=38*Mathf.Sin(U(.42f)*Mathf.Pi);
                if(U(.42f)>=1)Enter(Beat.FadeOut);break;
            case Beat.FadeOut:
                veil.Color=new Color(0,0,0,Smooth(U(.7f)));
                if(U(.7f)>=1)Enter(Beat.Handoff);break;
        }
    }
    void FrameShot(float delta)
    {
        if(afterCombat){FrameReturn(delta);return;}
        float close = Mathf.Clamp((zoom - 1) / .48f, 0, 1);
        // Keep the search in a wide shot. The extra margin is just enough to pan without
        // ever showing the edge of the painting. Pull the gaze left before the wolf enters.
        Vector2 wide = (heroFoot - mapSize / 2) * new Vector2(.105f, .061f);
        Vector2 detail = beat switch
        {
            Beat.Listening => new(-96, -32),
            Beat.WolfEnter => (wolfFoot + heroFoot) * .5f - cameraFocus,
            >= Beat.Recoil => (wolfStop + heroFoot) * .5f - cameraFocus,
            _ => new(18, -9)
        };
        var target = wide.Lerp(detail, close);
        if (reducedMotion) track = Vector2.Zero;
        else track = track.Lerp(target, 1 - Mathf.Exp(-delta * 3.4f));

        float scale = zoom + (reducedMotion || wideShot ? 0 : .075f * (1 - close));
        world.Scale = Vector2.One * scale;
        world.Position = (mapSize / 2 - (cameraFocus + track * (wideShot ? close : 1)) * scale)
            .Clamp(mapSize * (1 - scale), Vector2.Zero);

        ApplyDecorTravel();
    }

    void ApplyDecorTravel()
    {
        // Project optical travel onto the individual planes. Anchored props never move.
        var travel = track * new Vector2(9, 6);
        foreach (var (sprite, origin, drift, trunk) in movingDecor)
        {
            // Limit foreground travel so the cut ends of the branches always remain outside.
            var shift = (travel * drift).Clamp(new Vector2(-110,-46), new Vector2(110,46));
            // Preserve the approved cinematic camera parallax. Once the
            // walkable ground is live, rigid tree roots must stay registered
            // against their collision plane; the independent canopy still moves.
            if(trunk&&afterCombat){sprite.Position=origin;continue;}
            if (trunk)
                shift = new Vector2(Mathf.Clamp(shift.X, -56, 38), 0);
            sprite.Position = origin - shift;
        }
    }

    void Layout(float delta=0)
    {
        FrameShot(delta);LayoutFreeVeil();
        float close=Mathf.Clamp((zoom-1)/.48f,0,1);
        // Pivot at ground level, once, before the animal steps out.
        float sway = !reducedMotion && beat==Beat.Listening
            ? .10f*Mathf.Sin(elapsed*15)*Mathf.Sin(U(1.4f)*Mathf.Pi) : 0;
        if(!reducedMotion)sway+=Veilles.Breeze(fernOrigin.X,atmosphereTime)*.025f;
        fern.Rotation=sway;
        fern.Position=fernOrigin+fernPivot-fernPivot.Rotated(sway);
        int heroFrame=ExplorationCharsets.Frame(stride,moving);
        float size=mapSize.X*.09f;
        float perspective=Mathf.Lerp(.8f+.3f*Mathf.Clamp((heroFoot.Y-300)/555,0,1),1,close);
        float clock=reducedMotion?0:atmosphereTime;
        size*=Mathf.Lerp(1,perspective,.45f);
        ExplorationCharsets.Place(hero,heroFoot,size,direction,heroFrame,heroFlip,heroLift);
        characterLight.Apply(hero,heroFoot/mapSize,.22f);
        characterLight.Apply(wolf,wolfFoot/mapSize,.3f*Mathf.Max(0,1-wolfFoot.DistanceTo(heroFoot)/130));
        hero.ZIndex=(int)heroFoot.Y+1;
        quickClearingArts?.Layout(heroFoot,hero,delta,applyLight:(sprite,at)=>characterLight.Apply(sprite,at/mapSize,.22f));
        wolf.Texture=beat switch
        {
            Beat.WolfEnter => wolfSteps[walkIndex],
            Beat.Growl => dialogueTime<.14f?wolfRest:wolfGrowl,
            Beat.Crouch => elapsed<.22f?wolfGrowl:wolfCrouch,
            Beat.Lunge or Beat.FadeOut or Beat.Handoff => wolfLunge,
            _ => wolfRest
        };
        wolf.Visible=wolfVisible;
        wolf.Scale=Vector2.One*(.5f*ExpressiveBattlePoses.WolfScale);
        var ws=wolf.Texture.GetSize()*wolf.Scale;
        // The walk atlas is padded. Its paw baseline is row 140 (at 2x).
        float baseline=beat==Beat.WolfEnter?140*wolf.Scale.Y:ws.Y;
        float lean=!reducedMotion&&beat==Beat.Crouch?6*Mathf.Sin(U(.95f)*Mathf.Pi):0;
        wolf.Position=wolfFoot-new Vector2(ws.X*.5f+lean,baseline+wolfLift);
        wolf.ZIndex=(int)wolfFoot.Y+2;

        contacts[0]=new(heroFoot,42,heroLift);
        contacts[1]=new(wolfFoot-new Vector2(6,0),wolfVisible?77*ExpressiveBattlePoses.WolfScale:0,wolfLift);
        var hand=heroFoot+ExplorationCharsets.PorteurLantern(direction,heroFrame,hero.Scale.X,heroFlip)-new Vector2(0,heroLift);
        var lamp=new MapAtmosphere.Lamp(hand,new Vector2(hand.X,heroFoot.Y),hero.ZIndex+1,new Color(1,.55f,.15f,.27f));
        MapAtmosphere.Pool? flower=beat is Beat.RevealHerb or Beat.Notice or Beat.ApproachHerb
            ? new(new(890,356),new(96,60),-.27f,new Color(1,.76f,.38f,.19f)) : null;
        atmosphere.Update(delta,contacts,lamp,flower,!afterCombat&&beat>=Beat.StandOff?.5f:1);
        // Keep the wolf confrontation clear. On revisits the harmless wildlife
        // is visible; the opening gets a little life only before the search closes in.
        bool tranquil=(afterCombat&&beat==Beat.FreeWalk&&freeNotebook?.IsOpen!=true&&freePause?.Visible!=true)||
            (!afterCombat&&beat>=Beat.OpeningPause&&beat<Beat.Zoom&&speaker==""&&!wolfVisible);
        clearingLife.Update(delta,heroFoot,tranquil);
        hud.LayoutMarker();hud.QueueRedraw();
    }
    public override void _Process(double delta)
    {
        if(hero is null||smoke)return;
        float dt=(float)Math.Min(delta,.05);
        Tick(dt);Layout(dt);
    }
    static void VerifyWolfArtwork()
    {
        using var image=Tex("loup-walk").GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);
        if(image.GetSize()!=new Vector2I(1280,320))throw new Exception("Atlas du loup invalide.");
        var pixels=image.GetData();var drawings=new HashSet<string>();int low=160,high=0;
        for(int i=0;i<WalkFrames;i++)
        {
            int x=i%4*320,y=i/4*160;
            var b=ExplorationCharsets.Coverage(pixels,1280,x,y,320,160);
            if(b.Opaque<100||b.Top<2||b.Left<2||b.Right>318||Math.Abs(b.Bottom-140)>2)throw new Exception($"Pas du loup tronqué : {i} {b}.");
            int h=b.Bottom-b.Top;low=Math.Min(low,h);high=Math.Max(high,h);
            drawings.Add(ExplorationCharsets.CellHash(pixels,1280,x,y,320,160));
        }
        if(drawings.Count!=WalkFrames||high-low>3)throw new Exception("Pas du loup insuffisamment animés ou instables.");
        foreach(var name in new[]{"loup-stand","loup-growl","loup-crouch","loup-lunge"})
        {
            using var pose=Tex(name).GetImage();if(pose.IsCompressed())pose.Decompress();pose.Convert(Image.Format.Rgba8);
            var b=ExplorationCharsets.Coverage(pose.GetData(),pose.GetWidth(),0,0,pose.GetWidth(),pose.GetHeight());
            if(b.Opaque<100||b.Left<1||b.Right>=pose.GetWidth()||b.Bottom!=pose.GetHeight())throw new Exception("Appui pose du loup : "+name);
        }
        GD.Print("WOLF_EXPRESSIVE_INTRO_OK : 8 dessins distincts, appui stable, poses non tronquées.");
    }
    void Verify()
    {
        clearingLife.Verify(AmbientLife.Room.Clearing);
        if(reducedMotion?livingPlants!=0:livingPlants==0||livingPlants>12)
            throw new InvalidOperationException("Couche de végétation de la clairière invalide.");
        GD.Print("AMBIENT_FOLIAGE_OK Clearing : "+livingPlants+" frondes et herbes peintes.");
        PrologueVisualChecks.VerifyLive(this,"clearing",hero,world);
        ExplorationCharsets.Verify();
        VerifyWolfArtwork();
        int count=0;CombatRequested+=()=>count++;
        if(world.GetNode<Node2D>("medicinales").GetChildCount()!=1)
            throw new Exception("La clairière ne doit contenir qu’une seule herbe médicinale, celle qui sera récoltée.");
        if(herb.Visible||wolf.Visible)throw new Exception("Le loup et l'herbe doivent commencer cachés.");
        var steps=new HashSet<int>();
        bool warningSeen=false, crouchSeen=false;
        var branch=world.GetNode<Sprite2D>("voute/chene-gauche-4");
        var westTree=world.GetNode<Sprite2D>("grands-arbres/arbre-ouest");
        var eastTree=world.GetNode<Sprite2D>("grands-arbres/arbre-est");
        var shrub=world.GetNode<Sprite2D>("lisiere/buisson-ombre-2");
        float treeA=0,treeB=0;
        float westBranch=0, westShrub=0, westCamera=0, atHerb=0;
        int dialogueCount=0;bool remembered=false;
        // Existing notices must not be consumed, and the scripted herb must
        // not create a new receipt that would leak into the next gameplay scene.
        var previousQueue=NativeProfile.QuestNotices;
        var cinematicQueue=new QuestNoticeQueue();cinematicQueue.Inform("Avant la cinématique");cinematicQueue.Tick(0,true);
        cinematicQueue.Inform("En attente");var previousVisible=cinematicQueue.VisibleNotices.ToArray();
        NativeProfile.QuestNotices=cinematicQueue;
        for(int i=0;i<2000&&!handoff;i++)
        {
            Tick(.05f);Layout(.05f);
            if(cinematicQueue.PendingCount!=1||!cinematicQueue.VisibleNotices.SequenceEqual(previousVisible))
                throw new Exception("Une notification a été créée ou consommée pendant la cinématique.");
            if(beat<Beat.RevealHerb&&herb.Visible||beat>=Beat.RevealHerb&&!herb.Visible||
                collected&&herb.Texture!=cutStalks||!collected&&herb.Texture!=herbIcon)
                throw new Exception("La plante unique doit apparaître, puis être remplacée par ses tiges coupées lors du ramassage.");
            var edge = world.Position + mapSize * world.Scale;
            if (world.Position.X > .01f || world.Position.Y > .01f ||
                edge.X < mapSize.X - .01f || edge.Y < mapSize.Y - .01f)
                throw new Exception("Le cadre dépasse la peinture.");
            if (reducedMotion && track != Vector2.Zero) throw new Exception("Suivi actif en mouvement réduit.");
            if (beat==Beat.FirstLine)
            {
                treeA=westTree.Position.X;
                treeB=eastTree.Position.X;
                westBranch=branch.Position.X;
                westShrub=shrub.Position.X;
                westCamera=world.Position.X;
            }
            if (beat==Beat.LookEast && elapsed>2)
            {
                var travelA=treeA-westTree.Position.X;
                var travelB=treeB-eastTree.Position.X;
                if (reducedMotion ? travelA!=0 || travelB!=0 : travelA<60 || travelB<35 || travelB>=travelA)
                    throw new Exception("Les deux arbres ne se détachent pas du fond.");
                float branchTravel=westBranch-branch.Position.X;
                float shrubTravel=westShrub-shrub.Position.X;
                float cameraTravel=westCamera-world.Position.X;
                if (reducedMotion
                    ? branchTravel!=0 || shrubTravel!=0 || cameraTravel!=0
                    : branchTravel<130 || shrubTravel>=0 || (wideShot ? cameraTravel!=0 : cameraTravel<70))
                    throw new Exception("Parallaxe du plan large incohérente.");
                GD.Print($"CLEARING_DEPTH: trees={travelA:F1}/{travelB:F1}, camera={cameraTravel:F1}, branch={branchTravel:F1}, background={shrubTravel:F1}");
            }
            if (beat==Beat.PickLine) atHerb=branch.Position.X;
            if (beat==Beat.Listening && elapsed>1.3f && !reducedMotion && branch.Position.X-atHerb<80)
                throw new Exception("Premier plan figé pendant l’écoute.");
            if(beat==Beat.WolfEnter)
            {
                steps.Add(walkIndex);
                if(wolf.Texture!=wolfSteps[walkIndex] || !Mathf.IsEqualApprox(wolf.Position.Y+140*wolf.Scale.Y,wolfFoot.Y))
                    throw new Exception("Appui du loup décalé.");
            }
            if(beat==Beat.StandOff && wolf.Texture!=wolfRest)throw new Exception("Pose blessée manquante.");
            if(beat==Beat.Crouch)
            {
                if(wolf.Texture==wolfGrowl && !crouchSeen)warningSeen=true;
                else if(wolf.Texture==wolfCrouch && warningSeen)crouchSeen=true;
                else throw new Exception("Ordre des poses avant le bond incorrect.");
                if(!Mathf.IsEqualApprox(wolf.Position.Y+wolf.Texture.GetHeight()*wolf.Scale.Y,wolfFoot.Y))
                    throw new Exception("Appui perdu pendant le repli.");
            }
            if(beat==Beat.Lunge && wolf.Texture!=wolfLunge)throw new Exception("Bond manquant.");
            if(InDialogue)
            {
                var old=beat;
                if(old==Beat.MemoryLine){remembered=line=="Je crois me souvenir que c’était par ici." && !herb.Visible && zoom==1;}
                Advance();if(beat!=old)throw new Exception("Le premier appui doit révéler le texte.");
                Advance();dialogueCount++;
            }
        }
        if(!warningSeen||!crouchSeen)throw new Exception("Menace ou repli manquant avant le bond.");
        if(steps.Count!=WalkFrames)throw new Exception($"Marche incomplète : {steps.Count} poses.");
        if(!handoff||count!=1||!collected||pickedHerb is not {Quantity:1,EffectAmount:Leds.GameEngine.Domain.Runs.CampaignConsumableBalance.MedicalHerb}||dialogueCount!=5||!remembered||!wolfVisible||observed.Count!=(int)Beat.Handoff+1)
            throw new Exception($"Séquence incomplète : {string.Join(",",observed)}; dialogues {dialogueCount}, combat {count}");
        if(heroFoot!=finalStop||wolfFoot.DistanceTo(finalStop)>30||zoom!=1.48f)
            throw new Exception("Position finale ou caméra incohérente.");
        Tick(1); if(count!=1)throw new Exception("Combat redemandé.");
        NativeProfile.QuestNotices=previousQueue;
        GD.Print("CINEMATIC_NO_NOTICES_OK : herbe transférée au duel, aucune notification ni temps de lecture consommé.");
        GD.Print("CLEARING_INTRO_SMOKE_OK : 17 couches, 8 poses, 5 dialogues à double validation, cueillette, loup, signal combat unique");
    }
    private sealed partial class IntroHud(ClearingIntro scene):Control
    {
        readonly Label reaction=QuestUi.CreateMarker("!","ClearingReactionMarker");
        public override void _Ready()=>AddChild(reaction);
        internal void LayoutMarker()=>QuestUi.PlaceMarker(reaction,scene.world.GetGlobalTransformWithCanvas(),
            scene.heroFoot+new Vector2(30,-112),scene.GetViewportRect().Size,scene.beat==Beat.Notice,offset:0);
        public override void _Draw()
        {
            if(scene.afterCombat&&scene.beat==Beat.FreeWalk)scene.DrawFreeHud(this);
            if(!scene.InDialogue)return;
            Texture2D? portrait=scene.beat==Beat.MovementLesson?null:scene.speaker=="Loup"?scene.wolfPortrait:scene.heroPortrait;
            NativeUi.DrawConversation(this,scene.speaker,
                scene.line[..scene.VisibleCharacters],scene.VisibleCharacters<scene.line.Length?"Entrée / clic : afficher":"Entrée / clic : continuer",portrait);
        }
    }
}
