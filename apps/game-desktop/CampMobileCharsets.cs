using Godot;

// Discrete painted 2-D walking views for the two mobile residents. Keep the
// original Camp atlas scale and ground anchor, rather than stretching sprites
// or making an idle stance slide. Other residents keep their approved poses.
internal static class CampMobileCharsets
{
    internal const int Width=160,Height=148,Directions=5,Columns=9;
    internal static bool IsMobile(string id)=>id is "anselme" or "silas";
    internal static string Path(string id)=>$"res://assets/{id}-camp-walk.png";
    internal static int Frame(float stride,bool moving)=>moving?(int)(Math.Max(0,stride)/4.5f)%8+1:0;
    internal static void Place(Sprite2D sprite,string id,Vector2 foot,float size,int row,int frame,bool flip)
    {
        var atlas=(AtlasTexture)sprite.Texture;
        var rect=new Rect2(frame*Width,row*Height,Width,Height);
        if(atlas.Region!=rect)atlas.Region=rect;
        float unit=size/Width;
        sprite.Scale=Vector2.One*unit;
        sprite.Position=foot-new Vector2(Width*.5f,id=="anselme"?140:138)*unit;
        sprite.FlipH=flip;
    }
    internal static void Verify(string id,Texture2D texture)
    {
        if(texture.GetSize()!=new Vector2(Width*Columns,Height*Directions))throw new Exception("Planche de marche Camp invalide : "+id);
        using var image=texture.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);var bytes=image.GetData();
        int target=id=="anselme"?140:138;
        for(int r=0;r<Directions;r++)
        {
            var hashes=new HashSet<string>();
            for(int f=0;f<Columns;f++)
            {
                var b=ExplorationCharsets.Coverage(bytes,Width*Columns,f*Width,r*Height,Width,Height);
                if(b.Opaque<100||b.Top<2||b.Left<1||b.Right>Width-1||Math.Abs(b.Bottom-target)>2)
                    throw new Exception($"Appui ou détourage de {id} : {r}/{f} {b}");
                if(f>0)hashes.Add(ExplorationCharsets.CellHash(bytes,Width*Columns,f*Width,r*Height,Width,Height));
            }
            if(hashes.Count<4)throw new Exception($"Cycle Camp insuffisant : {id}/{r} ({hashes.Count})");
        }
        if(Frame(0,false)!=0||Frame(0,true)!=1||Frame(4.5f*7,true)!=8||Frame(4.5f*8,true)!=1)
            throw new Exception("Boucle de marche Camp invalide.");
    }
}
