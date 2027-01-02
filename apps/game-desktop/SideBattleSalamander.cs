using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    // One coherent painted cone, eight artist frames from the dedicated atlas.
    // The existing growth, contact and fading envelope remains unchanged.
    internal const string SalamanderBreathAtlas="combat-fx/png/salamander-breath-painted.png";
    private const int BreathCellWidth=768, BreathCellHeight=256;
    internal static Rect2 SalamanderBreathCell(int index)=>new((index%2)*BreathCellWidth,(index/2)*BreathCellHeight,BreathCellWidth,BreathCellHeight);

    void DrawSalamanderBreath()
    {
        if(cue is null||!frames.TryGetValue(cue.ActorId,out var source))return;
        var targets=cue.Impacts.Where(i=>i.CombatantId!=cue.ActorId&&frames.ContainsKey(i.CombatantId))
            .Select(i=>frames[i.CombatantId].Bounds.GetCenter()).ToArray();
        if(targets.Length==0)return;
        var mouth=new Vector2(source.Bounds.Position.X+source.Bounds.Size.X*.12f,
            source.Bounds.Position.Y+source.Bounds.Size.Y*.52f)+Offset(cue.ActorId);
        float time=reduced?.83f:ActionClock;
        float reach=Mathf.SmoothStep(0,.92f,time);
        float taper=1-Mathf.SmoothStep(1.03f,1.8f,time);
        if(taper<=0||reach<=.001f)return;
        float far=targets.Min(target=>target.X)-35;
        float top=targets.Min(target=>target.Y)-24,bottom=targets.Max(target=>target.Y)+30;
        var axis=new Vector2(far,(top+bottom)*.5f)-mouth;
        float length=axis.Length()*reach/.93f;
        float height=Mathf.Lerp(18,Math.Max(116,(bottom-top+116)*.75f),Mathf.Sqrt(reach));
        // The narrow painted tip is at (745,142) in every 768x256 cell.
        var pivot=new Vector2(745f/BreathCellWidth,142f/BreathCellHeight);
        var size=new Vector2(length,height);
        var dest=new Rect2(-size*pivot,size);
        // Interpolate neighbouring hand-painted frames without changing the
        // footprint or anchoring. Each cell has natural translucent ink edges.
        float sample=reduced?3f:time*10f;
        int a=(int)Mathf.Floor(sample)%8,b=(a+1)%8;
        float mix=sample-Mathf.Floor(sample);
        var atlas=Tex(SalamanderBreathAtlas);
        DrawSetTransformMatrix(cameraPose*new Transform2D(axis.Angle()-Mathf.Pi,mouth));
        DrawTextureRectRegion(atlas,dest,SalamanderBreathCell(a),new Color(1f,.96f,.91f,taper*(1-mix)));
        if(mix>.001f)
            DrawTextureRectRegion(atlas,dest,SalamanderBreathCell(b),new Color(1f,.96f,.91f,taper*mix));
        WorldTransform();
    }

    ColorRect? heatWave;
    ShaderMaterial? heatMaterial;
    void UpdateSalamanderHeat()
    {
        if(phase!="action"||elapsed>=motionDuration||cue?.SkillKey!=PrologueEnemySkills.BurningAura||!frames.TryGetValue(cue.ActorId,out var source))
        {
            heatWave?.Hide();return;
        }
        if(heatWave==null)
        {
            var shader=new Shader{Code="""
                shader_type canvas_item;
                uniform sampler2D scene_tex : hint_screen_texture, repeat_disable, filter_linear;
                uniform float progress=0.0;
                uniform float strength=1.0;
                void fragment(){
                    float front=1.10-progress*1.35;
                    float dist=abs(UV.x-front);
                    float band=exp(-dist*dist*45.0);
                    float edge=smoothstep(0.0,0.12,UV.y)*(1.0-smoothstep(0.82,1.0,UV.y));
                    float fade=smoothstep(0.0,0.12,progress)*(1.0-smoothstep(0.84,1.0,progress));
                    float p=band*edge*fade*strength;
                    vec2 offset=vec2(sin(UV.y*42.0-progress*27.0),sin(UV.x*31.0+UV.y*24.0-progress*33.0))*vec2(0.0045,0.0025)*p;
                    vec3 scene=texture(scene_tex,SCREEN_UV+offset).rgb;
                    COLOR=vec4(scene+vec3(0.038,0.009,0.0)*p,1.0);
                }
                """};
            heatMaterial=new ShaderMaterial{Shader=shader};
            heatWave=new ColorRect{Name="SalamanderHeatWave",MouseFilter=MouseFilterEnum.Ignore,Material=heatMaterial,
                Color=Colors.White,Position=new Vector2(40,255),Size=new Vector2(Canvas.X-80,480)};
            AddChild(heatWave);
        }
        heatWave.Show();
        heatMaterial!.SetShaderParameter("progress",reduced?.5f:Mathf.Clamp(elapsed/Math.Max(.01f,motionDuration),0,1));
        heatMaterial.SetShaderParameter("strength",reduced?.30f:1f);
    }
}
