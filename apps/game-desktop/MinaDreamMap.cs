using Godot;

// Approved painted platform: movement is constrained to its upper stone face.
// The dream has no world inventory / weather / map access.
internal sealed partial class MinaDreamMap : Node2D
{
    internal static readonly Vector2 Extent=new(1672,941),Spawn=new(835,784),EyeFoot=new(845,552);
    static readonly Vector2[] Surface=[new(115,535),new(246,430),new(437,360),new(606,302),
        new(870,295),new(1120,318),new(1368,406),new(1495,520),new(1444,627),new(1287,723),
        new(1088,791),new(820,855),new(558,802),new(347,752),new(201,675)];
    static readonly Vector2[] RockMask=[new(56,526),new(196,407),new(418,331),new(625,267),new(850,260),
        new(1109,283),new(1330,354),new(1433,397),new(1560,522),new(1562,615),new(1450,739),
        new(1370,815),new(1110,884),new(861,939),new(548,900),new(326,824),new(165,737),new(55,600)];
    readonly bool reduced;
    readonly Action beginBattle;
    readonly Queue<Vector2> path=new();
    Node2D[] layers=[];
    Sprite2D mina=null!,eye=null!,shadow=null!,eyeShadow=null!,glow=null!;
    MinaDreamSky sky=null!;
    Node2D farDust=null!,nearDust=null!,lightMotifs=null!;
    Texture2D plate=null!;
    Texture2D eyeArt=null!;
    Texture2D radial=null!;
    PicturalCharacterLight lighting=null!;
    CampGrid grid=null!;
    Label prompt=null!;
    ColorRect fade=null!;
    float clock,stride,fadeTime;
    int row=3;bool flip,approach,battleStarted,duelFinished;
    internal Vector2 Foot {get;private set;}=Spawn;
    internal bool DuelFinished=>duelFinished;
    internal bool NearEye=>InteractionApproach.Reaches(Foot,EyeFoot,p=>Geometry2D.IsPointInPolygon(p,Surface));
    internal int LayerCount=>layers.Length;
    internal float ColossusClock=>clock;
    internal MinaDreamMap(bool reduced,bool afterDuel,Action beginBattle)
    {this.reduced=reduced;duelFinished=afterDuel;this.beginBattle=beginBattle;if(afterDuel)Foot=EyeFoot+new Vector2(0,115);}
    internal static bool Walkable(Vector2 p)=>Geometry2D.IsPointInPolygon(p,Surface)&&p.DistanceTo(EyeFoot)>36;
    public override void _Ready()
    {
        plate=GD.Load<Texture2D>("res://assets/mina-dream/platform.png");
        eyeArt=GD.Load<Texture2D>("res://assets/hall-pixel/dream-eye.webp");lighting=new(plate);
        layers=Enumerable.Range(0,16).Select(i=>new Node2D{Name=$"DreamLayer{i:00}",ZIndex=i*10}).ToArray();
        foreach(var layer in layers)AddChild(layer);
        layers[0].AddChild(new Sprite2D{Texture=plate,Centered=false,Scale=Extent/plate.GetSize()});
        sky=new MinaDreamSky(this);
        layers[2].AddChild(new Sprite2D{Texture=sky.Texture,Centered=false});
        farDust=new Node2D();layers[3].AddChild(farDust);farDust.Draw+=()=>DrawMotes(farDust,false);
        // The complete stone silhouette occludes any distant limbs crossing its edge.
        var rock=new Polygon2D{Polygon=RockMask,Texture=plate,UV=RockMask.Select(v=>v*plate.GetSize()/Extent).ToArray()};
        layers[4].AddChild(rock);
        radial=Radial();
        glow=new Sprite2D{Texture=radial,Position=EyeFoot,Scale=new(3.2f,1.1f),Modulate=new Color(1,.57f,.23f,.16f)};
        glow.Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add};layers[6].AddChild(glow);
        shadow=new Sprite2D{Texture=radial,Scale=new(.32f,.11f),Modulate=new Color(.025f,.012f,.04f,.6f)};layers[7].AddChild(shadow);
        eyeShadow=new Sprite2D{Texture=radial,Position=EyeFoot,Scale=new(.55f,.13f),Modulate=new Color(.035f,.015f,.055f,.48f)};layers[7].AddChild(eyeShadow);
        eye=new Sprite2D{Centered=false,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,
            Texture=new AtlasTexture{Atlas=eyeArt,Region=BattleCharsets.Cell(0),FilterClip=true}};
        eye.Scale=Vector2.One*(208f/BattleCharsets.Heights["dream-eye"]);
        eye.Position=EyeOrigin();layers[8].AddChild(eye);
        mina=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("mina")),Region=new(0,0,128,128)}};ExplorationCharsets.Configure(mina);layers[8].AddChild(mina);
        layers[8].YSortEnabled=true;
        lightMotifs=new Node2D();layers[12].AddChild(lightMotifs);lightMotifs.Draw+=()=>{if(!reduced){float k=.06f+.03f*Mathf.Sin(clock*.84f);lightMotifs.DrawTextureRect(radial,new Rect2(EyeFoot-new Vector2(232,108),new(464,216)),false,new Color(.92f,.52f,.95f,k));}};
        nearDust=new Node2D();layers[14].AddChild(nearDust);nearDust.Draw+=()=>DrawMotes(nearDust,true);
        prompt=new Label{Position=new(Extent.X/2-220,Extent.Y-85),Size=new(440,34),HorizontalAlignment=HorizontalAlignment.Center,
            Text="E · Parler",Visible=false};prompt.AddThemeFontSizeOverride("font_size",22);prompt.AddThemeColorOverride("font_color",new Color("ffe6be"));prompt.AddThemeColorOverride("font_outline_color",new Color("191124"));prompt.AddThemeConstantOverride("outline_size",6);layers[15].AddChild(prompt);
        fade=new ColorRect{Color=Colors.Black,Size=Extent,MouseFilter=Control.MouseFilterEnum.Ignore};layers[15].AddChild(fade);
        const int unit=10,cols=168,rows=95;grid=new CampGrid(cols,rows,unit,Enumerable.Range(0,cols*rows).Select(i=>Walkable(new(i%cols*unit,i/cols*unit))).ToArray(),Walkable);
        Render(false);
    }
    static Texture2D Radial()=>new GradientTexture2D{Width=128,Height=128,Fill=GradientTexture2D.FillEnum.Radial,
        FillFrom=Vector2.One*.5f,FillTo=new(1,.5f),Gradient=new Gradient{Offsets=[0,.45f,1],Colors=[Colors.White,new Color(1,1,1,.48f),Colors.Transparent]}};
    void DrawMotes(Node2D node,bool near)
    {
        int count=near?35:46;float t=reduced?0:clock;
        for(int i=0;i<count;i++)
        {
            var point=new Vector2((i*137.51f+Mathf.Sin(t*.23f+i)*26)%1630+20,(i*71.37f+(near?440:32)+Mathf.Sin(t*.31f+i*1.7f)*35)% (near?860:385));
            if(near&&point.Y<325)point.Y+=325;
            float alpha=(near?.25f:.31f)*(.5f+.5f*Mathf.Sin(t*.7f+i*2.7f));
            node.DrawCircle(point,.7f+(i%3)*.65f,new Color(near?1:.73f,.64f,1,alpha));
        }
    }
    Vector2 EyeOrigin()=>EyeFoot-new Vector2(0,20)-new Vector2(96,132)*eye.Scale;
    void Render(bool walking)
    {
        ExplorationCharsets.Place(mina,Foot,124,row,ExplorationCharsets.Frame(stride,walking),flip);
        mina.Modulate=lighting.Tint(Foot/Extent);
        ((AtlasTexture)eye.Texture).Region=BattleCharsets.Cell(reduced?0:BattleCharsets.Idle("dream-eye",clock));
        // Sort by ground anchor rather than the hovering eye's center.
        mina.ZIndex=Foot.Y>EyeFoot.Y?2:0;eye.ZIndex=1;shadow.Position=Foot;
        prompt.Visible=!duelFinished&&!battleStarted&&NearEye&&fadeTime>=1;
        glow.Modulate=new Color(1,.64f,.30f,reduced?.12f:.12f+.025f*Mathf.Sin(clock*1.5f));
    }
    internal void Tick(float dt,bool readInput)
    {
        clock+=dt;fadeTime+=dt;
        sky.Tick(clock,reduced);farDust.QueueRedraw();nearDust.QueueRedraw();lightMotifs.QueueRedraw();
        fade.Color=new Color(0,0,0,1-Mathf.SmoothStep(0,1,fadeTime));
        if(battleStarted)return;
        var before=Foot;var d=readInput&&fadeTime>=1?ExplorationMovement.Direction():Vector2.Zero;
        if(d!=Vector2.Zero){path.Clear();approach=false;Foot=ExplorationMovement.Move(Foot,d,150*dt,Walkable);}
        else Foot=ExplorationMovement.Follow(Foot,path,150*dt,Walkable,out _);
        var moved=Foot-before;
        if(moved.LengthSquared()>.001f){stride+=moved.Length();row=new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(moved.X),moved.Y)*4/Mathf.Pi)];flip=moved.X<0;}
        Render(moved.LengthSquared()>.001f);
        if(approach&&NearEye)Interact();
    }
    void Interact()
    {
        if(battleStarted||duelFinished||!NearEye||fadeTime<1)return;
        path.Clear();approach=false;row=3;flip=false;Render(false);battleStarted=true;beginBattle();
    }
    internal bool InputEvent(InputEvent e)
    {
        if(battleStarted)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.E or Key.Enter){Interact();return true;}
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;approach=false;
            bool target=!duelFinished&&new Rect2(EyeFoot-new Vector2(105,235),new(210,260)).HasPoint(at);
            if(target&&NearEye){Interact();return true;}
            if(target){at=EyeFoot+(Foot-EyeFoot).Normalized()*75;approach=true;}
            if(!Walkable(at))return true;
            var route=grid.Path(Foot,at);if(route.Length==0){approach=false;return true;}
            path.Clear();foreach(var step in route)path.Enqueue(step);return true;
        }
        return true;
    }
    internal void ApproachMinaAfterDuel(float progress)
    {
        if(!duelFinished)return;
        // The eye glides while Mina remains motionless. Her footsteps never play.
        eye.Position=EyeOrigin()+Vector2.Down*(72*Mathf.Clamp(progress,0,1));
        eye.ZIndex=mina.ZIndex+1;
    }
    internal void ReturnFromDuel()
    {
        battleStarted=false;duelFinished=true;approach=false;path.Clear();fadeTime=0;
        Foot=EyeFoot+new Vector2(0,115);Render(false);Show();
    }
}
