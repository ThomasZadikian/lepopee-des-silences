using Godot;

// Played by the live exploration scene. The staging coordinates are local to
// the authored arrival plate, not a second map or a prerecorded cinematic.
public partial class NoOoluth
{
    enum OpeningPhase
    {
        None, FadeIn, WalkInto, Intro, Split, AnalyseSky, ReturnCamera,
        VeilApproach, VeilPush, VeilRetry, VeilPushAgain, VeilDialogue,
        WalkEdge, Tremor, Panorama, Gather, AstralDialogue, Migraine,
        Scatter, EyeApproach, EyeCarry, EyeDepart, RescueLine, Chase, Stop,
        ResolveDialogue, Tutorial, FadeOut
    }
    OpeningPhase opening;
    bool OpeningActive=>opening!=OpeningPhase.None;
    bool OpeningTutorial=>opening==OpeningPhase.Tutorial;
    bool OpeningFilm=>OS.GetCmdlineUserArgs().Contains("--noooluth-opening-film");
    static readonly string[] OpeningKeys=["porteur","mane","thomas","mina"];
    Sprite2D[] openingActors=[];
    readonly NoOoluthTerrain.Pose[] openingFeet=new NoOoluthTerrain.Pose[4];
    readonly Queue<NoOoluthTerrain.Pose>[] openingPaths=Enumerable.Range(0,4).Select(_=>new Queue<NoOoluthTerrain.Pose>()).ToArray();
    readonly int[] openingRows=new int[4];
    readonly float[] openingStride=new float[4];
    readonly bool[] openingFlip=new bool[4],openingMoving=new bool[4];
    readonly Texture2D[] openingPortraits=new Texture2D[4];
    Sprite2D openingEye=null!,openingBear=null!;
    Node2D openingSealFx=null!,openingAirFx=null!;
    NativeConversationOverlay openingDialog=null!;
    TextureRect openingVista=null!;
    NoOoluthHorizon openingHorizon=null!;
    ColorRect openingBlack=null!;
    Texture2D openingBrush=null!;
    readonly BattleArtSeal openingSeal=new();
    Vector2 openingOrigin,openingFocus,eyeAt;
    float openingZoom=CameraScale,openingTime,openingLetter,eyeOpacity,hizumiLift;
    int openingLine,openingPage;
    string[] openingPages=[];
    OpeningPhase afterDialogue;
    (int Actor,string Text)[] openingLines=[];
    bool eyeAbducted,openingCue,openingSampleMode;
    string OpeningObjective=>"Trouver un abri";

    // Original authorial intent and the established voices: Satyr knows the
    // theory but not this world; Hizumi, who has met the Eye, fears its return.
    static readonly (int Actor,string Text)[] ArrivalLines=[
        (0,"Une forêt… jusqu’à l’horizon. Comment un tel endroit peut-il exister sous un temple ?"),
        (3,"Et ce ciel… Il paraît tellement loin. On est vraiment encore sous terre ?"),
        (2,"Il y a trois soleils. Je vais essayer de comprendre ce que nous voyons."),
        (1,"Attendez. Je voudrais m’assurer que nous pouvons toujours rejoindre le temple.")
    ];
    static readonly (int Actor,string Text)[] ReturnLines=[
        (1,"Non… Même ici, je ne peux pas rebrousser chemin."),
        (1,"Il y a ce même voile que devant les rochers. Je m’en approche, et pourtant je ne parviens jamais à atteindre l’entrée."),
        (0,"Hizumi ! Revenez près de nous.")
    ];
    static readonly (int Actor,string Text)[] AstralLines=[
        (3,"Grand frère… Tu as vu la taille de cette chose ?"),
        (2,"Oui, Mina. Je l’ai vue. Et je ne saurais même pas te dire à quelle distance elle se trouve."),
        (0,"Le ciel, cette forêt… et maintenant ça. Je commence à avoir peur de ce que nous avons découvert."),
        (2,"Moi aussi. Trois astres qui s’attirent mutuellement constituent ce qu’on appelle un système à trois corps."),
        (2,"Leurs trajectoires peuvent devenir extrêmement sensibles au moindre changement. Une faible erreur dans nos observations suffirait à rendre une prévision à long terme fausse."),
        (2,"Je ne connais pas leurs trajectoires, ni ce qui maintient cet endroit. Si plusieurs soleils se rapprochaient ou s’éloignaient, le climat pourrait changer radicalement. Nous ne savons pas à quel rythme."),
        (1,"Je préférerais ne pas rester à découvert…"),
        (3,"Hizumi ?")
    ];
    static readonly (int Actor,string Text)[] ResolveLines=[
        (0,"Mina ! Lâche-moi ! Il faut la rejoindre !"),
        (3,"Et où cours-tu ? Tu ne sais même pas où cette chose l’emmène !"),
        (2,"Écoute-la. Si cet œil avait voulu nous tuer, nous serions probablement déjà en train de nous défendre. Nous ne savons pas ce qu’il veut."),
        (0,"Cela ne veut pas dire que nous pouvons l’abandonner."),
        (3,"Personne n’a parlé de l’abandonner. Mais si nous disparaissons aussi, qui ira la chercher ?"),
        (2,"Nous devons d’abord trouver un abri. Je ne sais rien des mouvements de ces soleils et je ne veux pas que nous soyons encore ici s’ils deviennent dangereux."),
        (2,"J’ai conservé un parchemin d’explorateur, au cas où. Consignons les lieux que nous traversons et ce que nous découvrons. Nous aurons besoin de nous repérer."),
        (0,"D’accord… Trouvons un abri. Mais nous reviendrons chercher Hizumi.")
    ];
    static readonly (int Actor,string Text)[] MapLesson=[
        (-1,"La mini-carte, en haut de l’écran, vous permet de vous repérer. Elle change de côté si elle masque votre personnage. Vous pouvez consulter la carte complète en cliquant sur la mini-carte, via le menu d’exploration ou le raccourci indiqué dans le carnet."),
        (-1,"Votre carte se dessine automatiquement à mesure que vous explorez. Les lieux et les événements importants que vous découvrez y seront consignés.")
    ];

