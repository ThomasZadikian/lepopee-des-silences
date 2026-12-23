using Godot;

public partial class ClearingIntro : Node2D
{
    // The scenario encounter owns combat rules; this scene only choreographs the introduction.
    [Signal] public delegate void CombatRequestedEventHandler();
    [Export] public PackedScene? EncounterScene { get; set; }
    enum Beat { FadeIn, OpeningPause, Walk1, Look1, Walk2, LookWest, FirstLine, Walk3, LookCenter,
        Walk4, LookEast, Walk5, MemoryLine, Walk6, Zoom, RevealHerb, Notice, ApproachHerb,
        InspectHerb, Pick, InspectPicked, PickLine, Listening, WolfEnter, Recoil, StandOff, Growl,
        Hesitate, ApproachWolf, InspectWolf, WoundedLine, FinalHesitation, FinalStep, Crouch, Lunge, FadeOut, Handoff }
    readonly List<string> observed = [];
    readonly Dictionary<Sprite2D, Vector2> decorOrigins = [];
    readonly Vector2 mapSize = new(1672,941);
    readonly Vector2 heroStart=new(795,805), firstStop=new(490,740), secondStop=new(345,570),
        centerStop=new(685,650), eastStop=new(1180,655), memoryStop=new(1070,520),
        searchStop=new(925,490), herbStand=new(901,447), recoilStop=new(1035,475),
        cautiousStop=new(960,461), finalStop=new(890,450), wolfStart=new(420,265), wolfStop=new(704,438);
    Node2D world=null!;
    Sprite2D hero=null!, wolf=null!, herb=null!;
    Texture2D heroPortrait=null!, wolfPortrait=null!, herbIcon=null!, cutStalks=null!;
    Texture2D[] wolfFrames=[];
    IntroHud hud=null!;
    ClearingLight light=null!;
    ClearingDust dust=null!;
    ColorRect veil=null!;
    Beat beat;
    float elapsed, stride, zoom=1, dialogueTime, atmosphereTime;
    Vector2 heroFoot, wolfFoot, cameraFocus;
    int direction, wolfPose;
    bool heroFlip, moving, said, collected, wolfVisible, handoff, auto, smoke;
    float heroLift, wolfLift;
    string speaker="", line="";
    static Texture2D Tex(string name)=>GD.Load<Texture2D>("res://assets/clairiere/"+name+".webp")
        ?? throw new InvalidOperationException(name);

