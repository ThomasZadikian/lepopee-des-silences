using Godot;

// One presentation contract for the small, hand-drawn HD-2D figures.
// A cell contains the same physical character at the same ground anchor in
// every direction. Walking selects drawings; it never stretches the actor.
internal static class ExplorationCharsets
{
    internal static readonly string[] HeroKeys=["porteur","mina","thomas","mane"];
    internal static string WalkPath(string id)=>"res://assets/"+id+"-walk.png";
    internal const int Cell=128, FootX=64, FootY=114;
    internal const float DistancePerPose=3.75f; // 60 represented units per cycle, 16 sample slots.
    internal static int Frame(float stride,bool moving)=>moving?(int)(Math.Max(0,stride)/DistancePerPose)%16+1:0;
    internal static void Configure(Sprite2D sprite)
    {
        sprite.TextureFilter=CanvasItem.TextureFilterEnum.Nearest;
        if(sprite.Texture is AtlasTexture a)a.FilterClip=true;
    }
    internal static void Place(Sprite2D sprite,Vector2 foot,float size,int row,int frame,bool flip,float lift=0)
    {
        var a=(AtlasTexture)sprite.Texture;
        var rect=new Rect2(frame*Cell,row*Cell,Cell,Cell);
        if(a.Region!=rect)a.Region=rect;
        float unit=size/Cell;
        sprite.Scale=Vector2.One*unit;
        sprite.Position=foot-new Vector2(FootX*unit,FootY*unit+lift);
        sprite.FlipH=flip;
    }
    internal static Vector2 Lantern(Vector2 hand,float unit,bool flip)=>new(hand.X*(flip?-1:1)*unit,hand.Y*unit);
    // These validations run against the actual imported art (not a mock or a
    // count declared by the artist), proving every cell has a visible sprite.
    internal static (int Top,int Bottom,int Left,int Right,int Opaque) Coverage(byte[] rgba,int width,int x0,int y0,int w,int h,int alphaThreshold=120)
    {
        int top=h,bottom=0,left=w,right=0,n=0;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(rgba[((y+y0)*width+x+x0)*4+3]>alphaThreshold)
        {top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);left=Math.Min(left,x);right=Math.Max(right,x+1);n++;}
        return(top,bottom,left,right,n);
    }
    internal static string CellHash(byte[] rgba,int width,int x0,int y0,int w,int h)
    {
        using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        for(int y=0;y<h;y++)hash.AppendData(rgba,((y+y0)*width+x0)*4,w*4);
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    static readonly Dictionary<string,int> ProfileHeights=[];
    internal static int SideHeight(string hero)
    {
        if(ProfileHeights.TryGetValue(hero,out int h))return h;
        using var img=GD.Load<Texture2D>(WalkPath(hero)).GetImage();
        if(img.IsCompressed())img.Decompress();img.Convert(Image.Format.Rgba8);
        var b=Coverage(img.GetData(),img.GetWidth(),0,2*Cell,Cell,Cell);
        return ProfileHeights[hero]=Math.Max(1,b.Bottom-b.Top);
    }
    internal static void Verify()
    {
        foreach(string id in HeroKeys)
        {
            var tex=GD.Load<Texture2D>(WalkPath(id));
            if(tex.GetSize()!=new Vector2I(2176,640))throw new Exception("Planche exploration invalide : "+id);
            using var image=tex.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);var bytes=image.GetData();
            int min=200,max=0;
            for(int r=0;r<5;r++)
            {
            var walking=new HashSet<string>();
            for(int f=0;f<17;f++)
            {
                var b=Coverage(bytes,2176,f*Cell,r*Cell,Cell,Cell);
                if(b.Opaque<100||b.Top<2||b.Left<1||b.Right>127||Math.Abs(b.Bottom-FootY)>2)
                    throw new Exception($"Pose ou appui invalide : {id} {r}/{f}, {b}.");
                if(f==0){min=Math.Min(min,b.Bottom-b.Top);max=Math.Max(max,b.Bottom-b.Top);}
                else walking.Add(CellHash(bytes,2176,f*Cell,r*Cell,Cell,Cell));
            }
            if(walking.Count<8)throw new Exception($"Marche insuffisamment animée : {id}/{r} ({walking.Count} poses).");
            }
            if(max-min>5)throw new Exception($"Variation de taille à l'arrêt selon l'orientation : {id} {min}–{max}px.");
        }
        if(Frame(0,false)!=0||Frame(0,true)!=1||Frame(DistancePerPose*15,true)!=16||Frame(DistancePerPose*16,true)!=1)
            throw new Exception("Boucle d'exploration invalide.");
        GD.Print("EXPLORATION_CHARSETS_OK : 4 héros, 85 cellules chacun, 5 directions, appuis et proportions vérifiés.");
    }
}
