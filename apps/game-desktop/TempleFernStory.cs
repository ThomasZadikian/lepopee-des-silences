using Godot;

public partial class TempleFern
{
    enum FernStoryPhase { None, Reveal, Gather, WalkToPlant, Question, Inspect, Discovery, WalkToBridge, Tremor, ReturnToRubble, Alarm, Cast, Failed, ApproachRubble, ManualAttempt, ManualRetreat, Weight, SatyrApproach, AnalyseRubble, SatyrFirstRecoil, SatyrRecoil, Impossible, MinaApproach, MinaQuestion, Explanation, Regroup, Conclusion, ReassurancePause, Reassurance, MinaLead, FollowMina, FadeOut }
    FernStoryPhase story;
    bool StoryActive=>story!=FernStoryPhase.None;
    readonly string[] actorKeys=["porteur","mane","thomas","mina"];
    Sprite2D[] actors=[];
    readonly Vector2[] actorFeet=new Vector2[4];
    readonly int[] actorRows=new int[4];
    readonly bool[] actorFlips=new bool[4],actorMoving=new bool[4];
    readonly float[] actorSteps=new float[4];
    readonly Queue<Vector2>[] trails=Enumerable.Range(0,4).Select(_=>new Queue<Vector2>()).ToArray();
    readonly Dictionary<string,Texture2D> portraits=[];
    NativeConversationOverlay storyDialog=null!;
    ColorRect blackout=null!;
    Node2D storyFx=null!,dustFx=null!;
    Sprite2D bear=null!;
    readonly BattleArtSeal storySeal=new();
    readonly List<(Sprite2D Sprite,Vector2 Foot,float Delay,float Height)> rubble=[];
    Texture2D dustBrush=null!;
    PointLight2D castLight=null!;
    bool placed,collapsed,bearAttempted;
    float storyTime,storyLetter;
    int storyLine,storyPage;
    string[] storyPages=[];
    string speaker="";
    Texture2D? speakerPortrait;
    bool Film=>OS.GetCmdlineUserArgs().Contains("--faille-story-film");

    static readonly Vector2[] EntryParty=[new(240,544),new(192,568),new(176,520),new(144,552)];
    static readonly Vector2[] PlantParty=[new(352,496),new(304,496),new(336,448),new(400,520)];
    static readonly Vector2[] InspectionParty=[new(352,496),new(304,496),new(408,480),new(400,520)];
    static readonly Vector2[] BridgeParty=[new(584,440),new(536,408),new(536,464),new(488,448)];
    static readonly Vector2[] RetreatParty=[new(288,528),new(232,568),new(328,496),new(232,496)];
    static readonly Vector2[] ManualParty=[new(264,552),new(312,568),new(264,496),new(304,496)];
    static readonly Vector2[] AfterManualParty=[new(280,552),new(312,568),new(272,496),new(304,520)];
    static readonly Vector2[] AnalysingParty=[new(280,552),new(312,568),new(224,496),new(304,520)];
    static readonly Vector2[] RecoilParty=[new(280,552),new(312,568),new(368,480),new(304,520)];
    static readonly Vector2[] HandParty=[new(280,552),new(312,568),new(368,480),new(344,488)];
    static readonly Vector2[] FinalParty=[new(336,544),new(296,560),new(368,480),new(344,488)];
    static readonly (int Actor,string Text)[] ExplanationLines=[
        (2,"C’est comme s’il existait un voile entre ces rochers et nous, qui nous empêche de les toucher ou de les saisir."),
        (2,"Comme si, plus nous nous en rapprochions, plus ils s’éloignaient, sans pour autant changer de perspective."),
        (2,"Je n’ai jamais vu ni entendu parler d’un tel Art. C’est physiquement impossible.")
    ];
    static readonly (int Actor,string Text)[] ConclusionLines=[
        (0,"Probablement tout aussi impossible que les formations rocheuses qui nous entourent, ou que la végétation continue de croître dans cette grotte."),
        (0,"Je ne sais pas dans quel endroit nous avons atterri, mais il semblerait que nous soyons invités à poursuivre notre route, et à ne pas rebrousser chemin."),
        (1,"L’atmosphère s’est encore épaissie... Il me semble que quelque chose est à l’œuvre ici. Quelque chose qui dépasse ma compréhension de prêtresse.")
    ];
    static readonly (int Actor,string Text)[] ReassuranceLines=[
        (2,"Mina… Je ne sais pas de quoi cet endroit est capable. Je ne suis même plus certain de pouvoir te protéger."),
        (3,"Mais tu n’es pas tout seul, grand frère. Et puis, moi aussi, je peux te protéger."),
        (1,"Nous ignorons ce qui nous attend. Mais rester ici ne nous apportera aucune réponse."),
        (0,"Alors rejoignons le passage au fond de la grotte. Restons proches les uns des autres.")
    ];
    static readonly (int Actor,string Text)[] DiscoveryLines=[
        (2,"Ces espèces ont disparu depuis plusieurs millénaires. Je n’en avais vu que sur quelques croquis réalisés par des botanistes très spécialisés."),
        (0,"En quinze expéditions, je n’ai jamais rencontré de telles formations rocheuses, ni une végétation semblable."),
        (1,"Je trouve cette atmosphère oppressante. C’est comme si cet endroit n’appartenait pas à notre monde."),
        (3,"C’est étrange... J’ai presque l’impression d’avoir déjà aperçu cet endroit dans certains de mes rêves.")
    ];
    static readonly (int Actor,string Text)[] AlarmLines=[
        (0,"L’entrée ! Elle vient de s’effondrer !"),
        (3,"Attendez ! Je vais essayer de déplacer ces rochers.")
    ];

