using Godot;

// Scene adapter: time advances only while exploration is actually available.
// Architecture remains authoritative; never recolor collision, UI, fog or
// authored subterranean bioluminescence with a daylight grade.
internal sealed partial class WorldTimePresentation : Node
{
    internal enum Exposure { None, Windowed, Outdoor }
    internal readonly record struct Lamp(Vector2 At,Vector2 Radius);
    readonly Func<bool> free;
    readonly Action save;
    readonly Node2D world;
    readonly Func<Vector2> foot;
    readonly Func<Lamp[]>? fixedLights;
    readonly Action<float>? naturalLight;
    internal Exposure Profile {get;}
    internal ShaderMaterial? Grade{get;private set;}
    ColorRect? filter;
    readonly bool live;
    WorldClock? preview;
    WorldTimePresentation(Node2D world,Exposure exposure,Func<Vector2> foot,Func<bool> free,Action save,
        Func<Lamp[]>? fixedLights,Action<float>? naturalLight,bool live)
    {
        Name="HorlogeDuMonde";this.world=world;Profile=exposure;this.foot=foot;this.free=free;this.save=save;
        this.fixedLights=fixedLights;this.naturalLight=naturalLight;this.live=live;
    }
    // A non-writing developer preview uses the same visual adapter and
    // renderer as real play. The ordinary save state is never changed.
    internal static void Attach(Node owner,Node2D world,Exposure exposure,Func<Vector2> foot,Func<bool> free,Action save,
        Func<Lamp[]>? fixedLights=null,Action<float>? naturalLight=null,bool live=true,Func<CampGrid?>? radarGrid=null,Func<Vector2,bool>? radarExtra=null)
    {
        if(owner.HasNode("HorlogeDuMonde"))throw new InvalidOperationException("Horloge montée deux fois.");
        var node=new WorldTimePresentation(world,exposure,foot,free,save,fixedLights,naturalLight,live);
        var flag=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--world-time=",StringComparison.Ordinal));
        if(flag!=null)
        {
            var fields=flag.Split('=',2)[1].Split(':');
            if(fields.Length!=2||!int.TryParse(fields[0],out int hours)||!int.TryParse(fields[1],out int minutes)||
                hours is <0 or >23||minutes is <0 or >59)throw new InvalidDataException("Aperçu horaire : --world-time=22:00.");
            node.preview=new();node.preview.Set(1,((hours*60+minutes+1080)%1440)*WorldClock.DaySeconds/1440);
        }
        owner.AddChild(node);
        if(radarGrid!=null)
        {
            var layer=new CanvasLayer{Name="HorizonRadarLayer",Layer=7};node.AddChild(layer);
            layer.AddChild(new HorizonLocalRadar(radarGrid,foot,free,()=> (node.preview??NativeProfile.WorldTime).Elapsed,radarExtra,PrologueMiniMapArt.For(owner)));
        }
    }
    internal static Lamp[] Lamps(TempleAtriumScenery scenery)=>scenery.Pieces.Where(p=>p.Group=="luminaires"&&p.Sprite.Visible)
        .Select(p=>new Lamp(p.Foot-new Vector2(0,p.Size.Y*.55f),new(175,120))).Take(8).ToArray();
    public override void _Ready()
    {
        if(Profile!=Exposure.None)
        {
            Grade=new ShaderMaterial{Shader=GD.Load<Shader>("res://WorldDayNight.gdshader")};
            Grade.SetShaderParameter("exposure",Profile==Exposure.Outdoor?1f:.94f);
            Grade.SetShaderParameter("natural_sun",1f);
            var layer=new CanvasLayer{Name="GlacisJourNuit",Layer=1};AddChild(layer);
            filter=new ColorRect{Name="LumiereDuMonde",Color=Colors.White,Material=Grade,MouseFilter=Control.MouseFilterEnum.Ignore};
            layer.AddChild(filter);filter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        Refresh();
    }
    public override void _Process(double delta)
    {
        if(live&&preview==null&&!NativePrologueSave.SuppressWrites&&free())Tick((float)Math.Min(delta,.25));
        else Refresh();
    }
    internal void Tick(float dt)
    {
        if(!free())return;
        var clock=NativeProfile.WorldTime;
        int day=clock.Day,hour=(int)(clock.Elapsed/WorldClock.HourSeconds);clock.Advance(dt);
        // Keep one periodic checkpoint even when the player stands still.
        if(day!=clock.Day||hour!=(int)(clock.Elapsed/WorldClock.HourSeconds))save();
        Refresh();
    }
    internal void Refresh()
    {
        var clock=preview??NativeProfile.WorldTime;
        float elapsed=clock.Elapsed;
        naturalLight?.Invoke(WorldClock.NaturalLight(elapsed));
        if(Grade!=null&&filter!=null)
        {
            var viewport=GetViewport().GetVisibleRect().Size;
            if(viewport.X<=0||viewport.Y<=0)return;
            var transform=world.GetGlobalTransformWithCanvas();
            Vector2 uv(Vector2 at)=>transform*at/viewport;
            Vector2 radius(Vector2 value)=>value*transform.Scale.Abs()/viewport;
            Grade.SetShaderParameter("night_amount",WorldClock.Night(elapsed));
            Grade.SetShaderParameter("dawn",WorldClock.Dawn(elapsed));
            Grade.SetShaderParameter("dusk",WorldClock.Dusk(elapsed));
            Grade.SetShaderParameter("darkness",0f);
            // At full daylight no costly screen read or local-light sort is
            // needed. Keep the shader uniforms current for the next dusk.
            filter.Visible=WorldClock.Night(elapsed)>.001f||WorldClock.Dawn(elapsed)>.001f||WorldClock.Dusk(elapsed)>.001f;
            if(!filter.Visible)return;
            Grade.SetShaderParameter("lantern",uv(foot()+new Vector2(20,-36)));
            Grade.SetShaderParameter("light_radius",radius(new(245,180)));
            var sources=fixedLights?.Invoke()??[];
            var locals=new Vector4[8];
            int count=Math.Min(sources.Length,locals.Length);
            for(int i=0;i<count;i++)
            {
                var a=uv(sources[i].At);var r=radius(sources[i].Radius);
                locals[i]=new Vector4(a.X,a.Y,r.X,r.Y);
            }
            Grade.SetShaderParameter("local_count",count);
            Grade.SetShaderParameter("local_sources",locals);
        }
    }
}
