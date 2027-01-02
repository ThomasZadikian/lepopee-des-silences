using Godot;

// Alpha-cutout halo: the colour is independent of sprite RGB, and never draws
// a rectangle or enlarges a unit's clickable bounds. Historical web palette
// and 1.4s cycle from targetHalo.ts; gold identifies the focused target.
internal sealed class BattleTargetHalo
{
    internal static readonly Color Ally=new("79f2a5"),Enemy=new("ff737d"),Focus=new("ffda8b");
    internal static float Pulse(float seconds,bool reduced)=>reduced?1:.58f+.42f*(.5f+.5f*Mathf.Cos(seconds*Mathf.Tau/1.4f));
    internal readonly record struct State(bool Eligible,bool Focused,Color Colour,float Strength)
    {
        internal bool Visible=>Eligible||Focused;
    }
    internal static State Resolve(bool enabled,bool alive,bool selecting,bool legal,bool hovered,bool ally,float seconds,bool reduced)
    {
        bool eligible=enabled&&alive&&selecting&&legal;
        bool focused=enabled&&alive&&hovered&&(!selecting||legal);
        return new(eligible,focused,ally?Ally:Enemy,Pulse(seconds,reduced));
    }

    internal static State Threat(float seconds,bool reduced)=>new(true,false,Enemy,Pulse(seconds,reduced));
    // Current actor is independent of targeting and selection. The gold aura
    // remains visible throughout the actor's turn, including enemy actions.
    internal static State Actor(bool active,bool alive,float seconds,bool reduced)
        =>new(active&&alive,active&&alive,Focus,Pulse(seconds,reduced));