    Vector2 OpeningWorld(float x,float y)=>openingOrigin+new Vector2(x,y);
    Vector2 Entry(int i)=>i switch{0=>OpeningWorld(562.8f,1262.8f),1=>OpeningWorld(475,1275),2=>OpeningWorld(555,1340),_=>OpeningWorld(650,1303)};
    Vector2[] StartFormation()=>[OpeningWorld(1050,760),OpeningWorld(985,800),OpeningWorld(1110,730),OpeningWorld(1115,820)];
    Vector2[] EdgeFormation()=>[OpeningWorld(2340,710),OpeningWorld(2270,750),OpeningWorld(2436,719.6f),OpeningWorld(2290,660)];
    Vector2[] CircleFormation()=>[OpeningWorld(2300,715),OpeningWorld(2245,790),OpeningWorld(2380,765),OpeningWorld(2240,660)];
    Vector2[] ScatterFormation()=>[OpeningWorld(2185,730),OpeningWorld(2245,790),OpeningWorld(2350,800),OpeningWorld(2140,650)];
    Vector2[] FinalFormation()=>[OpeningWorld(2350,730),openingFeet[1].Foot,OpeningWorld(2300,795),OpeningWorld(2240,690)];

    bool TryBeginOpeningAtArrival()
    {
        if(!connected||OpeningActive||NativeProfile.NoOoluth.OpeningComplete||Height!=NoOoluthTerrain.Ground||
            Foot.DistanceTo(terrain.Arrival)>90)return false;
        // New campaign arrivals start calm. An older debug-climate save may
        // return to the entrance; do not change its climate until an appui
        // common to both states is reached.
        if(currentClimate!=NoOoluthWeather.Climate.Calm&&!ApplyClimate(NoOoluthWeather.Climate.Calm))return false;
        BeginOpening();return true;
    }

