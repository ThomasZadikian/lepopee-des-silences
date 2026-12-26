using Godot;

// Shared pigment masks. Only the two small stamp textures are baked, once per process.
internal static class Veilles
{
    internal static readonly Font Title=GD.Load<Font>("res://assets/notebook/Cormorant-Bold.ttf");
    static readonly Texture2D Wash=Stamp(false), Leaf=Stamp(true);

    static ImageTexture Stamp(bool line)
    {
        const int w=512,h=96;
        using var img=Image.CreateEmpty(w,h,false,Image.Format.Rgba8);
        var rand=new Random(722);
        for(int y=0;y<h;y++)
        {
            float bristle=rand.NextSingle()*13+6*Mathf.Sin(y*.39f);
            for(int x=0;x<w;x++)
            {
                float grain=rand.NextSingle();
                float edge=Math.Min(x,w-1-x)-bristle;
                float alpha=Mathf.SmoothStep(0,27,edge);
                float ripple=.78f*Mathf.Sin(x*.063f)+.8f*Mathf.Sin(x*.18f);
                float depth=Math.Min(y,h-1-y)-ripple;
                if(line)alpha*=Mathf.Clamp(2-Math.Abs(depth-7)*.8f,0,1)*(.46f+.54f*grain);
                else alpha*=Mathf.SmoothStep(0,6,depth+grain*3);
                float wash=line?1:.86f+.12f*grain+.09f*Mathf.Sin(x*.03f+y*.04f);
                img.SetPixel(x,y,new Color(wash,wash,wash,alpha));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }

    internal static void Panel(CanvasItem node,Rect2 r,Color ink,Color gold)
    {
        float bleed=Math.Min(32,r.Size.X*.052f);
        var paper=r.GrowIndividual(bleed,4,bleed,4);
        node.DrawTextureRect(Wash,paper,false,ink);
        node.DrawTextureRect(Leaf,paper,false,gold);
        if(r.Size.X<280||r.Size.Y<54)return;
        var mid=new Vector2(r.GetCenter().X,paper.Position.Y+paper.Size.Y*.08f);
        node.DrawColoredPolygon([mid+Vector2.Up*5,mid+Vector2.Right*8,mid+Vector2.Down*5,mid+Vector2.Left*8],gold);
    }

    // Tall menus keep the original ink wash but render the two bristle
    // borders at their native height. Stretching the gold stamp to panel
    // height would bleed thickly into the header and footer text.
    internal static void ArchivePanel(CanvasItem node,Rect2 r,Color ink,Color gold)
    {
        float bleed=Math.Min(32,r.Size.X*.052f);
        var paper=r.GrowIndividual(bleed,4,bleed,4);
        node.DrawTextureRect(Wash,paper,false,ink);
        const float band=24;
        node.DrawTextureRectRegion(Leaf,new Rect2(paper.Position,new Vector2(paper.Size.X,band)),new Rect2(0,0,512,band),gold);
        node.DrawTextureRectRegion(Leaf,new Rect2(new Vector2(paper.Position.X,paper.End.Y-band),new Vector2(paper.Size.X,band)),new Rect2(0,96-band,512,band),gold);
        var mid=new Vector2(r.GetCenter().X,paper.Position.Y+7);
        node.DrawColoredPolygon([mid+Vector2.Up*3,mid+Vector2.Right*5,mid+Vector2.Down*3,mid+Vector2.Left*5],gold);
    }

    // Shade the visible silhouette only. Sample one source texel toward the sun.
    static readonly Shader Sun=new Shader { Code="""
        shader_type canvas_item;
        uniform float warmth = 0.4;
        void fragment() {
            float edge = 1.0-texture(TEXTURE,UV+vec2(1.,-1.)*TEXTURE_PIXEL_SIZE).a;
            COLOR.rgb+=edge*vec3(.39,.23,.08)*warmth;
        }
        """ };
    internal static ShaderMaterial Rim(float warmth)
    {
        var material=new ShaderMaterial{Shader=Sun};
        material.SetShaderParameter("warmth",warmth);
        return material;
    }

    internal static float Breeze(float x,float time) =>
        Mathf.Sin(time*1.65f-x*.007f)*(.52f+.32f*Mathf.Sin(time*.63f))+.16f*Mathf.Sin(time*3.1f-x*.013f);

    internal static Color Light(Vector2 foot,float time)
    {
        float path=foot.Y+.34f*foot.X;
        float sun=.5f+.5f*Mathf.Cos((path-855+9*Breeze(foot.X,time))*.031f);
        return new Color(.83f,.85f,.97f).Lerp(new Color(1.13f,1.04f,.93f),sun);
    }

    internal static float Breath(float t,float seed) =>
        Mathf.Sin(t*2.35f+seed)*.009f+Mathf.Sin(t*4.7f+seed*2)*.002f;
}