    private sealed record Mask(Texture2D Wide,Texture2D Gold,Vector2 MarginRatio);
    private readonly Dictionary<(ulong Id,Rect2I Region),Mask> cache=[];
    private const int Padding=12;
    internal void Draw(CanvasItem canvas,Texture2D source,Rect2? region,Rect2 destination,State state)
    {
        if(!state.Visible)return;
        var texture=source is CanvasTexture ct?ct.DiffuseTexture:source;
        var rect=region is Rect2 r?new Rect2I((Vector2I)r.Position,(Vector2I)r.Size)
            :new Rect2I(Vector2I.Zero,(Vector2I)texture.GetSize());
        var key=(texture.GetInstanceId(),rect);
        if(!cache.TryGetValue(key,out var mask))cache[key]=mask=Build(texture,rect);
        var pad=destination.Size*mask.MarginRatio;
        var expanded=new Rect2(destination.Position-pad,destination.Size+pad*2);
        if(state.Eligible)canvas.DrawTextureRect(mask.Wide,expanded,false,new Color(state.Colour,state.Strength));
        if(state.Focused)canvas.DrawTextureRect(mask.Gold,expanded,false,Focus);
    }
    private static Mask Build(Texture2D texture,Rect2I rect)
    {
        using var original=texture.GetImage();
        using var image=original.GetRegion(rect);
        float factor=Math.Min(1,192f/Math.Max(image.GetWidth(),image.GetHeight()));
        if(factor<1)image.Resize(Math.Max(1,Mathf.RoundToInt(image.GetWidth()*factor)),
            Math.Max(1,Mathf.RoundToInt(image.GetHeight()*factor)),Image.Interpolation.Lanczos);
        image.Convert(Image.Format.Rgba8);
        int iw=image.GetWidth(),ih=image.GetHeight(),w=iw+2*Padding,h=ih+2*Padding;
        var bytes=image.GetData();
        var alpha=new float[w*h];
        for(int y=0;y<ih;y++)for(int x=0;x<iw;x++)alpha[(y+Padding)*w+x+Padding]=bytes[(y*iw+x)*4+3]/255f;
        // Two separable box passes approximate a Gaussian without per-frame shaders
        // or repeated tinted copies of the illustration.
        var wide=Blur(Blur(alpha,w,h,5),w,h,5);
        var bloom=Blur(alpha,w,h,2);
        var edge=Dilate(alpha,w,h,2);
        var wideBytes=new byte[w*h*4];var goldBytes=new byte[w*h*4];
        for(int i=0;i<alpha.Length;i++)
        {
            int p=i*4;
            wideBytes[p]=wideBytes[p+1]=wideBytes[p+2]=255;
            goldBytes[p]=goldBytes[p+1]=goldBytes[p+2]=255;
            wideBytes[p+3]=(byte)Mathf.RoundToInt(255*Math.Clamp((wide[i]*2.55f+.30f*bloom[i])*(1-alpha[i]),0,1));
            goldBytes[p+3]=(byte)Mathf.RoundToInt(255*Math.Clamp((edge[i]*.80f+bloom[i]*.35f)*(1-alpha[i]),0,1));
        }
        using var wideImage=Image.CreateFromData(w,h,false,Image.Format.Rgba8,wideBytes);
        using var goldImage=Image.CreateFromData(w,h,false,Image.Format.Rgba8,goldBytes);
        return new(ImageTexture.CreateFromImage(wideImage),ImageTexture.CreateFromImage(goldImage),
            new Vector2((float)Padding/iw,(float)Padding/ih));
    }
    private static float[] Blur(float[] source,int w,int h,int radius)
    {
        var temp=new float[source.Length];var result=new float[source.Length];int count=radius*2+1;
        for(int y=0;y<h;y++)
        {
            float sum=0;int row=y*w;
            for(int i=0;i<=radius;i++)sum+=source[row+i];
            for(int x=0;x<w;x++)
            {
                temp[row+x]=sum/count;
                if(x-radius>=0)sum-=source[row+x-radius];
                if(x+radius+1<w)sum+=source[row+x+radius+1];
            }
        }
        for(int x=0;x<w;x++)
        {
            float sum=0;for(int i=0;i<=radius;i++)sum+=temp[i*w+x];
            for(int y=0;y<h;y++)
            {
                result[y*w+x]=sum/count;
                if(y-radius>=0)sum-=temp[(y-radius)*w+x];
                if(y+radius+1<h)sum+=temp[(y+radius+1)*w+x];
            }
        }
        return result;
    }
    private static float[] Dilate(float[] source,int w,int h,int radius)
    {
        var temp=new float[source.Length];var result=new float[source.Length];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            for(int i=Math.Max(0,x-radius);i<=Math.Min(w-1,x+radius);i++)
                temp[y*w+x]=Math.Max(temp[y*w+x],source[y*w+i]);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            for(int i=Math.Max(0,y-radius);i<=Math.Min(h-1,y+radius);i++)
                result[y*w+x]=Math.Max(result[y*w+x],temp[i*w+x]);
        return result;
    }
    internal static void Verify()
    {
        var hover=Resolve(true,true,false,false,true,false,0,false);
        var hostile=Resolve(true,true,true,true,true,false,.7f,false);
        var friendly=Resolve(true,true,true,true,false,true,.7f,false);
        if(Threat(0,false).Colour!=Enemy||Threat(0,false).Focused||!hover.Focused||hover.Eligible||!hostile.Eligible||!hostile.Focused||friendly.Focused||!friendly.Eligible||
            hostile.Colour!=Enemy||friendly.Colour!=Ally||Math.Abs(hostile.Strength-.58f)>.001f||
            Pulse(.7f,true)!=1||Resolve(true,true,true,false,true,false,0,false).Visible||
            Resolve(false,true,true,true,true,true,0,false).Visible||Resolve(true,false,true,true,true,true,0,false).Visible)
            throw new Exception("Le halo doit distinguer disponibilité et focus sans modifier le ciblage.");
        var actor=Actor(true,true,0,false);var actorLow=Actor(true,true,.7f,false);
        if(!actor.Visible||actor.Colour!=Focus||actor.Strength<=actorLow.Strength||
            Actor(false,true,0,false).Visible||Actor(true,false,0,false).Visible||
            Actor(true,true,.7f,true).Strength!=1)
            throw new Exception("Le halo doré de l’acteur actif doit pulser, sans suivre le ciblage ni un combattant K.O.");
        // An isolated opaque pixel must produce a tight edge and a wider soft glow.
        var alpha=new float[25*25];alpha[12*25+12]=1;
        var edge=Dilate(alpha,25,25,2);var wide=Blur(Blur(alpha,25,25,4),25,25,4);
        if(edge[12*25+14]!=1||edge[12*25+15]!=0||wide[12*25+18]<=0||wide[0]!=0)
            throw new Exception("Le contour suit l’alpha de la figurine, pas sa zone rectangulaire.");
        Godot.GD.Print("SIDE_BATTLE_TARGET_HALO_OK");
    }
}