    void BeginOpening()
    {
        if(OpeningActive||NativeProfile.NoOoluth.OpeningComplete)return;
        if(currentClimate!=NoOoluthWeather.Climate.Calm)throw new InvalidOperationException("L’ouverture de No’Ooluth exige l’accalmie.");
        openingOrigin=terrain.PlayableSectors.Single(s=>s.Id=="canopy").Origin;
        openingActors=[hero,..OpeningKeys.Skip(1).Select(key=>{
            var sprite=new Sprite2D{Name="Arrivee_"+key,Centered=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);scenery.AddActor(sprite);return sprite;
        })];
        for(int i=0;i<4;i++)
        {
            openingPortraits[i]=GD.Load<Texture2D>("res://assets/"+OpeningKeys[i]+"-neutral.webp");
            if(!terrain.Can(Entry(i)))throw new InvalidDataException("Appui d’arrivée impraticable "+OpeningKeys[i]);
            openingFeet[i]=new(Entry(i),NoOoluthTerrain.Ground);OpeningFace(i,new(1,-.2f));
        }
        openingEye=new Sprite2D{Name="OeilDuVisionnaire",Centered=false,Visible=false,
            Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>("res://assets/hall-pixel/dream-eye.webp"),Region=BattleCharsets.Cell(0),FilterClip=true},
            TextureFilter=CanvasItem.TextureFilterEnum.Nearest,ZIndex=2600};
        openingBear=new Sprite2D{Name="PelucheTelekinesie",Centered=false,Visible=false,
            Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>("res://assets/combat-fx/png/bear.png"),Region=new Rect2(0,240,240,240),FilterClip=true},
            TextureFilter=CanvasItem.TextureFilterEnum.Nearest,ZIndex=2400};
        world.AddChild(openingEye);world.AddChild(openingBear);
        openingSealFx=new Node2D{Name="SceauxArrivee",ZIndex=-3190,
            Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        openingAirFx=new Node2D{Name="Retentissement",ZIndex=2700,
            Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        world.AddChild(openingSealFx);world.AddChild(openingAirFx);
        openingSeal.Load(path=>GD.Load<Texture2D>("res://assets/"+path));
        openingSealFx.Draw+=DrawOpeningSeal;openingAirFx.Draw+=DrawOpeningEffects;
        using(var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8))
        {
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {var q=new Vector2((x-31.5f)/32,(y-31.5f)/32);img.SetPixel(x,y,new(1,1,1,Mathf.Pow(Mathf.Max(0,1-q.LengthSquared()),2.8f)));}
            openingBrush=ImageTexture.CreateFromImage(img);
        }
        var layer=new CanvasLayer{Name="PresentationNoOoluth",Layer=22};AddChild(layer);
        openingVista=new TextureRect{Name="HorizonTroisSoleils",Texture=GD.Load<Texture2D>(NoOoluthHorizon.Vista),
            MouseFilter=Control.MouseFilterEnum.Ignore,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,Visible=false};layer.AddChild(openingVista);
        openingHorizon=new();openingHorizon.Mount(openingVista);
        openingBlack=new ColorRect{Color=Colors.Black,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(openingBlack);
        openingBlack.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        openingDialog=new NativeConversationOverlay(GetViewportRect().Size);layer.AddChild(openingDialog);openingDialog.Hide();
        openingDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceOpeningText();openingDialog.AcceptEvent();}};
        cartography.LockInteraction(true);cartography.HideForCinematic(true);
        StopMovement();arts.CancelContext();if(veil.Active)veil.Toggle();
        pose=openingFeet[0];focus=openingFocus=pose.Foot;zoom=openingZoom=CameraScale;SetOpening(OpeningPhase.FadeIn);
    }
    void SetOpening(OpeningPhase next)
    {
        opening=next;openingTime=0;openingCue=false;
        if(next==OpeningPhase.Tremor)ExplorationSoundscape.Cue(this,"rumble",null,-8);
        if(next is OpeningPhase.AnalyseSky or OpeningPhase.EyeCarry or OpeningPhase.Stop)
            ExplorationSoundscape.Cue(this,"rune",null,-15);
    }
    void OpeningFace(int actor,Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        openingRows[actor]=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];openingFlip[actor]=motion.X<0;
    }
    void OpeningLook(Vector2 at)
    {for(int i=0;i<4;i++)if(openingActors[i].Visible)OpeningFace(i,at-openingFeet[i].Foot);}
    void OpeningRoute(int actor,Vector2 destination)
    {
        openingPaths[actor].Clear();openingMoving[actor]=false;
        if(openingFeet[actor].Foot.DistanceTo(destination)<1)return;
        if(!terrain.Can(destination))throw new InvalidDataException("Destination d’ouverture impraticable "+actor+" "+destination);
        var route=terrain.Path(openingFeet[actor],destination);
        if(route.Length==0)throw new InvalidOperationException("Trajet d’ouverture indisponible "+actor+" "+destination);
        foreach(var p in route)openingPaths[actor].Enqueue(p);
    }
    void OpeningRouteAll(Vector2[] positions)
    {for(int i=0;i<4;i++)if(openingActors[i].Visible)OpeningRoute(i,positions[i]);}
    bool OpeningMove(float dt,float speed)
    {
        for(int i=0;i<4;i++)
        {
            var old=openingFeet[i].Foot;float remaining=speed*dt;
            while(remaining>0&&openingPaths[i].TryPeek(out var node))
            {
                var distance=openingFeet[i].Foot.DistanceTo(node.Foot);
                if(distance<.001f){openingPaths[i].Dequeue();continue;}
                var at=openingFeet[i].Foot.MoveToward(node.Foot,remaining);
                if(!terrain.Segment(openingFeet[i],at,out var next,1.3f))
                    throw new InvalidOperationException("Appui de cinématique invalide "+OpeningKeys[i]+" "+at);
                openingFeet[i]=next;remaining-=Math.Min(distance,remaining);
                if(next.Foot.DistanceTo(node.Foot)<.01f)openingPaths[i].Dequeue();
            }
            Vector2 motion=openingFeet[i].Foot-old;openingStride[i]+=motion.Length();openingMoving[i]=motion.LengthSquared()>.005f;OpeningFace(i,motion);
        }
        pose=openingFeet[0];return openingPaths.All(q=>q.Count==0);
    }
    string OpeningName(int actor)=>actor switch{0=>connected?NativeProfile.DisplayName:"Porteur",1=>"Hizumi Mastore",2=>"Satyr Omoncul",3=>"Mina Omoncul",_=>"Carte et mini-carte"};
    void OpeningSpeak(OpeningPhase phase,(int Actor,string Text)[] lines,OpeningPhase next)
    {
        SetOpening(phase);openingLines=lines;openingLine=0;afterDialogue=next;PresentOpeningLine();
    }
    void PresentOpeningLine()
    {
        var line=openingLines[openingLine];openingPages=NativeUi.Paginate(line.Text).ToArray();
        openingPage=0;openingLetter=0;openingDialog.Show();
        if(line.Actor>=0)for(int i=0;i<4;i++)if(i!=line.Actor&&openingActors[i].Visible)OpeningFace(i,openingFeet[line.Actor].Foot-openingFeet[i].Foot);
        RefreshOpeningText();
    }
    void RefreshOpeningText()
    {
        if(!openingDialog.Visible||openingPages.Length==0)return;
        var line=openingLines[openingLine];string page=openingPages[openingPage];int n=NativeUi.VisibleCharacters(page,openingLetter);
        openingDialog.Present(OpeningName(line.Actor),page[..n],n<page.Length?"Entrée / clic : afficher":"Entrée / clic : continuer",line.Actor<0?null:openingPortraits[line.Actor],false);
    }
    void AdvanceOpeningText()
    {
        if(!OpeningActive||!openingDialog.Visible||openingPages.Length==0)return;
        var page=openingPages[openingPage];
        if(NativeUi.VisibleCharacters(page,openingLetter)<page.Length){openingLetter=999;RefreshOpeningText();return;}
        if(++openingPage<openingPages.Length){openingLetter=0;RefreshOpeningText();return;}
        if(++openingLine<openingLines.Length){PresentOpeningLine();return;}
        openingPages=[];openingDialog.Hide();SetOpening(afterDialogue);
    }
    void OpeningInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))
            AdvanceOpeningText();
        GetViewport().SetInputAsHandled();
    }
    void TickOpening(float dt)
    {
        openingTime+=dt;clock+=dt;
        if(openingDialog.Visible)
        {
            openingLetter+=dt;RefreshOpeningText();
            if(OpeningFilm&&openingPages.Length>0&&openingLetter>openingPages[openingPage].Length/(float)NativeUi.CharacterRate+1.25f)AdvanceOpeningText();
            return;
        }
        switch(opening)
        {
            case OpeningPhase.FadeIn:
                openingBlack.Color=new(0,0,0,1-Mathf.SmoothStep(0,1,openingTime/2.2f));
                if(openingTime>=2.6f){openingBlack.Hide();OpeningRouteAll(StartFormation());SetOpening(OpeningPhase.WalkInto);}break;
            case OpeningPhase.WalkInto:
                openingFocus=openingFeet[0].Foot+new Vector2(130,-55);
                if(OpeningMove(dt,145))OpeningSpeak(OpeningPhase.Intro,ArrivalLines,OpeningPhase.Split);break;
            case OpeningPhase.Split:
                if(!openingCue){openingCue=true;OpeningRoute(2,EdgeFormation()[2]);OpeningRoute(1,OpeningWorld(610,1270));}
                openingFocus=openingFeet[2].Foot;openingZoom=.72f;
                if(OpeningMove(dt,175))SetOpening(OpeningPhase.AnalyseSky);break;
            case OpeningPhase.AnalyseSky:
                openingFocus=openingFeet[2].Foot;OpeningFace(2,new(1,-.7f));
                if(openingTime>=2.35f)SetOpening(OpeningPhase.ReturnCamera);break;
            case OpeningPhase.ReturnCamera:
                openingFocus=openingFeet[1].Foot;openingZoom=CameraScale;
                if(openingTime>=2.3f){OpeningRoute(1,OpeningWorld(455,1225));SetOpening(OpeningPhase.VeilApproach);}break;
            case OpeningPhase.VeilApproach:
                if(OpeningMove(dt,100)){OpeningRoute(1,OpeningWorld(610,1270));SetOpening(OpeningPhase.VeilPush);}break;
            case OpeningPhase.VeilPush:
                if(!openingCue){openingCue=true;ExplorationSoundscape.Cue(this,"rune",null,-13);}
                if(OpeningMove(dt,260)&&openingTime>=1.15f){OpeningRoute(1,OpeningWorld(455,1225));SetOpening(OpeningPhase.VeilRetry);}break;
            case OpeningPhase.VeilRetry:
                if(OpeningMove(dt,95)){OpeningRoute(1,OpeningWorld(635,1270));SetOpening(OpeningPhase.VeilPushAgain);}break;
            case OpeningPhase.VeilPushAgain:
                if(!openingCue){openingCue=true;ExplorationSoundscape.Cue(this,"rune",null,-13);}
                if(OpeningMove(dt,285)&&openingTime>=1.25f)OpeningSpeak(OpeningPhase.VeilDialogue,ReturnLines,OpeningPhase.WalkEdge);break;
            case OpeningPhase.WalkEdge:
                if(!openingCue){openingCue=true;OpeningRouteAll(EdgeFormation());}
                openingFocus=openingFeet[0].Foot.Lerp(openingFeet[1].Foot,.40f);
                if(OpeningMove(dt,205)){OpeningLook(OpeningWorld(2800,500));SetOpening(OpeningPhase.Tremor);}break;
            case OpeningPhase.Tremor:
                openingFocus=OpeningWorld(2430,680)+(reduced?Vector2.Zero:new Vector2(Mathf.Sin(openingTime*30)*11,Mathf.Sin(openingTime*23)*7)*(1-Mathf.Clamp(openingTime/2,0,1)));
                openingZoom=Mathf.Lerp(CameraScale,.55f,Mathf.SmoothStep(0,1,openingTime/2));
                if(openingTime>=2.1f){openingVista.Modulate=Colors.Transparent;openingVista.Show();SetOpening(OpeningPhase.Panorama);}break;
            case OpeningPhase.Panorama:
                float p=Mathf.Clamp(openingTime/7.6f,0,1),scale=reduced?1:Mathf.Lerp(1.13f,1,p);
                openingHorizon.Project(openingVista,GetViewportRect().Size,openingTime,scale,reduced);
                openingVista.Modulate=new Color(1,1,1,Mathf.SmoothStep(0,1,openingTime/1.35f)*(1-Mathf.SmoothStep(6.2f,7.6f,openingTime)));
                if(openingTime>=7.6f){openingVista.Hide();OpeningRouteAll(CircleFormation());SetOpening(OpeningPhase.Gather);}break;
            case OpeningPhase.Gather:
                openingFocus=OpeningWorld(2310,725);openingZoom=CameraScale;
                if(OpeningMove(dt,112))OpeningSpeak(OpeningPhase.AstralDialogue,AstralLines,OpeningPhase.Migraine);break;
            case OpeningPhase.Migraine:
                openingFocus=openingFeet[1].Foot;OpeningLook(openingFeet[1].Foot);
                if(!openingCue&&openingTime>=1.3f){openingCue=true;OpeningSpeak(OpeningPhase.Migraine,[(1,"Ma tête…! Je… je n’arrive plus à…")],OpeningPhase.Scatter);}break;
            case OpeningPhase.Scatter:
                if(!openingCue){openingCue=true;OpeningRouteAll(ScatterFormation());}
                if(OpeningMove(dt,140))
                {
                    eyeAt=OpeningWorld(2805,525);eyeOpacity=0;openingEye.Show();SetOpening(OpeningPhase.EyeApproach);
                }break;
            case OpeningPhase.EyeApproach:
                openingFocus=openingFeet[1].Foot.Lerp(eyeAt,.35f);
                eyeOpacity=Mathf.SmoothStep(0,1,openingTime/.9f);
                eyeAt=eyeAt.MoveToward(openingFeet[1].Foot-new Vector2(0,22),155*dt);OpeningLook(eyeAt);
                if(eyeAt.DistanceTo(openingFeet[1].Foot-new Vector2(0,22))<2&&openingTime>=2.2f)SetOpening(OpeningPhase.EyeCarry);
                break;
            case OpeningPhase.EyeCarry:
                hizumiLift=Mathf.Lerp(0,100,Mathf.SmoothStep(0,1,openingTime/1.5f));
                eyeAt=openingFeet[1].Foot-new Vector2(0,hizumiLift+38);OpeningLook(eyeAt);
                if(openingTime>=2.4f){eyeAbducted=true;SetOpening(OpeningPhase.EyeDepart);}break;
            case OpeningPhase.EyeDepart:
                eyeAt=eyeAt.MoveToward(OpeningWorld(2940,360),245*dt);
                openingFocus=openingFeet[0].Foot.Lerp(eyeAt,.34f);openingZoom=.70f;OpeningLook(eyeAt);
                eyeOpacity=1-Mathf.SmoothStep(2.2f,3.8f,openingTime);
                if(openingTime>=3.8f){openingEye.Hide();openingActors[1].Hide();openingBear.Hide();
                    OpeningSpeak(OpeningPhase.RescueLine,[(0,"Il faut la sauver !")],OpeningPhase.Chase);}break;
            case OpeningPhase.Chase:
                if(!openingCue){openingCue=true;OpeningRoute(0,OpeningWorld(2500,680));OpeningRoute(3,OpeningWorld(2280,690));}
                openingFocus=openingFeet[0].Foot;openingZoom=CameraScale;
                if(OpeningMove(dt,265))SetOpening(OpeningPhase.Stop);break;
            case OpeningPhase.Stop:
                OpeningFace(0,openingFeet[3].Foot-openingFeet[0].Foot);
                if(openingTime>=1.25f&&!openingCue){openingCue=true;OpeningRouteAll(FinalFormation());}
                if(openingCue&&OpeningMove(dt,115)&&openingTime>=2.2f)
                    OpeningSpeak(OpeningPhase.ResolveDialogue,ResolveLines,OpeningPhase.Tutorial);
                break;
            case OpeningPhase.Tutorial:
                if(!openingCue)
                {
                    openingCue=true;UpdateProgress(false);RefreshClimateMap();cartography.HideForCinematic(false);
                    OpeningSpeak(OpeningPhase.Tutorial,MapLesson,OpeningPhase.FadeOut);
                }
                break;
            case OpeningPhase.FadeOut:
                openingBlack.Show();openingBlack.Color=new(0,0,0,Mathf.Sin(Mathf.Clamp(openingTime/1.1f,0,1)*Mathf.Pi)*.96f);
                if(openingTime>=.55f){for(int i=1;i<4;i++)openingActors[i].Hide();}
                if(openingTime>=1.1f)FinishOpening();break;
        }
    }

    void FinishOpening()
    {
        if(!eyeAbducted||!NativeProfile.NoOoluth.FinishOpening())throw new InvalidOperationException("L’enlèvement doit se produire une seule fois.");
        if(connected&&inventory.CompleteTempleDepths(NativeProfile.NoOoluth))
            inventory.AnchorDiscovery(NativePrologueInventory.DepthsStoryQuest,openingFeet[0].Foot);
        pose=openingFeet[0];stride=openingStride[0];row=openingRows[0];flip=openingFlip[0];
        openingDialog.Hide();openingBlack.Hide();openingVista.Hide();openingVista.QueueFree();
        foreach(var actor in openingActors.Skip(1))actor.QueueFree();
        openingEye.QueueFree();openingBear.QueueFree();openingSealFx.QueueFree();openingAirFx.QueueFree();
        opening=OpeningPhase.None;SyncStoryBarriers(terrain);cartography.LockInteraction(false);cartography.HideForCinematic(false);
        StopMovement();UpdateProgress(false);RefreshClimateMap();Checkpoint();Layout(0,0);
        GD.Print("NOOOLUTH_OPENING_COMPLETE : Hizumi absente, objectif Trouver un abri, carte active.");
        if(OpeningFilm)GetTree().Quit();
    }

    void LayoutOpening()
    {
        if(!OpeningActive)return;
        for(int i=0;i<4;i++)
        {
            if(!openingActors[i].Visible)continue;
            Vector2 foot=openingFeet[i].Foot;float lift=0,alpha=1;
            if(i==1&&opening==OpeningPhase.EyeCarry)lift=hizumiLift;
            if(i==1&&opening==OpeningPhase.EyeDepart){foot=eyeAt+new Vector2(0,62);lift=0;alpha=eyeOpacity;}
            ExplorationCharsets.Place(openingActors[i],foot,Cell,openingRows[i],ExplorationCharsets.Frame(openingStride[i],openingMoving[i]),openingFlip[i],lift);
            openingActors[i].ZIndex=i==1&&opening is OpeningPhase.EyeCarry or OpeningPhase.EyeDepart?2599:NoOoluthScenery.ActorDepth(openingFeet[i]);
            var c=scenery.Tint(openingFeet[i].Foot);openingActors[i].Modulate=new Color(c.R,c.G,c.B,alpha);
        }
        if(openingEye.Visible)
        {
            var atlas=(AtlasTexture)openingEye.Texture;atlas.Region=BattleCharsets.Cell((int)(clock*5)%4);
            openingEye.Scale=Vector2.One*.86f;float hover=reduced?0:Mathf.Sin(clock*3.1f)*5;
            openingEye.Position=eyeAt-new Vector2(96,132)*.86f-new Vector2(0,hover);
            openingEye.Modulate=new Color(1,1,1,eyeOpacity);
        }
        openingSealFx.QueueRedraw();openingAirFx.QueueRedraw();
        openingDialog.Size=GetViewportRect().Size;
    }
    void DrawOpeningSeal()
    {
        if(opening==OpeningPhase.AnalyseSky)openingSeal.Draw(openingSealFx,openingFeet[2].Foot,100,BattleArtSeal.Sample(openingTime,1.7f,2.35f,reduced));
        else if(opening is OpeningPhase.EyeCarry or OpeningPhase.Stop)openingSeal.Draw(openingSealFx,openingFeet[3].Foot,100,BattleArtSeal.Sample(openingTime,1.2f,2.4f,reduced));
    }
    void DrawOpeningEffects()
    {
        void Glow(Vector2 pos,Vector2 size,Color color)=>openingAirFx.DrawTextureRect(openingBrush,new Rect2(pos-size/2,size),false,color);
        if(opening is OpeningPhase.VeilPush or OpeningPhase.VeilPushAgain)
        {
            float a=(1-Mathf.SmoothStep(.25f,1.15f,openingTime))*.9f;
            Glow(OpeningWorld(480,1180),new(150,185),new(.58f,.77f,.97f,a*.32f));
            for(int j=0;j<4;j++)openingAirFx.DrawArc(OpeningWorld(475,1190),28+j*10,-1.7f,1.6f,42,new(.75f,.88f,1,a*(.55f-j*.09f)),2,true);
        }
        if(opening is OpeningPhase.Migraine or OpeningPhase.Scatter or OpeningPhase.EyeApproach or OpeningPhase.EyeCarry)
        {
            var center=openingFeet[1].Foot-new Vector2(0,54+hizumiLift);
            float a=.65f+.12f*Mathf.Sin(clock*3.1f);
            Glow(center,new(126,190),new(.64f,.29f,.92f,a*.45f));
            for(int i=0;i<16;i++)
            {
                float t=i*2.39f+(reduced?0:clock*.8f);var pt=center+new Vector2(Mathf.Sin(t)*(22+i%4*7),Mathf.Cos(t*.7f)*(36+i%3*13));
                Glow(pt,new(20+i%3*8,30+i%3*7),new(.78f,.42f,1,.2f+.18f*Mathf.Sin(t*1.6f)*Mathf.Sin(t*1.6f)));
            }
        }
        if(opening==OpeningPhase.EyeCarry||opening==OpeningPhase.EyeDepart&&openingTime<1.6f)
        {
            // Mina's real peluche reaches the Eye's psychic membrane, then
            // recoils. No unstated mana cost or damage is charged for a cutscene.
            float t=opening==OpeningPhase.EyeCarry?Mathf.Clamp((openingTime-.6f)/1.8f,0,1):1-Mathf.Clamp(openingTime/1.6f,0,1);
            var from=openingFeet[3].Foot-new Vector2(0,36);var to=eyeAt-new Vector2(30,40);
            var pt=from.Lerp(to,t)+new Vector2(0,-Mathf.Sin(t*Mathf.Pi)*45);
            openingBear.Visible=t>.04f;openingBear.Scale=Vector2.One*.30f;openingBear.Position=pt-new Vector2(36,60);
            if(t>.70f)
            {
                var barrier=eyeAt-new Vector2(16,54);float alpha=Mathf.SmoothStep(.7f,1,t)*.65f;
                Glow(barrier,new(146,190),new(.52f,.30f,.82f,alpha*.5f));
                openingAirFx.DrawArc(barrier,70,-2.25f,1.5f,56,new(.73f,.52f,1,alpha),3,true);
            }
        }
        else if(openingBear.Visible)openingBear.Hide();
        if(opening==OpeningPhase.Stop)
        {
            float a=(1-Mathf.SmoothStep(.65f,1.9f,openingTime))*.65f;
            Glow(openingFeet[0].Foot-new Vector2(0,42),new(135,135),new(.95f,.65f,.34f,a*.55f));
            for(int i=0;i<3;i++)openingAirFx.DrawArc(openingFeet[0].Foot-new Vector2(0,38),24+i*12,-2.8f,2.4f,38,new(.98f,.77f,.43f,a*.65f),1.7f,true);
        }
    }

    async void CaptureOpeningSamples(string directory)
    {
        try
        {
            openingSampleMode=true;System.IO.Directory.CreateDirectory(directory);
            var markers=new (OpeningPhase Phase,float Time,string Name)[]{
                (OpeningPhase.Intro,0,"01-arrivee"),(OpeningPhase.AnalyseSky,.95f,"02-analyse"),
                (OpeningPhase.VeilPushAgain,.22f,"03-voile"),(OpeningPhase.Panorama,3.8f,"04-horizon"),
                (OpeningPhase.EyeApproach,1.8f,"05-oeil"),(OpeningPhase.EyeCarry,1.9f,"06-enlevement"),
                (OpeningPhase.Stop,.7f,"07-mina"),(OpeningPhase.Tutorial,0,"08-carte")
            };
            var captured=new HashSet<string>();int ticks=0;
            while(OpeningActive&&ticks++<15000)
            {
                foreach(var mark in markers.Where(m=>m.Phase==opening&&openingTime>=m.Time&&!captured.Contains(m.Name)).ToArray())
                {
                    if(mark.Time==0&&!openingDialog.Visible)continue;
                    if(openingDialog.Visible){openingLetter=999;RefreshOpeningText();}
                    Layout(0,0);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    var path=System.IO.Path.Combine(directory,mark.Name+".png");
                    if(GetViewport().GetTexture().GetImage().SavePng(path)!=Error.Ok)throw new IOException("Capture de scène impossible "+path);
                    captured.Add(mark.Name);GD.Print("NOOOLUTH_OPENING_CAPTURE "+mark.Name);
                }
                if(openingDialog.Visible){AdvanceOpeningText();AdvanceOpeningText();}
                else TickOpening(.10f);
                if(OpeningActive)Layout(0,.1f);
            }
            if(captured.Count!=markers.Length||OpeningActive)throw new InvalidOperationException("Captures d’ouverture incomplètes.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Captures de l’ouverture : "+ex);GetTree().Quit(1);}
    }

    void VerifyOpening()
    {
        if(!OpeningActive||CanExplore||Party().Length!=4)throw new InvalidOperationException("Ouverture non déclenchée / groupe incomplet.");
        bool sawVeil=false,sawVista=false,sawEye=false,sawBarrier=false,sawTutor=false,sawStop=false;
        Vector2? first=null,last=null;
        var initial=inventory.Export();int ticks=0;
        if(ReadQuests().Single(q=>q.Id==QuestTracking.Main).Title!=QuestRegistry.DepthsTitle)
            throw new InvalidOperationException("Le chapitre des profondeurs doit rester actif avant l’enlèvement.");
        while(OpeningActive&&ticks++<15000)
        {
            if(opening==OpeningPhase.VeilPushAgain)sawVeil=true;
            if(opening==OpeningPhase.Panorama&&openingVista.Visible&&openingVista.Modulate.A>.95f)
            {
                if(!openingHorizon.IsVisibleInTree()||colossus!=null||witnessed)
                    throw new InvalidOperationException("Survol absent ou rencontre du bassin consommée.");
                first??=openingHorizon.Center;
                last=openingHorizon.Center;
                sawVista=true;
            }
            if(opening==OpeningPhase.EyeCarry&&openingEye.Visible)sawEye=true;
            if(opening==OpeningPhase.EyeDepart&&eyeAbducted)sawBarrier=true;
            if(opening==OpeningPhase.Stop)sawStop=true;
            if(OpeningTutorial&&openingDialog.Visible)sawTutor=true;
            if(CanExplore||Go(Foot+Vector2.Right*10))throw new InvalidOperationException("Déplacement joueur pendant la cinématique.");
            if(openingDialog.Visible){AdvanceOpeningText();AdvanceOpeningText();}
            else TickOpening(.10f);
            if(OpeningActive)Layout(0,.1f);
        }
        if(first==null||last==null||NoOoluthHorizon.Span is <550 or >565||
            (reduced?first!=last:last.Value.X-first.Value.X<90))
            throw new InvalidOperationException("Projection du colosse pendant l’arrivée.");
        GD.Print($"NOOOLUTH_HORIZON_OK envergure projetée {NoOoluthHorizon.Span:F1} px, dérive {last.Value.X-first.Value.X:F1} px.");
        var expected=NativePrologueInventory.Restore(initial);
        if(connected)
        {
            expected.CompleteTempleDepths(NativeProfile.NoOoluth);
            if(!inventory.DepthsStoryRewarded||!expected.DepthsStoryRewarded||inventory.CompleteTempleDepths(NativeProfile.NoOoluth)||
                ReadQuests().Single(q=>q.Id==QuestTracking.Main).Title!="Chercher Hizumi"||
                !ReadQuests().Any(q=>q.Title==QuestRegistry.DepthsTitle&&q.State==QuestState.Complete))
                throw new InvalidOperationException("Le chapitre des profondeurs doit verser 6 % une seule fois et clôturer la quête.");
            GD.Print("TEMPLE_DEPTHS_MAIN_NATIVE_OK");
        }
        if(OpeningActive||!sawVeil||!sawVista||!sawEye||!sawBarrier||!sawStop||!sawTutor||!CanExplore||
            !NativeProfile.NoOoluth.OpeningComplete||!NativeProfile.NoOoluth.HizumiMissing||Party().Length!=3||Party().Any(p=>p.Key=="mane")||
            cartography.EventAccess("story-hizumi-missing")!=NoOoluthCartography.Access.Open||
            arts.SelectOwner("mane")||!NativePrologueInventory.Equivalent(expected.Export(),inventory.Export())||!terrain.Can(Foot,Height))
            throw new InvalidOperationException("Ouverture incomplète, perte de ressources ou équipe non cohérente.");
        cartography.OpenMap();if(!cartography.IsOpen)throw new InvalidOperationException("Carte indisponible après tutoriel.");
        cartography.CloseMap();
        GD.Print("NOOOLUTH_OPENING_OK : présentation, Analyse, voile, colosse, trois soleils, enlèvement, Mina interrompt la poursuite, trois alliés, tutoriel et contrôle.");
    }
}
