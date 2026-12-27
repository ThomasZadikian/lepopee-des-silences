using Godot;

/// <summary>GPU-only breeze on independent transparent foliage. No moving
/// plate, architectural polygon, collision root or gameplay asset.</summary>
internal static class AmbientFoliage
{
    static readonly Shader Breeze=new(){Code="""
        shader_type canvas_item;
        uniform float phase = 0.0;
        uniform float strength = .010;
        uniform bool root_top = false;
        varying vec4 pigment;
        void vertex(){pigment=COLOR;}
        void fragment(){
            float span=root_top?UV.y:1.0-UV.y;
            float tip=span*span;
            float wind=(.62*sin(TIME*.90+phase+UV.y*5.0)+.38*sin(TIME*.47+phase*1.7+UV.y*3.0));
            vec2 uv=UV+vec2(wind*strength*tip,0.0);
            if(uv.x<0.0||uv.x>1.0)COLOR=vec4(0.0);
            else COLOR=texture(TEXTURE,uv)*pigment;
        }
        """};
    internal static int Attach(IEnumerable<Sprite2D> candidates,bool reduced,bool rootTop=false,float strength=.011f,int maximum=16)
    {
        if(reduced)return 0;
        var materials=new ShaderMaterial[4];
        int n=0;
        foreach(var sprite in candidates.Where(s=>s.Material==null&&s.Texture is not null and not AtlasTexture).Take(maximum))
        {
            int id=n%materials.Length;
            if(materials[id]==null)
            {
                var m=new ShaderMaterial{Shader=Breeze};
                m.SetShaderParameter("phase",id*2.399f);
                m.SetShaderParameter("strength",strength);
                m.SetShaderParameter("root_top",rootTop);
                materials[id]=m;
            }
            sprite.Material=materials[id];n++;
        }
        return n;
    }
}
