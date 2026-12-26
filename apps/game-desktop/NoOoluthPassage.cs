using Godot;
using static Godot.Mathf;

public partial class NoOoluth
{
    // One ambient encounter per visit to the scene. The story is free to listen
    // without treating the eye on this animal as the entity from the prologue.
    [Signal] public delegate void PassagePhaseEventHandler(string phase);
    NoOoluthColossus? colossus;
    bool witnessed;
    void AdvancePassage(float dt)
    {
        if(!terrain.PlayableById.TryGetValue(BasinId,out var basin))return;
        Vector2 local=(Foot-BasinOrigin)/BasinScale;
        bool calm=basin.ClimateKey=="calm"&&basin.Bounds.HasPoint(Foot);
        if(colossus!=null&&!calm)
        {
            EndPassage("interrompu");
            return;
        }
        if(!witnessed&&calm&&CanExplore&&dt>0&&pendingClimate==null&&
           local.X is >=410 and <=1230 && local.Y>=605 && basin.Can(Foot,Height))
        {
            witnessed=true;
            colossus=new(){Name="SurvolDuBassin",Position=BasinOrigin,Scale=BasinScale};
            world.AddChild(colossus);
            colossus.Setup(scenery.Ecology.Catalog.Atlases["veloceres"],reduced);
            EmitSignal(SignalName.PassagePhase,"approche");
        }
        if(colossus==null)return;
        float start=colossus.Seconds;
        colossus.Advance(CanExplore?dt:0,local,!CanExplore);
        scenery.PassageEffects(colossus.Seconds,colossus.EyeCenter,colossus.Shell);
        foreach(var cue in Cues)
            if(start<cue.at&&colossus.Seconds>=cue.at)EmitSignal(SignalName.PassagePhase,cue.phase);
        if(colossus.Seconds>=56)EndPassage("fin");
    }
    static readonly (float at,string phase)[] Cues=[(4.9f,"envol"),(12.6f,"ombre"),(22.8f,"regard"),(30.2f,"retrait"),(47.5f,"lumiere")];
    void EndPassage(string phase)
    {
        scenery.PassageEffects(-1,Vector2.Zero,null);
        var previous=colossus!;
        colossus=null;
        previous.Visible=false;
        previous.QueueFree();
        EmitSignal(SignalName.PassagePhase,phase);
    }
}

