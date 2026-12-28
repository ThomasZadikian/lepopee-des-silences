using Godot;

// Mouse hits follow the opaque painted pose before falling back to the
// existing forgiving projection rectangle. Cache decoded textures, never
// read back the render target during mouse movement.
internal sealed class BattleFigureHitMask
{
    readonly Dictionary<ulong,(byte[] Data,int Width,int Height)> cache=[];
    internal bool Contains(Texture2D source,Rect2? region,Rect2 destination,Vector2 point)
    {
        if(!destination.HasPoint(point)||destination.Size.X<=0||destination.Size.Y<=0)return false;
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
        var uv=(point-destination.Position)/destination.Size;
        var texel=rect.Position+uv*rect.Size;
        return Opaque(pixels.Data,pixels.Width,pixels.Height,(int)texel.X,(int)texel.Y);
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
        GD.Print("SIDE_BATTLE_FIGURE_HIT_MASK_OK");
    }
}
