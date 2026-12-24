using Godot;

// Shared narrative gate and scene-local activation. A future authored unlock can
// change the delegate, but the current prologue remains fail-closed.
internal sealed class ExplorationVeil(Func<bool> introduced)
{
    internal bool Unlocked => introduced();
    bool enabled;
    internal bool Active => Unlocked && enabled;
    internal bool Toggle()
    {
        if(!Unlocked){enabled=false;return false;}
        enabled=!enabled;return true;
    }
}

public partial class Camp
{
    ExplorationVeil veil=new(()=>NativeProfile.ArtsIntroduced);
    ColorRect veilOverlay=null!;
    ShaderMaterial veilMaterial=null!;

    void BuildVeilOverlay()
    {
        // Between the world and the UI. The UI never changes colors or loses
        // controls while the Art is active.
        var layer=new CanvasLayer{Layer=1};
        AddChild(layer);
        veilMaterial=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
            uniform vec2 revealed[5];
            uniform float pulse=0.8;
            void fragment() {
                vec2 uv=SCREEN_UV;
                vec3 rgb=texture(screen,uv).rgb;
                float luma=dot(rgb,vec3(0.2126,0.7152,0.0722));
                vec3 muted=mix(rgb,vec3(luma),0.84)*0.84;
                float core=0.0;
                float glow=0.0;
                float aspect=SCREEN_PIXEL_SIZE.y/SCREEN_PIXEL_SIZE.x;
                for(int i=0;i<5;i++){
                    vec2 local=(uv-revealed[i])*vec2(aspect,1.0);
                    float d=length(local);
                    core=max(core,1.0-smoothstep(0.012,0.033,d));
                    glow=max(glow,exp(-d*d/0.00047));
                }
                vec3 gold=vec3(1.,.69,.22);
                vec3 lit=mix(muted,rgb,core);
                COLOR=vec4(clamp(lit+gold*glow*pulse*0.19,0.,1.),1.);
            }
            """}};
        veilOverlay=new ColorRect{Material=veilMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(veilOverlay);
        veilOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    bool VeilVisible=>veil.Active&&!ConversationActive&&dialog==""&&!arrivalInputLocked&&!notebook.IsOpen;
    void ToggleVeil()
    {
        if(!veil.Toggle())return;
        if(!veil.Active&&pending!=null&&pickups.ContainsKey(pending.Id)){route.Clear();pending=null;}
    }
    void LayoutVeil()
    {
        if(veilOverlay==null)return;
        veilOverlay.Visible=VeilVisible;
        if(!veilOverlay.Visible)return;
        var viewport=GetViewportRect().Size;
        Vector2[] positions=pickups.Values.Select(p=>p.Sprite.Visible
            ? p.Sprite.GetGlobalTransformWithCanvas()*(p.Sprite.Texture.GetSize()/2f)/viewport
            : new Vector2(-10,-10)).ToArray();
        veilMaterial.SetShaderParameter("revealed",positions);
        veilMaterial.SetShaderParameter("pulse",reducedTutorialMotion?.65f:.65f+.22f*Mathf.Sin(elapsed*3.2f));
    }
}
