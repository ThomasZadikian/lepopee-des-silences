using Godot;

// Shared narrative gate and scene-local activation. A future authored unlock can
// change the delegate, but the current prologue remains fail-closed.
internal sealed class ExplorationVeil(Func<bool> introduced, Func<NativePrologueInventory>? inventory=null)
{
    // The painted oblique ground projects a circular physical reach to an
    // ellipse in map coordinates. These radii are shared by rendering and rules.
    internal static readonly Vector2 GroundRadius=new(228f,122f);
    internal static bool Contains(Vector2 foot,Vector2 target)
        => ((target-foot)/GroundRadius).LengthSquared()<=1f;
    internal bool Unlocked => introduced();
    NativePrologueInventory Inventory=>inventory?.Invoke()??NativeProfile.Inventory;
    bool enabled;
    double paidTime;
    internal bool Active => Unlocked && enabled;
    internal bool Toggle()
    {
        if(enabled){enabled=false;paidTime=0;return true;}
        if(!Unlocked||!Inventory.TrySpendVeilPoint())return false;
        enabled=true;paidTime=.2;return true;
    }
    // Pay a point for each fifth of a second of visible use; even a quick
    // toggle cannot reveal hidden items for free. Menus suspend use.
    internal bool Advance(double seconds)
    {
        if(!Active||seconds<=0)return false;
        paidTime-=seconds;
        while(paidTime< -1e-8)
        {
            if(!Inventory.TrySpendVeilPoint()){enabled=false;paidTime=0;return true;}
            paidTime+=.2;
        }
        if(paidTime<=1e-8&&Inventory.Mana==0){enabled=false;paidTime=0;return true;}
        return false;
    }

}

public partial class Camp
{
    ExplorationVeil veil=new(()=>NativeProfile.ArtsIntroduced);
    ColorRect veilOverlay=null!;
    ShaderMaterial veilMaterial=null!,veilGroundMaterial=null!;
    Sprite2D veilGround=null!;
    const float GroundMargin=1.12f;
    static Vector2 VeilGroundSize=>ExplorationVeil.GroundRadius*(2*GroundMargin);

    void BuildVeilOverlay()
    {
        // A projected ground lavis, above the painted floor but strictly
        // beneath both the actors and solid scenery. It never follows their Z.
        var flat=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);flat.Fill(Colors.White);
        veilGround=ImageSprite(ImageTexture.CreateFromImage(flat),Vector2.Zero,VeilGroundSize,-2101);
        veilGroundMaterial=ExplorationVeilMaterials.Ground();
        veilGround.Material=veilGroundMaterial;veilGround.Hide();

        // Between the world and the UI. The UI never changes colors or loses
        // controls while the Art is active.
        var layer=new CanvasLayer{Layer=1};
        AddChild(layer);
        veilMaterial=ExplorationVeilMaterials.Overlay();
        veilOverlay=new ColorRect{Material=veilMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(veilOverlay);
        veilOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    bool VeilVisible=>veil.Active&&!ConversationActive&&dialog==""&&!arrivalInputLocked&&!notebook.IsOpen&&quickCampArts?.IsOpen!=true;
    void ToggleVeil()
    {
        if(!veil.Toggle()){Say("Mana insuffisante.");return;}
        if(veil.Active)ExplorationSoundscape.Cue(this,"veil");
        Save(showNotice:false);
        if(!veil.Active&&pending!=null&&pickups.ContainsKey(pending.Id)){route.Clear();pending=null;}
    }
    void LayoutVeil()
    {
        if(veilOverlay==null)return;
        veilOverlay.Visible=VeilVisible;veilGround.Visible=VeilVisible;
        // A routed interaction cannot continue towards a now-hidden object.
        if(pending!=null&&pickups.ContainsKey(pending.Id)&&!PickupAvailable(pending.Id))
        {route.Clear();pending=null;}
        if(!veilOverlay.Visible)return;
        veilGround.Position=pos-VeilGroundSize*.5f;
        float pulse=reducedTutorialMotion?.78f:.79f+.13f*Mathf.Sin(elapsed*3.2f);
        veilGroundMaterial.SetShaderParameter("pulse",pulse);
        var viewport=GetViewportRect().Size;
        var center=world.GetGlobalTransformWithCanvas()*pos;
        veilMaterial.SetShaderParameter("foot",center/viewport);
        veilMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*zoom/viewport);
        Vector2[] positions=pickups.Values.Select(p=>p.Sprite.Visible
            ? p.Sprite.GetGlobalTransformWithCanvas()*(p.Sprite.Texture.GetSize()/2f)/viewport
            : new Vector2(-10,-10)).ToArray();
        veilMaterial.SetShaderParameter("revealed",positions);
        veilMaterial.SetShaderParameter("pulse",reducedTutorialMotion?.65f:.65f+.22f*Mathf.Sin(elapsed*3.2f));
    }
}

internal static class ExplorationVeilMaterials
{
    internal static ShaderMaterial Ground()
    {
        return new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform float pulse=0.8;
            void fragment() {
                vec2 p=(UV-vec2(.5))*2.24;
                float r=length(p);
                float a=atan(p.y,p.x);
                float wav=sin(a*23.0)*.006+sin(a*47.0+.9)*.004+sin(a*81.0)*.002;
                float d=abs(r-(1.0+wav));
                float line=1.0-smoothstep(.003,.019,d);
                float bloom=exp(-d*d/.0026);
                float wash=exp(-d*d/.012);
                float inner=1.0-smoothstep(.006,.019,abs(r-(.938+wav)));
                float grain=.8+.2*sin(a*37.0+.9)*sin(a*18.0);
                float edge=(1.0-smoothstep(1.075,1.12,r));
                float alpha=(.65*line+.25*bloom+.095*wash+.17*inner)*pulse*grain*edge;
                vec3 ochre=vec3(.98,.68,.28);
                vec3 gild=vec3(1.,.88,.59);
                COLOR=vec4(mix(ochre,gild,line*.75),alpha);
            }
            """}};
    }
    internal static ShaderMaterial Overlay()
    {
        return new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
            uniform vec2 revealed[5];
            uniform vec2 foot;
            uniform vec2 radius;
            uniform float pulse=0.8;
            void fragment() {
                vec2 uv=SCREEN_UV;
                vec3 rgb=texture(screen,uv).rgb;
                float luma=dot(rgb,vec3(0.2126,0.7152,0.0722));
                float reach=length((uv-foot)/max(radius,vec2(.0001)));
                float in_reach=1.0-smoothstep(.87,1.10,reach);
                vec3 muted=mix(rgb,vec3(luma),.54)*.88;
                float core=in_reach;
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
    }
}