// All positions below use the original 1672 x 941 painted basin. The event is
// parented to the same camera as the walker. No CPU readback or screen copy.
internal partial class NoOoluthColossus:Node2D
{
    const string Folder="res://assets/noooluth-ecology/passage/";
    const int Joints=60;
    const float Magnification=1.96f;
    internal float Seconds {get;private set;}
    internal Vector2 EyeCenter {get;private set;}
    internal Texture2D Shell {get;private set;}=null!;
    Sprite2D body=null!;
    ShaderMaterial skin=null!,shade=null!;
    ShaderMaterial[] tendrils=[];
    AudioStreamPlayer? sound;
    Node2D birds=null!;
    bool quiet;
    readonly record struct Arm(int Texture,float X,float Y,float Length,float Width,float Angle,float Phase,float Curl);
    static readonly Arm[] Limbs=[
        new(1,145,-190,829,115,1.37f,1,2.18f),
        new(3,355,-196,1010,103,1.74f,3,2.12f),
        new(0,-380,-110,909,162,1.27f,2,2.38f),
        new(1,-915,-151,1170,120,1.69f,5,2.27f),
        new(3,-1300,-83,1010,121,1.47f,6,2.1f),
        new(2,-1850,-206,1610,281,2.43f,1.3f,.93f),
        new(1,-2390,-240,1210,132,2.21f,4,.75f),
        new(2,-1000,-143,1490,265,2.6f,.87f,.21f),
        new(1,-585,-85,1430,149,2.08f,1.3f,1.62f)];
    readonly List<(Line2D Line,Vector2[] Points)> arms=[];
    readonly List<(Sprite2D Sprite,AtlasTexture Cell,Sprite2D Shadow)> grazers=[];
    NoOoluthEcology.Atlas atlas=null!;
    readonly Vector2[] silhouettes=new Vector2[5];
    static readonly Color Ink=new(.06f,.085f,.105f,.94f);
    const string Common="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform vec2 walker;
        uniform float strength;
        varying vec2 at;
        void vertex(){ at=(MODEL_MATRIX*vec4(VERTEX,0.,1.)).xy; }
        float clear_view(){
            float d=distance(at,walker-vec2(0.,38.));
            return strength*mix(.14,1.,smoothstep(49.,198.,d));
        }
        """;
    const string ShellShader=Common+"""
        uniform sampler2D iris:source_color,filter_linear,repeat_disable;
        uniform float opened;
        uniform float gaze;
        void fragment(){
            vec4 c=texture(TEXTURE,UV);
            vec2 p=UV*vec2(2172.,724.)-vec2(1678.,458.);
            float edge=1.-pow(abs(p.x/134.),2.);
            if(opened>.001&&edge>0.){
                float y=p.y+p.x*.17-6.*edge+3.;
                float rim=opened*53.*edge-abs(y)+.86*sin(p.x*.22)+.53*sin(p.x*.61);
                vec2 q=vec2((p.x-gaze)*.5,y-4.-p.x*.09)/141.+.5;
                vec3 glass=texture(iris,q).rgb;
                glass=mix(vec3(.029,.05,.063),glass,smoothstep(-2.,17.,rim));
                glass+=vec3(.69,.50,.085)*(1.-smoothstep(0.,3.2,abs(rim)));
                c.rgb=mix(c.rgb,glass,smoothstep(-5.,1.,rim)*smoothstep(0.,.15,opened));
            }
            c.a*=clear_view();
            COLOR=c;
        }
        """;
    const string Eclipse="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform float front;
        uniform vec2 hero;
        uniform float strength;
        varying vec2 pos;
        void vertex(){ pos=VERTEX; }
        void fragment(){
            float d=front+1890.-pos.x-.64*pos.y+39.*sin(pos.y*.023);
            float light=.31*smoothstep(-250.,70.,d)+.47*smoothstep(-15.,260.,d)+.22*smoothstep(170.,480.,d);
            light*=smoothstep(-400.,200.,pos.x-front+3390.-pos.y*.23);
            float lamp=1.-smoothstep(10.,130.,distance(pos,hero));
            COLOR=vec4(mix(vec3(.011,.042,.113),vec3(.55,.29,.076),lamp*.66),light*strength*(.68-lamp*.42));
        }
        """;
    internal void Setup(NoOoluthEcology.Atlas species,bool reduced)
    {
        quiet=reduced;atlas=species;
        Shell=GD.Load<Texture2D>(Folder+"carapace.webp");
        var limbs=GD.Load<Texture2D>(Folder+"bras.webp");
        skin=new(){Shader=new(){Code=ShellShader}};
        skin.SetShaderParameter("iris",GD.Load<Texture2D>(Folder+"iris.webp"));
        var stripShader=new Shader{Code=Common+"""
            uniform vec2 strip;
            void fragment(){
                COLOR=texture(TEXTURE,vec2(UV.x,strip.x+UV.y*strip.y));
                COLOR.a*=clear_view();
            }
            """};
        shade=new(){Shader=new(){Code=Eclipse}};
        AddChild(new Polygon2D{Polygon=[new(-2400,-1600),new(3900,-1600),new(3900,2600),new(-2400,2600)],ZIndex=3200,Material=shade});
        body=new(){Texture=Shell,Centered=false,Scale=Vector2.One*Magnification,Material=skin,ZIndex=3220};
        AddChild(body);
        Rect2[] regions=[new(0,0,1536,323),new(0,334,1536,198),new(0,538,1536,260),new(0,800,1536,224)];
        tendrils=regions.Select(r=>{
            var material=new ShaderMaterial{Shader=stripShader};
            material.SetShaderParameter("strip",new Vector2(r.Position.Y,r.Size.Y)/1024);
            return material;
        }).ToArray();
        for(int i=0;i<Limbs.Length;i++)
        {
            var a=Limbs[i];
            var line=new Line2D{Width=a.Width,Texture=limbs,TextureMode=Line2D.LineTextureMode.Stretch,
                Material=tendrils[a.Texture],ZIndex=i<7?3210:3230};
            arms.Add((line,new Vector2[Joints+1]));AddChild(line);
        }
        birds=new(){ZIndex=3090};birds.Draw+=DrawFlight;AddChild(birds);
        var sheet=GD.Load<Texture2D>(atlas.Texture);
        var shadow=new GradientTexture2D{Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
            Gradient=new Gradient{Colors=[new(.035f,.023f,.015f,.62f),Colors.Transparent]}};
        for(int i=0;i<4;i++)
        {
            var cell=new AtlasTexture{Atlas=sheet,FilterClip=true};
            var s=new Sprite2D{Texture=cell,Centered=false,TextureFilter=TextureFilterEnum.LinearWithMipmaps};
            var sh=new Sprite2D{Texture=shadow};
            AddChild(sh);AddChild(s);grazers.Add((s,cell,sh));
        }
        if(DisplayServer.GetName()!="headless")
        {
            sound=new(){Stream=GD.Load<AudioStream>(Folder+"souffle.ogg"),VolumeDb=-4};
            if(AudioServer.GetBusIndex("Ambiance")>=0)sound.Bus="Ambiance";
            AddChild(sound);sound.Play();
        }
    }
    internal void Advance(float dt,Vector2 hero,bool paused)
    {
        if(sound!=null&&sound.StreamPaused!=paused)sound.StreamPaused=paused;
        if(paused)return;
        float t=Seconds+=dt;
        if(sound!=null&&sound.Playing&&Abs(sound.GetPlaybackPosition()-t)>.28f)sound.Seek(t);
        float x=840+178*(t-26-8.3f*(SmoothStep(19,33,t)-.5f));
        EyeCenter=new(x,145+202*SmoothStep(13,24,t)-230*SmoothStep(29,39,t)+(quiet?0:8*Sin(t*.76f)));
        float strength=SmoothStep(8,12,t)*(1-SmoothStep(51,56,t));
        shade.SetShaderParameter("front",x);shade.SetShaderParameter("hero",hero);
        shade.SetShaderParameter("strength",strength*(quiet?.64f:1));
        body.Position=EyeCenter-new Vector2(1678,458)*Magnification;
        skin.SetShaderParameter("opened",SmoothStep(22.8f,24.6f,t)*(1-SmoothStep(29.3f,30.2f,t)));
        skin.SetShaderParameter("gaze",quiet?0:16*SmoothStep(23,25,t)-30*SmoothStep(26.6f,27.1f,t)+11*SmoothStep(28.7f,30,t));
        var at=ToGlobal(hero);
        skin.SetShaderParameter("walker",at);
        skin.SetShaderParameter("strength",strength);
        foreach(var m in tendrils){m.SetShaderParameter("walker",at);m.SetShaderParameter("strength",strength);}
        for(int i=0;i<arms.Count;i++)
        {
            var (line,points)=arms[i];var arm=Limbs[i];
            line.Visible=strength>0;
            if(!line.Visible)continue;
            points[0]=EyeCenter+new Vector2(arm.X,arm.Y);
            for(int j=1;j<=Joints;j++)
            {
                float u=j/(float)Joints;
                float angle=arm.Angle+u*arm.Curl;
                if(!quiet)angle+=(.3f+.63f*u)*Sin(t*.69f+arm.Phase-u*5.7f)+.21f*u*Sin(t*1.3f-u*11+arm.Phase);
                points[j]=points[j-1]+Vector2.FromAngle(angle)*(arm.Length/Joints);
            }
            line.Points=points;
        }
        birds.Visible=!quiet&&t is >4.9f and <16;
        if(birds.Visible)birds.QueueRedraw();
        for(int i=0;i<grazers.Count;i++)Graze(i,t,hero);
    }
    internal static Vector2 Shore(float x)
    {
        float y=x<1090?759-(x-906)*.18f:x<1310?725.88f-(x-1090)*.198f:
            x<1490?682.32f-(x-1310)*.51f:590.52f-(x-1490)*1.44f;
        return new(x,y);
    }
    void Graze(int i,float t,Vector2 hero)
    {
        var (s,cell,shadow)=grazers[i];
        float run=Max(0,t-6.55f-i*.21f);
        float distance=run*206*SmoothStep(-.2f,.57f,run);
        float x=908+i*118+distance;
        s.Visible=shadow.Visible=x<1540;
        if(!s.Visible)return;
        var at=Shore(x);
        float size=i==1?77:109+i*3;
        var clip=atlas.Clips[run>0?"flight":t<4.2f+i*.17f?"special":"idle"];
        int frame=quiet?0:FloorToInt((run>0?distance/(size*1.25f)*clip.Frames.Length:t*clip.Fps)+i*.72f)%clip.Frames.Length;
        var pose=clip.Frames[frame];
        cell.Region=pose.Rect;s.Scale=Vector2.One*size/atlas.ReferenceWidth;
        s.Position=shadow.Position=at;s.Offset=-pose.Pivot;
        s.ZIndex=NoOoluthScenery.ActorDepth(new(Position+at*Scale,"ground"))+1;
        shadow.ZIndex=s.ZIndex-2;
        shadow.Scale=new Vector2(size*.66f,size*.15f)/shadow.Texture.GetSize();
        float opacity=(1-SmoothStep(1460,1540,x))*SmoothStep(0,.68f,t)*(.48f+.52f*SmoothStep(10,55,at.DistanceTo(hero)));
        s.Modulate=shadow.Modulate=new Color(1,1,1,opacity);
    }
    void DrawFlight()
    {
        for(int i=0;i<84;i++)
        {
            float n=(i*37%83)/83f, q=(i*19%71)/71f;
            float age=Seconds-4.9f-3.1f*n-(i%3)*1.32f;
            if(age<0||age>6)continue;
            var at=new Vector2(365+415*(i%3)+q*310+age*(n-.38f)*286,198+q*156-age*(100+n*87)+27*Sin(q*11+age*3));
            if(i%5==1)at+=new Vector2(130*age,465);
            float wing=7+q*q*19,beat=age*(13+n*9)+i;
            for(int j=-2;j<=2;j++)silhouettes[j+2]=at+new Vector2(j*wing*.5f,
                j==0?0:Abs(j)==1?wing*.48f*Sin(beat+.82f):wing*Sin(beat));
            birds.DrawPolyline(silhouettes,new Color(Ink,SmoothStep(0,.48f,age)*(1-SmoothStep(4,6,age))),wing*.14f,true);
        }
    }
}
