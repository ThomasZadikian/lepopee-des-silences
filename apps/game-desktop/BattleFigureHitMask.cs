using Godot;

// Mouse hits follow the opaque painted pose before falling back to the
// existing forgiving projection rectangle. Cache decoded textures, never
// read back the render target during mouse movement.
internal sealed class BattleFigureHitMask
{
    readonly Dictionary<ulong,(byte[] Data,int Width,int Height)> cache=[];
    internal readonly record struct Mask(byte[] Data,int Width,int Height,Rect2 Cell,Rect2 Bounds)
    {
        internal bool Contains(Vector2 point)
        {
            if(!Bounds.HasPoint(point)||Bounds.Size.X<=0||Bounds.Size.Y<=0)return false;
            var texel=Cell.Position+(point-Bounds.Position)/Bounds.Size*Cell.Size;
            return Opaque(Data,Width,Height,(int)texel.X,(int)texel.Y);
        }

        // Scan only the selected cell. A row outside the painted figure has no edge.
        internal float Edge(float y,int side)
        {
            if(y<Bounds.Position.Y||y>=Bounds.End.Y)return float.NaN;
            float unit=Bounds.Size.X/Cell.Size.X;
            int row=(int)(Cell.Position.Y+(y-Bounds.Position.Y)/Bounds.Size.Y*Cell.Size.Y);
            int start=side>0?(int)Cell.Size.X-1:0;
            for(int x=start;x>=0&&x<Cell.Size.X;x-=side)
                if(Opaque(Data,Width,Height,(int)Cell.Position.X+x,row))
                    return Bounds.Position.X+(x+.5f)*unit;
            return float.NaN;
        }
    }

    internal bool Contains(Texture2D source,Rect2? region,Rect2 destination,Vector2 point)
        =>destination.HasPoint(point)&&Project(source,region,destination).Contains(point);

    internal Mask Project(Texture2D source,Rect2? region,Rect2 destination)
    {
        var texture=source is CanvasTexture ct?ct.DiffuseTexture:source;
        if(!cache.TryGetValue(texture.GetInstanceId(),out var pixels))
        {
            using var image=texture.GetImage();
            if(image.IsCompressed())image.Decompress();
            image.Convert(Image.Format.Rgba8);
            pixels=(image.GetData(),image.GetWidth(),image.GetHeight());
            cache[texture.GetInstanceId()]=pixels;
        }
        var rect=region??new Rect2(Vector2.Zero,texture.GetSize());
        return new(pixels.Data,pixels.Width,pixels.Height,rect,destination);
    }

    internal static bool Opaque(byte[] data,int width,int height,int x,int y)
        =>x>=0&&x<width&&y>=0&&y<height&&data[(y*width+x)*4+3]>80;

    internal static void Verify()
    {
        var data=new byte[4*4*4];
        data[(2*4+1)*4+3]=255;
        data[(1*4+2)*4+3]=40;
        if(!Opaque(data,4,4,1,2)||Opaque(data,4,4,2,1)||Opaque(data,4,4,-1,2)||Opaque(data,4,4,4,2))
            throw new Exception("Le ciblage doit distinguer le contour peint de sa transparence.");
        using var img=Image.CreateFromData(4,4,false,Image.Format.Rgba8,data);
        var tex=ImageTexture.CreateFromImage(img);
        var mask=new BattleFigureHitMask();
        var destination=new Rect2(100,200,40,40);
        if(!mask.Contains(tex,null,destination,new Vector2(115,225))||
           mask.Contains(tex,null,destination,new Vector2(125,215))||
           !mask.Contains(tex,new Rect2(0,2,2,2),destination,new Vector2(125,205))||
           mask.Contains(tex,null,destination,new Vector2(141,225)))
            throw new Exception("Le ciblage doit suivre le placement et la cellule atlas.");
        var outline=mask.Project(tex,null,destination);
        if(outline.Edge(225,1)!=115||outline.Edge(225,-1)!=115||!float.IsNaN(outline.Edge(215,1)))
            throw new Exception("Le contact doit ignorer les marges et la transparence.");
        GD.Print("SIDE_BATTLE_FIGURE_HIT_MASK_OK");
    }
}
