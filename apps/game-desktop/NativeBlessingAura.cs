using Godot;

// The blessing's exact shared sprite contour survives map changes until used
// in a real combat. It follows the actor's current frame and depth.
internal static class NativeBlessingAura
{
    internal static Sprite2D Create(Node2D parent)
    {
        var material=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform float strength=0.8;
            void fragment(){
                float inside=texture(TEXTURE,UV).a;
                float n=0.;
                float w=0.;
                for(int i=0;i<8;i++){
                    float a=float(i)*0.785398163;
                    vec2 d=vec2(cos(a),sin(a))*TEXTURE_PIXEL_SIZE;
                    n=max(n,texture(TEXTURE,UV+d*3.).a);
                    w+=texture(TEXTURE,UV+d*8.).a/8.;
                }
                float halo=(1.-inside)*clamp(n*.45+w*.9,0.,1.)*strength;
                COLOR=vec4(vec3(1.,.72,.28),halo);
            }
            """}};
        var aura=new Sprite2D{Name="AuraBenediction",Centered=false,Material=material,
            TextureFilter=CanvasItem.TextureFilterEnum.Linear,Visible=false};
        parent.AddChild(aura);return aura;
    }
    internal static void Place(Sprite2D aura,Sprite2D posed,float elapsed,bool reduced)
    {
        aura.Visible=NativeProfile.Inventory.PriestessPending&&posed.Visible;
        if(!aura.Visible)return;
        aura.Texture=posed.Texture;aura.Position=posed.Position;
        aura.Scale=posed.Scale;aura.FlipH=posed.FlipH;
        aura.ZIndex=posed.ZIndex-1;
        ((ShaderMaterial)aura.Material).SetShaderParameter("strength",reduced?.8f:.74f+.22f*Mathf.Sin(elapsed*3.1f));
    }
}