    public override void _Ready()
    {
        try
        {
            var args=OS.GetCmdlineUserArgs();
            smoke=args.Contains("--clearing-intro-smoke");
            auto=args.Contains("--clearing-intro-autoplay");
            world=GD.Load<PackedScene>("res://ClairiereDecor.tscn").Instantiate<Node2D>();
            AddChild(world);
            if(world.GetChildCount()!=16)throw new InvalidOperationException("La clairière doit conserver ses 16 groupes.");
            var herbs=world.GetNode<Node2D>("medicinales").GetChildren().OfType<Sprite2D>().ToArray();
            herb=herbs.Single(x=>x.Name.ToString().StartsWith("medicinale-violette-",StringComparison.Ordinal));
            foreach(var item in herbs)item.Hide();
            foreach(var layer in world.GetChildren().OfType<Node2D>())
                foreach(var prop in layer.GetChildren().OfType<Sprite2D>().Where(s=>s.HasMeta("parallax")))
                    decorOrigins.Add(prop,prop.Position);
            herbIcon=herb.Texture!;
            cutStalks=Tex("tiges-coupees");
            wolfFrames=[Tex("loup-stand"),Tex("loup-walk"),Tex("loup-crouch"),Tex("loup-lunge")];
            heroPortrait=GD.Load<Texture2D>("res://assets/porteur-neutral.webp");
            wolfPortrait=Tex("loup-portrait");
            hero=new Sprite2D { Centered=false, Texture=new AtlasTexture {
                Atlas=GD.Load<Texture2D>("res://assets/porteur-walk.png"), Region=new Rect2(0,0,128,128) }};
            wolf=new Sprite2D { Centered=false,Texture=wolfFrames[0],Visible=false };
            world.AddChild(hero);world.AddChild(wolf);
            var glow=SoftLight();
            light=new ClearingLight(glow){ZIndex=-1800,Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
            dust=new ClearingDust(glow){ZIndex=1400,Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
            world.AddChild(light);world.AddChild(dust);
            var ui=new CanvasLayer();AddChild(ui);
            hud=new IntroHud(this){MouseFilter=Control.MouseFilterEnum.Ignore};ui.AddChild(hud);
            veil=new ColorRect{Color=Colors.Black,Size=mapSize,MouseFilter=Control.MouseFilterEnum.Ignore};ui.AddChild(veil);
            heroFoot=heroStart;wolfFoot=wolfStart;cameraFocus=mapSize/2;
            Enter(Beat.FadeIn); Layout();
            if(smoke){ Verify();GetTree().Quit(); }
        }
        catch(Exception ex){ GD.PushError(ex.ToString());GetTree().Quit(1); }
    }

    void Enter(Beat next)
    {
        beat=next;elapsed=0;dialogueTime=0;said=false;line="";speaker="";
        moving=false;heroLift=wolfLift=0;
        observed.Add(beat.ToString());
        switch(beat)
        {
            case Beat.FirstLine: Say(NativeProfile.DisplayName,"J’étais persuadé d’avoir vu des herbes médicinales à cet endroit.");break;
            case Beat.MemoryLine: Say(NativeProfile.DisplayName,"Je crois me souvenir que c’était par ici.");break;
            case Beat.RevealHerb: herb.Show();break;
            case Beat.PickLine: Say(NativeProfile.DisplayName,"Ah, je savais bien que je ne m’étais pas trompé !");break;
            case Beat.WolfEnter: wolfVisible=true;wolf.Show();break;
            case Beat.Growl: Say("Loup","Grrr ! grrr !");break;
            case Beat.WoundedLine: Say(NativeProfile.DisplayName,"Ce loup semble blessé…");break;
            case Beat.Handoff:
                if(handoff)throw new InvalidOperationException("Combat déclenché deux fois.");
                handoff=true;EmitSignal(SignalName.CombatRequested);
                if(!smoke && EncounterScene is not null)GetTree().ChangeSceneToPacked(EncounterScene);
                else if(!smoke && !auto)
                {
                    veil.Color=new Color(0,0,0,.72f);
                    veil.Hide();
                }
                break;
        }
    }
    void Say(string who,string text){speaker=who;line=text; dialogueTime=0;}
    bool InDialogue=>line.Length!=0;
    int VisibleCharacters=>said?line.Length:Math.Min(line.Length,(int)(dialogueTime*29));
    void Advance()
    {
        if(!InDialogue)return;
        if(!said && VisibleCharacters<line.Length){said=true;return;}
        Enter(beat switch{Beat.FirstLine=>Beat.Walk3,Beat.MemoryLine=>Beat.Walk6,Beat.PickLine=>Beat.Listening,
            Beat.Growl=>Beat.Hesitate,Beat.WoundedLine=>Beat.FinalHesitation,_=>throw new InvalidOperationException()});
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.Keycode==Key.Escape){GetTree().ChangeSceneToFile(NativeProfile.MenuScene);return;}
            if(k.Keycode is Key.E or Key.Enter or Key.Space)Advance();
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
            if(auto && dialogueTime>=line.Length/29f+2.35f){said=true;Advance();}
            return;
        }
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
                    collected=true;herb.Texture=cutStalks;
                    var size=cutStalks.GetSize();var width=52f;
                    herb.Scale=Vector2.One*(width/size.X);
                    herb.Position=new Vector2(890-width/2,388-size.Y*herb.Scale.Y);
                    decorOrigins[herb]=herb.Position;
                }
                if(U(1.75f)>=1)Enter(Beat.InspectPicked);break;
            case Beat.InspectPicked:direction=0;heroFlip=false;if(elapsed>=.95f)Enter(Beat.PickLine);break;
            case Beat.Listening:Face(elapsed<.7f?new Vector2(0,-1):new Vector2(-1,-.25f));if(elapsed>=1.4f)Enter(Beat.WolfEnter);break;
            case Beat.WolfEnter:
                wolfFoot=wolfStart.Lerp(wolfStop,U(2.05f));
                wolfPose=(int)(elapsed*5)%2;
                if(U(2.05f)>=1){wolfPose=0;wolfFoot=wolfStop;Face(wolfFoot-heroFoot);Enter(Beat.Recoil);}break;
            case Beat.Recoil:Step(herbStand,recoilStop,.66f,Beat.StandOff,false,25);break;
            case Beat.StandOff:Face(wolfFoot-heroFoot);if(elapsed>=1.3f)Enter(Beat.Growl);break;
            case Beat.Hesitate:if(elapsed>=.9f)Enter(Beat.ApproachWolf);break;
            case Beat.ApproachWolf:Step(recoilStop,cautiousStop,1.2f,Beat.InspectWolf);break;
            case Beat.InspectWolf:if(elapsed>=1.1f)Enter(Beat.WoundedLine);break;
            case Beat.FinalHesitation:if(elapsed>=1.25f)Enter(Beat.FinalStep);break;
            case Beat.FinalStep:Step(cautiousStop,finalStop,1.05f,Beat.Crouch);break;
            case Beat.Crouch:wolfPose=2;if(elapsed>=.95f)Enter(Beat.Lunge);break;
            case Beat.Lunge:
                wolfPose=3;wolfFoot=wolfStop.Lerp(finalStop-new Vector2(27,0),U(.42f));
                wolfLift=38*Mathf.Sin(U(.42f)*Mathf.Pi);
                if(U(.42f)>=1)Enter(Beat.FadeOut);break;
            case Beat.FadeOut:
                veil.Color=new Color(0,0,0,Smooth(U(.7f)));
                if(U(.7f)>=1)Enter(Beat.Handoff);break;
        }
    }
    void Layout()
    {
        world.Scale=Vector2.One*zoom;
        world.Position=new(Mathf.Clamp(mapSize.X/2-cameraFocus.X*zoom,mapSize.X*(1-zoom),0),
            Mathf.Clamp(mapSize.Y/2-cameraFocus.Y*zoom,mapSize.Y*(1-zoom),0));
        float close=Mathf.Clamp((zoom-1)/.48f,0,1);
        var pan=(heroFoot-mapSize/2)/mapSize;
        foreach(var (sprite,origin) in decorOrigins)
        {
            float drift=sprite.GetMeta("parallax").AsSingle();
            sprite.Position=origin-pan*mapSize*drift*(1-close);
        }
        var a=(AtlasTexture)hero.Texture!;
        a.Region=new Rect2((moving?(int)(stride/3.5f)%16+1:0)*128,direction*128,128,128);
        float size=mapSize.X*.09f;
        float perspective=Mathf.Lerp(.8f+.3f*Mathf.Clamp((heroFoot.Y-300)/555,0,1),1,close);
        hero.Scale=new Vector2(size*perspective/128,size/128);
        hero.Position=heroFoot-new Vector2(size*perspective*.5f,size*114f/128+heroLift);
        hero.FlipH=heroFlip;hero.ZIndex=(int)heroFoot.Y+1;
        wolf.Texture=wolfFrames[wolfPose];wolf.Visible=wolfVisible;
        wolf.Scale=Vector2.One*.31f;var ws=wolf.Texture.GetSize()*wolf.Scale;
        wolf.Position=wolfFoot-new Vector2(ws.X*.5f,ws.Y+wolfLift);wolf.ZIndex=(int)wolfFoot.Y+2;
        light.Time=atmosphereTime;dust.Time=atmosphereTime;
        light.QueueRedraw();dust.QueueRedraw();hud.QueueRedraw();
    }
    public override void _Process(double delta)
    {
        if(hero is null||smoke)return;
        Tick((float)Math.Min(delta,.05));Layout();
    }
    void Verify()
    {
        int count=0;CombatRequested+=()=>count++;
        if(herb.Visible||wolf.Visible)throw new Exception("Le loup et l'herbe doivent commencer cachés.");
        int dialogueCount=0;bool remembered=false;
        for(int i=0;i<2000&&!handoff;i++)
        {
            Tick(.05f);Layout();
            if(InDialogue)
            {
                var old=beat;
                if(old==Beat.MemoryLine){remembered=line=="Je crois me souvenir que c’était par ici." && !herb.Visible && zoom==1;}
                Advance();if(beat!=old)throw new Exception("Le premier appui doit révéler le texte.");
                Advance();dialogueCount++;
            }
        }
        if(!handoff||count!=1||!collected||dialogueCount!=5||!remembered||!wolfVisible||observed.Count!=Enum.GetValues<Beat>().Length)
            throw new Exception($"Séquence incomplète : {string.Join(",",observed)}; dialogues {dialogueCount}, combat {count}");
        if(heroFoot!=finalStop||wolfFoot.DistanceTo(finalStop)>30||zoom!=1.48f)
            throw new Exception("Position finale ou caméra incohérente.");
        Tick(1); if(count!=1)throw new Exception("Combat redemandé.");
        GD.Print("CLEARING_INTRO_SMOKE_OK : 16 couches, 5 dialogues à double validation, cueillette, loup, signal combat unique");
    }
    static Texture2D SoftLight()
    {
        const int n=64;
        var im=Image.CreateEmpty(n,n,false,Image.Format.Rgba8);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            var d=new Vector2((x+0.5f)/n*2-1,(y+0.5f)/n*2-1).Length();
            float a=Mathf.Pow(Mathf.Max(0,1-d*d),3);
            im.SetPixel(x,y,new Color(1,1,1,a));
        }
        return ImageTexture.CreateFromImage(im);
    }
    private sealed partial class ClearingLight(Texture2D glow):Node2D
    {
        public float Time {get;set;}
        public override void _Draw()
        {
            // Light is painted into the scene; these discreet pools only breathe on top of it.
            float a=.052f+.012f*Mathf.Sin(Time*.5f);
            DrawTextureRect(glow,new Rect2(1030,290,590,300),false,new Color(1,.63f,.24f,a));
            DrawTextureRect(glow,new Rect2(410,485,720,235),false,new Color(1,.54f,.20f,a*.8f));
            DrawTextureRect(glow,new Rect2(920,675,560,185),false,new Color(1,.60f,.25f,a*.65f));
        }
    }
    private sealed partial class ClearingDust(Texture2D glow):Node2D
    {
        readonly record struct Mote(Vector2 Origin,float Phase,float Size,float Speed);
        readonly Mote[] motes = MakeMotes();
        public float Time {get;set;}
        static Mote[] MakeMotes()
        {
            var random=new Random(731);
            return Enumerable.Range(0,40).Select(i=>{
                float x=(float)random.NextDouble()*1180+355;
                float y=(float)random.NextDouble()*590+175;
                // Dust is more abundant in the diagonal rays, not in every dark recess.
                return new Mote(new Vector2(x,y),(float)random.NextDouble()*Mathf.Tau,
                    2.8f+(float)random.NextDouble()*4.6f,.22f+(float)random.NextDouble()*.4f);
            }).ToArray();
        }
        public override void _Draw()
        {
            foreach(var m in motes)
            {
                var t=Time*m.Speed+m.Phase;
                var pos=m.Origin+new Vector2(18*Mathf.Sin(t),12*Mathf.Cos(t*.7f));
                float a=(.12f+.19f*Mathf.Pow(.5f+.5f*Mathf.Sin(t*1.6f),2));
                DrawTextureRect(glow,new Rect2(pos-Vector2.One*(m.Size/2),Vector2.One*m.Size),false,
                    new Color(1,.71f,.35f,a));
            }
        }
    }
    private sealed partial class IntroHud(ClearingIntro scene):Control
    {
        public override void _Draw()
        {
            if(scene.handoff && !scene.auto && scene.EncounterScene is null)
            {
                NativeUi.DrawPanel(this,new Rect2(535,390,602,145));
                DrawString(ThemeDB.FallbackFont,new Vector2(567,442),"Fin de la cinématique · combat à raccorder",HorizontalAlignment.Left,-1,22,NativeUi.Gold);
                DrawString(ThemeDB.FallbackFont,new Vector2(567,485),"Échap : retour au menu",HorizontalAlignment.Left,-1,19,NativeUi.Text);
                return;
            }
            if(scene.beat is Beat.RevealHerb or Beat.Notice or Beat.ApproachHerb)
            {
                var pos=scene.world.Position+scene.heroFoot*scene.zoom;
                if(scene.beat==Beat.Notice)DrawString(ThemeDB.FallbackFont,pos-new Vector2(12,150*scene.zoom),"!",HorizontalAlignment.Left,-1,43,NativeUi.Gold);
                var hp=scene.world.Position+new Vector2(890,388)*scene.zoom;
                // Floating transparent herb silhouette: no panel, no background and no opaque badge.
                float pulse=2*Mathf.Sin(scene.atmosphereTime*2.2f);
                DrawTextureRect(scene.herbIcon,new Rect2(hp-new Vector2(23,115+pulse),46,46),false);
            }
            if(!scene.InDialogue)return;
            var portrait=scene.speaker=="Loup"?scene.wolfPortrait:scene.heroPortrait;
            NativeUi.DrawConversation(this,new Rect2(365,755,942,145),scene.speaker,
                scene.line[..scene.VisibleCharacters],"E / clic · continuer",portrait);
        }
    }
}