    void BuildFernStory()
    {
        actors=[hero,..actorKeys.Skip(1).Select(key=>{
            var sprite=new Sprite2D{Name="Scene_"+key,Centered=false,Visible=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);sprite.Modulate=new(.98f,1.02f,1.08f);world.AddChild(sprite);return sprite;
        })];
        foreach(var key in actorKeys)portraits[key]=GD.Load<Texture2D>("res://assets/"+key+"-neutral.webp");
        storyDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(storyDialog);storyDialog.Hide();
        storyDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceStoryText();storyDialog.AcceptEvent();}};
        var layer=new CanvasLayer{Layer=25};AddChild(layer);
        blackout=new ColorRect{Color=Colors.Black,Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(blackout);
        blackout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var sheet=GD.Load<Texture2D>("res://assets/combat-fx/png/bear.png");
        bear=new Sprite2D{Texture=new AtlasTexture{Atlas=sheet,Region=new Rect2(0,240,240,240),FilterClip=true},
            Centered=false,Scale=Vector2.One*.40f,Visible=false,Modulate=new(1.11f,1.10f,1.17f)};
        world.AddChild(bear);
        storyFx=new Node2D{Name="SceauTelekinesie",ZIndex=-1993,Material=new CanvasItemMaterial{
            LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        world.AddChild(storyFx);storySeal.Load(path=>GD.Load<Texture2D>("res://assets/"+path));storyFx.Draw+=DrawFernSeal;
        dustFx=new Node2D{Name="PoussiereEffondrement",ZIndex=1900,Material=new CanvasItemMaterial{
            LightMode=CanvasItemMaterial.LightModeEnum.Unshaded}};
        world.AddChild(dustFx);dustFx.Draw+=DrawFernDust;
        using var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            var p=new Vector2((x-31.5f)/32,(y-31.5f)/32);
            img.SetPixel(x,y,new(1,1,1,Mathf.Pow(Mathf.Max(0,1-p.LengthSquared()),2.6f)));
        }
        dustBrush=ImageTexture.CreateFromImage(img);
        castLight=new PointLight2D{Name="LueurTelekinesie",Texture=dustBrush,TextureScale=2.6f,
            Color=new(.95f,.76f,.48f),Energy=0,ShadowEnabled=false,RangeZMin=-4096,RangeZMax=4096,Enabled=false};
        world.AddChild(castLight);
        // Existing painted stone assets; four masses fall separately and stay at their real feet.
        var rock=GD.Load<Texture2D>("res://assets/temple/atrium/moss-rock.webp");
        var debris=GD.Load<Texture2D>("res://assets/temple/atrium/rubble.webp");
        foreach(var (texture,at,width,delay,height) in new[]{
            (rock,new Vector2(92,484),160f,.44f,160f),
            (debris,new Vector2(149,516),150f,.76f,184f),
            (rock,new Vector2(76,531),103f,1.05f,130f),
            (debris,new Vector2(148,550),101f,1.21f,116f)})
        {
            var sprite=new Sprite2D{Texture=texture,Centered=false,Visible=false,Scale=Vector2.One*(width/texture.GetWidth()),
                Modulate=new(.70f,.76f,.90f),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            world.AddChild(sprite);rubble.Add((sprite,at,delay,height));PlaceProp(sprite,at,0);
        }
        if(inventory.FernIntroComplete)
        {
            collapsed=true;ExplorationSoundscape.Cue(this,"rock",scenery.Entrance,-9);scenery.BlockEntrance();foot=scenery.Grid.Recover(foot,scenery.Arrival);
            foreach(var chunk in rubble)chunk.Sprite.Show();
            if(!scenery.Can(foot))throw new InvalidDataException("Reprise dans l’éboulement.");
        }
    }

    void StartFernStory()
    {
        if(StoryActive||inventory.FernIntroComplete)return;
        path.Clear();arts.CancelContext();if(veil.Active)veil.Toggle();
        placed=false;collapsed=false;bearAttempted=false;storyDialog.Hide();bear.Hide();foot=scenery.Arrival;
        SetStory(FernStoryPhase.Reveal);blackout.Show();
    }
    void SetStory(FernStoryPhase next)
    {
        story=next;storyTime=0;
        if(next==FernStoryPhase.Tremor)ExplorationSoundscape.Cue(this,"rumble",null,-8);
        if(next==FernStoryPhase.Cast||next==FernStoryPhase.AnalyseRubble)ExplorationSoundscape.Cue(this,"rune",null,-15);
    }
    void Fade(float opacity)
    {
        blackout.Visible=opacity>.001f;blackout.Color=new(0,0,0,Mathf.Clamp(opacity,0,1));
    }
    void StageParty()
    {
        for(int i=0;i<4;i++){
            if(!scenery.Can(EntryParty[i]))throw new InvalidDataException("Appui initial Faille impraticable.");
            actorFeet[i]=EntryParty[i];actorSteps[i]=0;actorMoving[i]=false;trails[i].Clear();actors[i].Show();
            ActorFace(i,new(1,-.2f));
        }
        placed=true;foot=actorFeet[0];
    }
    void ActorFace(int actor,Vector2 motion)
    {
        if(motion.LengthSquared()<.01f)return;
        actorRows[actor]=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(motion.X),motion.Y)*4/Mathf.Pi)];
        actorFlips[actor]=motion.X<0;
    }
    void RouteParty(Vector2[] destinations)
    {
        for(int i=0;i<actors.Length;i++){
            trails[i].Clear();actorMoving[i]=false;
            if(actorFeet[i].DistanceTo(destinations[i])<.1f)continue;
            if(!scenery.Can(destinations[i]))throw new InvalidDataException("Appui scénarisé impraticable : "+destinations[i]);
            var route=scenery.Path(actorFeet[i],destinations[i]);
            if(route.Length==0)throw new InvalidDataException("Trajet scénarisé inaccessible : "+destinations[i]);
            foreach(var cell in route)trails[i].Enqueue(cell);
        }
    }
    bool MoveParty(float dt,float speed)
    {
        for(int i=0;i<actors.Length;i++){
            var before=actorFeet[i];float remaining=speed*dt;
            while(remaining>0&&trails[i].TryPeek(out var next)){
                float segment=actorFeet[i].DistanceTo(next);var at=actorFeet[i].MoveToward(next,remaining);
                if(!scenery.Can(at))throw new InvalidDataException("Un protagoniste quitte le sol praticable : "+at);
                remaining-=Math.Min(segment,remaining);actorFeet[i]=at;
                if(at.DistanceTo(next)<.01f)trails[i].Dequeue();
            }
            var motion=actorFeet[i]-before;
            actorSteps[i]+=motion.Length();actorMoving[i]=motion.LengthSquared()>.005f;ActorFace(i,motion);
        }
        foot=actorFeet[0];return trails.All(t=>t.Count==0);
    }
    string StoryName(int i)=>i switch{0=>connected?NativeProfile.DisplayName:"Porteur",1=>"Hizumi Mastore",2=>"Satyr Omoncul",_=>"Mina Omoncul"};
    void Say(int actor,string text,bool towardPlant=false)
    {
        speaker=StoryName(actor);speakerPortrait=portraits[actorKeys[actor]];
        storyPages=NativeUi.Paginate(text).ToArray();storyPage=0;storyLetter=0;storyDialog.Show();storyDialog.Choices.Hide();
        var center=actorFeet.Aggregate(Vector2.Zero,(a,b)=>a+b)/4;
        for(int i=0;i<4;i++){actorMoving[i]=false;ActorFace(i,i==actor?(towardPlant?new Vector2(456,520)-actorFeet[i]:center-actorFeet[i]):actorFeet[actor]-actorFeet[i]);}
        RefreshStoryText();
    }
    void RefreshStoryText()
    {
        if(!storyDialog.Visible||storyPages.Length==0)return;
        var page=storyPages[storyPage];int n=NativeUi.VisibleCharacters(page,storyLetter);
        storyDialog.Present(speaker,page[..n],n<page.Length?"Entrée / clic : afficher":"Entrée / clic : continuer",speakerPortrait,false);
    }
    void AdvanceStoryText()
    {
        if(!StoryActive||!storyDialog.Visible||storyPages.Length==0)return;
        var page=storyPages[storyPage];
        if(NativeUi.VisibleCharacters(page,storyLetter)<page.Length){storyLetter=999;RefreshStoryText();return;}
        if(storyPage+1<storyPages.Length){storyPage++;storyLetter=0;RefreshStoryText();return;}
        switch(story){
            case FernStoryPhase.Question:
                storyDialog.Hide();RouteParty(InspectionParty);SetStory(FernStoryPhase.Inspect);break;
            case FernStoryPhase.Discovery:
                if(++storyLine<DiscoveryLines.Length){var line=DiscoveryLines[storyLine];Say(line.Actor,line.Text,line.Actor==2);return;}
                storyDialog.Hide();RouteParty(BridgeParty);SetStory(FernStoryPhase.WalkToBridge);break;
            case FernStoryPhase.Alarm:
                if(++storyLine<AlarmLines.Length){var line=AlarmLines[storyLine];Say(line.Actor,line.Text);return;}
                storyDialog.Hide();ActorFace(3,scenery.Entrance-actorFeet[3]);bearAttempted=true;SetStory(FernStoryPhase.Cast);break;
            case FernStoryPhase.Failed:
                storyDialog.Hide();RouteParty(ManualParty);SetStory(FernStoryPhase.ApproachRubble);break;
            case FernStoryPhase.Weight:
                storyDialog.Hide();RouteParty(AnalysingParty);SetStory(FernStoryPhase.SatyrApproach);break;
            case FernStoryPhase.Impossible:
                storyDialog.Hide();RouteParty(RecoilParty);SetStory(FernStoryPhase.SatyrRecoil);break;
            case FernStoryPhase.MinaQuestion:
                SetStory(FernStoryPhase.Explanation);storyLine=0;Say(2,ExplanationLines[0].Text);break;
            case FernStoryPhase.Explanation:
                if(++storyLine<ExplanationLines.Length){var line=ExplanationLines[storyLine];Say(line.Actor,line.Text);return;}
                storyDialog.Hide();RouteParty(FinalParty);SetStory(FernStoryPhase.Regroup);break;
            case FernStoryPhase.Conclusion:
                if(++storyLine<ConclusionLines.Length){var line=ConclusionLines[storyLine];Say(line.Actor,line.Text);return;}
                storyDialog.Hide();SetStory(FernStoryPhase.ReassurancePause);break;
            case FernStoryPhase.Reassurance:
                if(++storyLine<ReassuranceLines.Length)
                {
                    var line=ReassuranceLines[storyLine];Say(line.Actor,line.Text);
                    if(line.Actor is 2 or 3){ActorFace(3,actorFeet[2]-actorFeet[3]);ActorFace(2,actorFeet[3]-actorFeet[2]);}
                    return;
                }
                storyDialog.Hide();
                RouteParty([actorFeet[0],actorFeet[1],actorFeet[2],new(488,448)]);
                SetStory(FernStoryPhase.MinaLead);break;
        }
    }
    bool HandleFernStoryInput(InputEvent e)
    {
        if(!StoryActive)return false;
        if(storyDialog.Visible&&e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Enter or Key.Space or Key.E})AdvanceStoryText();
        return true;
    }
    void TickFernStory(float dt)
    {
        storyTime+=dt;storyLetter+=dt;
        switch(story)
        {
            case FernStoryPhase.Reveal:
                // A gentle wide reveal, then brief blackout to bring the party onscreen.
                Fade(1-Mathf.SmoothStep(0,.82f,storyTime));
                if(storyTime>=4.8f)SetStory(FernStoryPhase.Gather);
                break;
            case FernStoryPhase.Gather:
                if(!placed&&storyTime>=.28f)StageParty();
                Fade(storyTime<.28f?Mathf.SmoothStep(0,.28f,storyTime):1-Mathf.SmoothStep(.28f,.65f,storyTime));
                if(storyTime>=.65f){Fade(0);RouteParty(PlantParty);SetStory(FernStoryPhase.WalkToPlant);}
                break;
            case FernStoryPhase.WalkToPlant:
                if(MoveParty(dt,83)&&storyTime>=1.8f){SetStory(FernStoryPhase.Question);Say(0,"Comment une telle grotte peut-elle être la continuité du vieux temple que nous venons de traverser ?");}
                break;
            case FernStoryPhase.Inspect:
                if(MoveParty(dt,64)&&storyTime>=1.15f){SetStory(FernStoryPhase.Discovery);storyLine=0;Say(2,DiscoveryLines[0].Text,true);}
                break;
            case FernStoryPhase.WalkToBridge:
                if(MoveParty(dt,88)&&storyTime>=2.2f)
                {foreach(var i in Enumerable.Range(0,4)){actorMoving[i]=false;ActorFace(i,scenery.Entrance-actorFeet[i]);}SetStory(FernStoryPhase.Tremor);}
                break;
            case FernStoryPhase.Tremor:
                foreach(var chunk in rubble)
                {
                    float age=storyTime-chunk.Delay;if(age<0)continue;
                    float p=Mathf.Clamp(age/.48f,0,1);
                    float lift=(1-p*p)*chunk.Height;
                    if(age>.48f&&age<.8f&&!reduced)lift+=Mathf.Sin((age-.48f)/.32f*Mathf.Pi)*6;
                    if(reduced)lift=0;
                    chunk.Sprite.Show();PlaceProp(chunk.Sprite,chunk.Foot,lift);
                }
                if(storyTime>=2.75f)
                {
                    foreach(var chunk in rubble)PlaceProp(chunk.Sprite,chunk.Foot,0);
                    collapsed=true;ExplorationSoundscape.Cue(this,"rock",scenery.Entrance,-9);scenery.BlockEntrance();RouteParty(RetreatParty);SetStory(FernStoryPhase.ReturnToRubble);
                }
                break;
            case FernStoryPhase.ReturnToRubble:
                if(MoveParty(dt,146)&&storyTime>=2.2f){SetStory(FernStoryPhase.Alarm);storyLine=0;Say(0,AlarmLines[0].Text);}
                break;
            case FernStoryPhase.Cast:
            {
                float approach=1-Mathf.Exp(-3.1f*Math.Max(0,storyTime-.28f));
                var target=new Vector2(210,545);
                var at=actorFeet[3].Lerp(target,approach);
                float shove=storyTime>1.3f&&storyTime<3.2f?Mathf.Abs(Mathf.Sin((storyTime-1.3f)*6.5f))*1.6f:0;
                if(!reduced)at+=new Vector2(shove,0);
                if(storyTime>=.3f){
                    bear.Show();
                    int frame=storyTime<1.24f?4+((int)(storyTime*8)%8):12+((int)(storyTime*8)%4);
                    ((AtlasTexture)bear.Texture).Region=new Rect2((frame%4)*240,(frame/4)*240,240,240);
                    if(storyTime>3.2f)at=target.Lerp(actorFeet[3],Mathf.SmoothStep(3.2f,4.0f,storyTime));
                    PlaceProp(bear,at,10);
                    castLight.Enabled=true;castLight.Position=at-new Vector2(0,20);
                    castLight.Energy=.68f*Mathf.SmoothStep(.15f,.7f,storyTime)*(1-Mathf.SmoothStep(3.1f,4f,storyTime));
                }
                if(storyTime>=4.0f){bear.Hide();castLight.Enabled=false;SetStory(FernStoryPhase.Failed);Say(3,"Je n’y arrive pas... Ma peluche ne parvient même pas à les toucher. Je ne comprends pas pourquoi.");}
                break;
            }
            case FernStoryPhase.ApproachRubble:
                if(MoveParty(dt,64)&&storyTime>=1.2f)
                {
                    ActorFace(0,scenery.Entrance-actorFeet[0]);ActorFace(2,scenery.Entrance-actorFeet[2]);
                    SetStory(FernStoryPhase.ManualAttempt);
                }
                break;
            case FernStoryPhase.ManualAttempt:
                // Distance becomes impossible to traverse: shrinking steps,
                // never contact. The stones remain perfectly fixed in world space.
                for(int i=0;i<4;i++)actorMoving[i]=false;
                for(int i=0;i<4;i+=2)
                {
                    float age=Math.Max(0,storyTime-(i==2?.38f:0));
                    var start=ManualParty[i];var limit=start-new Vector2(42,0);
                    var next=start.Lerp(limit,1-Mathf.Exp(-2.6f*age));
                    if(!scenery.Can(next))throw new InvalidDataException("Appui de tentative impraticable.");
                    float stride=next.DistanceTo(actorFeet[i]);actorSteps[i]+=stride;actorMoving[i]=stride>.04f;
                    actorFeet[i]=next;ActorFace(i,scenery.Entrance-next);
                }
                foot=actorFeet[0];
                if(storyTime>=2.15f)
                {
                    actorMoving[0]=actorMoving[2]=false;RouteParty(AfterManualParty);SetStory(FernStoryPhase.ManualRetreat);
                }
                break;
            case FernStoryPhase.ManualRetreat:
                if(MoveParty(dt,60)&&storyTime>=1.05f)
                {
                    SetStory(FernStoryPhase.Weight);Say(0,"Ces rochers semblent peser plusieurs tonnes... Mais même en essayant à la main, je ne parviens pas à les atteindre.");
                }
                break;
            case FernStoryPhase.SatyrApproach:
                if(MoveParty(dt,56)&&storyTime>=1.0f)
                {
                    ActorFace(2,scenery.Entrance-actorFeet[2]);SetStory(FernStoryPhase.AnalyseRubble);
                }
                break;
            case FernStoryPhase.AnalyseRubble:
                // Analyse is a scripted, unsuccessful attempt: the common Art
                // seal appears for two seconds, with no PM debit or revealed object.
                castLight.Enabled=true;castLight.Position=actorFeet[2]-new Vector2(0,24);
                castLight.Energy=.72f*Mathf.SmoothStep(0,.35f,storyTime)*(1-Mathf.SmoothStep(1.7f,2.1f,storyTime));
                if(storyTime>=2.15f)
                {
                    castLight.Enabled=false;RouteParty([actorFeet[0],actorFeet[1],new(280,496),actorFeet[3]]);
                    SetStory(FernStoryPhase.SatyrFirstRecoil);
                }
                break;
            case FernStoryPhase.SatyrFirstRecoil:
                bool firstRecoilDone=MoveParty(dt,88);ActorFace(2,scenery.Entrance-actorFeet[2]);
                if(firstRecoilDone&&storyTime>=.70f)
                {
                    SetStory(FernStoryPhase.Impossible);Say(2,"C’est impossible... Ça ne devrait pas pouvoir exister.");
                    ActorFace(2,scenery.Entrance-actorFeet[2]);
                }
                break;
            case FernStoryPhase.SatyrRecoil:
                bool recoilDone=MoveParty(dt,98);ActorFace(2,scenery.Entrance-actorFeet[2]);
                if(recoilDone&&storyTime>=1.05f)
                {
                    ActorFace(2,scenery.Entrance-actorFeet[2]);RouteParty(HandParty);SetStory(FernStoryPhase.MinaApproach);
                }
                break;
            case FernStoryPhase.MinaApproach:
                if(MoveParty(dt,80)&&storyTime>=.80f)
                {
                    SetStory(FernStoryPhase.MinaQuestion);Say(3,"Satyr ! Qu’est-ce qui se passe ?");
                    // Mina closes the gap and turns to him; they remain together
                    // through his explanation, with the original sprites.
                    ActorFace(3,actorFeet[2]-actorFeet[3]);ActorFace(2,actorFeet[3]-actorFeet[2]);
                }
                break;
            case FernStoryPhase.Regroup:
                if(MoveParty(dt,60)&&storyTime>=1.15f)
                {
                    SetStory(FernStoryPhase.Conclusion);storyLine=0;Say(0,ConclusionLines[0].Text);
                }
                break;
            case FernStoryPhase.ReassurancePause:
                // After Hizumi’s words, let the four remain silent before Satyr speaks.
                if(storyTime>=2.15f)
                {
                    SetStory(FernStoryPhase.Reassurance);storyLine=0;Say(2,ReassuranceLines[0].Text);
                    ActorFace(3,actorFeet[2]-actorFeet[3]);ActorFace(2,actorFeet[3]-actorFeet[2]);
                }
                break;
            case FernStoryPhase.MinaLead:
                // Mina advances alone; the others watch, then Satyr decides to follow.
                var minaArrived=MoveParty(dt,68);
                for(int i=0;i<3;i++)ActorFace(i,actorFeet[3]-actorFeet[i]);
                if(minaArrived&&storyTime>=2.5f)
                {
                    RouteParty([actorFeet[0],actorFeet[1],new(448,448),actorFeet[3]]);
                    SetStory(FernStoryPhase.FollowMina);
                }
                break;
            case FernStoryPhase.FollowMina:
                if(storyTime>=.80f&&trails[0].Count==0&&actorFeet[0].DistanceTo(FinalParty[0])<1)
                {
                    // Porteur and Hizumi follow after Satyr, never crossing the stream.
                    RouteParty([new(400,496),new(352,496),new(448,448),actorFeet[3]]);
                }
                if(MoveParty(dt,62)&&storyTime>=1.8f)SetStory(FernStoryPhase.FadeOut);
                break;
            case FernStoryPhase.FadeOut:
                Fade(Mathf.Sin(Mathf.Clamp(storyTime/.78f,0,1)*Mathf.Pi));
                if(storyTime>=.39f)for(int i=1;i<4;i++)actors[i].Hide();
                if(storyTime>=.78f)FinishFernStory();
                break;
        }
        RefreshStoryText();
        if(Film&&storyDialog.Visible&&storyPages.Length>0&&storyLetter>=storyPages[storyPage].Length/(float)NativeUi.CharacterRate+1.15f)AdvanceStoryText();
        storyFx.QueueRedraw();dustFx.QueueRedraw();
    }
    void FinishFernStory()
    {
        if(!collapsed||!bearAttempted)throw new InvalidOperationException("La scène doit atteindre l’échec de la télékinésie.");
        if(!inventory.CompleteFernIntro())throw new InvalidOperationException("La scène de la Faille ne peut se terminer qu’une fois.");
        foreach(var chunk in rubble){chunk.Sprite.Show();PlaceProp(chunk.Sprite,chunk.Foot,0);}
        foot=actorFeet[0];row=actorRows[0];flip=actorFlips[0];bear.Hide();storyDialog.Hide();Fade(0);objectivePulseTime=2.2f;
        for(int i=1;i<4;i++)actors[i].Hide();SetStory(FernStoryPhase.None);Save();
    }
    Vector2 FernPartyFocus=>(scenery.Extent*.5f).Lerp(actorFeet.Aggregate(Vector2.Zero,(a,b)=>a+b)/4,.62f);
    bool FernWideStory=>story is FernStoryPhase.Gather or FernStoryPhase.WalkToBridge or FernStoryPhase.Cast or FernStoryPhase.FadeOut;
    Vector2 FernStoryFocus=>story switch
    {
        FernStoryPhase.Reveal=>scenery.Extent*.5f+new Vector2(Mathf.Sin(storyTime*.65f)*210,Mathf.Sin(storyTime*.4f)*-35),
        FernStoryPhase.Tremor=>scenery.Extent*.5f,
        _=>FernWideStory?FernPartyFocus:new(FernPartyFocus.X,scenery.Extent.Y*.71f)
    };
    float FernStoryZoom=>story switch
    {
        FernStoryPhase.Reveal=>1.055f,FernStoryPhase.Tremor=>1.0f,FernStoryPhase.WalkToBridge=>1.10f,
        _=>FernWideStory?1.16f:1.23f
    };
    Vector2 FernShake=>story==FernStoryPhase.Tremor&&!reduced?new Vector2(Mathf.Sin(storyTime*62)*5,Mathf.Cos(storyTime*51)*3.5f)*(1-Mathf.SmoothStep(1.2f,2.7f,storyTime)):Vector2.Zero;
    static void PlaceProp(Sprite2D sprite,Vector2 at,float lift)
    {
        var size=sprite.Texture.GetSize()*sprite.Scale;
        sprite.Position=at-new Vector2(size.X*.5f,size.Y+lift);sprite.ZIndex=TempleAtriumScenery.Depth(at.Y);
    }
    void LayoutFernStoryActors()
    {
        if(!placed||!StoryActive)return;
        for(int i=0;i<4;i++){
            ExplorationCharsets.Place(actors[i],actorFeet[i],Cell,actorRows[i],ExplorationCharsets.Frame(actorSteps[i],actorMoving[i]),actorFlips[i]);
            actors[i].ZIndex=TempleAtriumScenery.Depth(actorFeet[i].Y)+1;
        }
    }
    void DrawFernSeal()
    {
        if(story==FernStoryPhase.Cast)storySeal.Draw(storyFx,actorFeet[3],100,BattleArtSeal.Sample(storyTime,2.9f,3.55f,reduced));
        else if(story==FernStoryPhase.AnalyseRubble)storySeal.Draw(storyFx,actorFeet[2],100,BattleArtSeal.Sample(storyTime,1.55f,2.15f,reduced));
    }
    void DrawFernDust()
    {
        if(reduced)return;
        float age=story==FernStoryPhase.Tremor?Math.Max(0,storyTime-.7f):story==FernStoryPhase.ReturnToRubble?2.05f+storyTime:99;
        if(age<3.4f)
        {
            float alpha=Mathf.SmoothStep(0,.35f,age)*(1-Mathf.SmoothStep(1.5f,3.4f,age));
            for(int i=0;i<28;i++){
                var p=new Vector2(123,487)+new Vector2(Mathf.Sin(i*2.39f)*(12+age*29),-i%5*11-age*14);
                var size=new Vector2(45+i%5*8+age*16,32+i%4*7+age*12);
                dustFx.DrawTextureRect(dustBrush,new Rect2(p-size/2,size),false,new Color(.53f,.57f,.62f,alpha*.24f));
            }
        }

    }

    void VerifyFernStory()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        Require(StoryActive&&!CanExplore,"Les commandes doivent rester verrouillées pendant la présentation initiale de la Faille.");
        var initial=inventory.Export();int mana=inventory.ManaFor("mina"),satyrMana=inventory.ManaFor("thomas");bool sawGroup=false,sawDiscovery=false,sawCollapse=false,sawBear=false,sawFailure=false;
        bool sawManual=false,sawAnalysis=false,sawRecoil=false,sawHand=false,sawExplanation=false,sawHizumi=false;
        bool sawFear=false,sawReassurance=false,sawExitDecision=false,sawMinaLead=false;
        (int Actor,string Text)[] expectedLines=[
            (0,"Comment une telle grotte peut-elle être la continuité du vieux temple que nous venons de traverser ?"),
            ..DiscoveryLines,..AlarmLines,
            (3,"Je n’y arrive pas... Ma peluche ne parvient même pas à les toucher. Je ne comprends pas pourquoi."),
            (0,"Ces rochers semblent peser plusieurs tonnes... Mais même en essayant à la main, je ne parviens pas à les atteindre."),
            (2,"C’est impossible... Ça ne devrait pas pouvoir exister."),
            (3,"Satyr ! Qu’est-ce qui se passe ?"),
            ..ExplanationLines,..ConclusionLines,..ReassuranceLines];
        var expectedPages=expectedLines.SelectMany(l=>NativeUi.Paginate(l.Text).Select(page=>(StoryName(l.Actor),page))).ToArray();
        var shownPages=new List<(string,string)>();
        for(int i=0;i<4500&&StoryActive;i++){
            // Real input path: dialogue is revealed then advanced; no phase skipped.
            if(storyDialog.Visible){
                if(NativeUi.VisibleCharacters(storyPages[storyPage],storyLetter)==storyPages[storyPage].Length)
                    shownPages.Add((speaker,storyPages[storyPage]));
                _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            }
            var before=foot;Tick(.04f,false);
            Require(!StoryActive||!CanExplore,"Le joueur ne doit pas marcher ni ouvrir les Arts durant la scène.");
            if(placed&&StoryActive){sawGroup|=actors.All(a=>a.Visible);Require(actorFeet.All(scenery.Can),"Appui cinématique non praticable.");}
            sawDiscovery|=story==FernStoryPhase.Discovery;
            sawCollapse|=collapsed&&rubble.All(c=>c.Sprite.Visible)&&!scenery.Can(scenery.Entrance);
            sawBear|=story==FernStoryPhase.Cast&&bear.Visible;
            sawFailure|=story==FernStoryPhase.Failed;
            sawManual|=story==FernStoryPhase.ManualAttempt&&storyTime>1.7f&&actorFeet[0].X>222&&actorFeet[0].X<224&&actorFeet[2].X>222&&actorFeet[2].X<225;
            sawAnalysis|=story==FernStoryPhase.AnalyseRubble;
            sawRecoil|=story==FernStoryPhase.SatyrRecoil;
            sawHand|=story==FernStoryPhase.MinaQuestion&&actorFeet[2].DistanceTo(actorFeet[3])<=32;
            sawExplanation|=storyDialog.Visible&&storyPages.Any(p=>p.Replace("\n"," ").Contains("physiquement impossible"));
            sawHizumi|=storyDialog.Visible&&storyPages.Any(p=>p.Replace("\n"," ").Contains("compréhension de prêtresse"));
            sawFear|=storyDialog.Visible&&storyPages.Any(p=>p.Replace("\n"," ").Contains("pouvoir te protéger"));
            sawReassurance|=storyDialog.Visible&&storyPages.Any(p=>p.Replace("\n"," ").Contains("moi aussi, je peux te protéger"));
            sawExitDecision|=storyDialog.Visible&&storyPages.Any(p=>p.Replace("\n"," ").Contains("passage au fond de la grotte"));
            sawMinaLead|=story==FernStoryPhase.MinaLead&&actorFeet[3].X>actorFeet[2].X+40&&actorFeet[2].DistanceTo(FinalParty[2])<1;
            if(collapsed)Require(rubble.All(c=>c.Sprite.Visible&&c.Sprite.Position.DistanceTo(c.Foot-new Vector2(c.Sprite.Texture.GetWidth()*c.Sprite.Scale.X/2,c.Sprite.Texture.GetHeight()*c.Sprite.Scale.Y))<.01f)&&!scenery.Can(scenery.Entrance),"Les rochers ne doivent ni bouger ni libérer le passage après les tentatives.");
        }
        Require(!StoryActive&&CanExplore&&sawGroup&&sawDiscovery&&sawCollapse&&sawBear&&sawFailure,"Séquence Faille incomplète.");
        Require(sawManual&&sawAnalysis&&sawRecoil&&sawHand&&sawExplanation&&sawHizumi,"La seconde partie doit montrer les tentatives manuelles, Analyse, recul, Mina et la conclusion.");
        Require(sawFear&&sawReassurance&&sawExitDecision&&sawMinaLead&&FernObjective=="Rejoignez le passage au fond de la grotte","La conclusion doit rassurer Satyr, montrer Mina en tête et actualiser l’objectif.");
        Require(inventory.FernIntroComplete&&inventory.ManaFor("mina")==mana&&inventory.ManaFor("thomas")==satyrMana&&NativePrologueInventory.Equivalent(initial with{FernIntroComplete=true},inventory.Export()),"Une tentative refusée ne débite rien ; seule la fin de la scène est enregistrée.");
        var restored=NativePrologueInventory.Restore(inventory.Export());
        Require(restored.FernIntroComplete&&!restored.CompleteFernIntro(),"La scène ne doit pas être rejouée.");
        Require(!scenery.Can(scenery.Entrance)&&scenery.Can(foot)&&scenery.Path(foot,scenery.Exit).Length>0,"Entrée bloquée, suite praticable.");
        Require(shownPages.SequenceEqual(expectedPages),"Toutes les pages de la scène de la Faille doivent s’afficher dans l’ordre et avec le bon personnage.");
        GD.Print($"FERN_STORY_DIALOGUE_PAGES_OK : {expectedLines.Length} répliques, {shownPages.Count} pages par Entrée.");
        GD.Print("FERN_STORY_OK : présentation, éboulement, Arts sans effet, Mina rassure Satyr et guide le groupe, objectif, état et exploration.");
    }
}
