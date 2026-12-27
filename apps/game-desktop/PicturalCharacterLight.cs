using Godot;

// Shared character-only lighting field sampled from the actual painted
// ground. No per-frame image readbacks, no modification of the sprites or decor.
internal sealed class PicturalCharacterLight
{
    const int W=64,H=36;
    readonly Color[] field=new Color[W*H];
    internal PicturalCharacterLight(Texture2D painted)
    {
        using var img=painted.GetImage();if(img.IsCompressed())img.Decompress();img.Resize(W,H,Image.Interpolation.Lanczos);
        for(int y=0;y<H;y++)for(int x=0;x<W;x++)field[y*W+x]=img.GetPixel(x,y);
    }
    Color Sample(Vector2 uv)
    {
        float x=Mathf.Clamp(uv.X,0,1)*(W-1),y=Mathf.Clamp(uv.Y,0,1)*(H-1);int ix=(int)x,iy=(int)y;
        int nx=Math.Min(W-1,ix+1),ny=Math.Min(H-1,iy+1);
        return field[iy*W+ix].Lerp(field[iy*W+nx],x-ix).Lerp(field[ny*W+ix].Lerp(field[ny*W+nx],x-ix),y-iy);
    }
    internal float Sun(Vector2 uv)=>Mathf.SmoothStep(.01f,.43f,Sample(uv).R-Sample(uv).B);
    internal Color Tint(Vector2 uv,float localWarmth=0)
    {
        var c=Sample(uv);float sun=Mathf.Max(Sun(uv),localWarmth*.8f);
        float value=Mathf.SmoothStep(.12f,.73f,.2126f*c.R+.7152f*c.G+.0722f*c.B);
        // Violet ambient in shade; golden light in the illuminated bands.
        Color cool=new(.54f,.65f,.91f);Color warm=new(1.24f,1.06f,.78f);
        var tone=cool.Lerp(warm,sun)*(.92f+.12f*value);
        tone.A=1;return Colors.White.Lerp(tone,.92f);
    }
    private static readonly Shader RimShader=new(){Code="""
      shader_type canvas_item;
      uniform float sun=0.0;
      void fragment(){
        float edge=1.0-texture(TEXTURE,UV+vec2(1.,-1.)*TEXTURE_PIXEL_SIZE).a;
        COLOR.rgb += edge*sun*vec3(.20,.12,.04);
      }
      """};
    internal void Apply(Sprite2D sprite,Vector2 uv,float localWarmth)
    {
        sprite.Modulate=Tint(uv,localWarmth);
        if(sprite.Material is not ShaderMaterial m||m.Shader!=RimShader){m=new ShaderMaterial{Shader=RimShader};sprite.Material=m;}
        m.SetShaderParameter("sun",Mathf.Max(Sun(uv),localWarmth*.45f));
    }
}
