using Godot;

// One presentation contract for the small, hand-drawn HD-2D figures.
// A cell contains the same physical character at the same ground anchor in
// every direction. Walking selects drawings; it never stretches the actor.
internal static class ExplorationCharsets
{
    internal static readonly string[] HeroKeys=["porteur","mina","thomas","mane"];
    internal static string WalkPath(string id)=>"res://assets/"+id+"-walk.png";
    internal const int Cell=128, FootX=64, FootY=114, DirectionCount=5, WalkingSlots=16;
    internal const int AtlasWidth=Cell*(WalkingSlots+1), AtlasHeight=Cell*DirectionCount;
    internal const int MinAuthoredWalkingPoses=8, MaxRowHeightSpread=3;
    // Reduce the preceding drawn gait by another 10% without changing
    // real travel, input, collisions, encounter distance or scripted timing.
    internal const float GaitDistanceScale=1.5625f/.90f,WalkCycleDistance=60f*GaitDistanceScale;
    internal const float DistancePerPose=WalkCycleDistance/WalkingSlots;
    internal static int Frame(float stride,bool moving,float cycleDistance=WalkCycleDistance)
        =>moving?(int)(Math.Max(0,stride)/(cycleDistance/WalkingSlots))%WalkingSlots+1:0;
    // A resident turns in complete authored directions, without changing the
    // pathfinder's facing, travel distance, collisions or conversation state.
    internal sealed class Attention
    {
        bool watching;
        float angle;
        bool initialized;
        internal Vector2 Face(Vector2 home,Vector2 toward,float radius,float dt,bool available)
        {
            if(!available||toward.LengthSquared()<1)
            {
                watching=initialized=false;
                return home;
            }
            float reach=radius+(watching?18:0);
            watching=toward.LengthSquared()<=reach*reach;
            if(!initialized){angle=home.Angle();initialized=true;}
            var goal=watching?toward:home;
            angle=Mathf.RotateToward(angle,goal.Angle(),Math.Max(0,dt)*Mathf.Pi*2.5f);
            // Preserve a precise cardinal facing instead of mirroring on floating-point noise.
            return Mathf.Abs(Mathf.AngleDifference(angle,goal.Angle()))<.001f?goal.Normalized():Vector2.FromAngle(angle);
        }
    }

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
    // The light follows the lantern glass in the actual authored A drawing, not the sprite outline.
    // Idle plus 8 drawn gait phases, each sampled over two slots; native order S, SE, E, N, NE.
    private static readonly Vector2[][] PorteurLanternAnchors=[
        [new(21.4f,-28.0f),new(22.4f,-27.5f),new(20.9f,-29.3f),new(21.8f,-29.0f),new(21.0f,-29.4f),new(19.8f,-26.3f),new(20.1f,-27.7f),new(20.4f,-30.1f),new(20.5f,-27.7f)],
        [new(21.7f,-28.5f),new(22.4f,-30.4f),new(22.0f,-30.1f),new(22.0f,-32.0f),new(21.7f,-30.3f),new(23.4f,-26.9f),new(22.8f,-29.0f),new(21.2f,-30.0f),new(21.8f,-30.1f)],
        [new(20.0f,-28.4f),new(21.2f,-28.9f),new(19.9f,-30.2f),new(19.0f,-31.9f),new(21.4f,-30.1f),new(21.1f,-28.0f),new(20.1f,-29.0f),new(19.2f,-30.8f),new(22.9f,-29.6f)],
        [new(-23.7f,-28.0f),new(-24.7f,-29.4f),new(-23.6f,-30.4f),new(-22.2f,-29.1f),new(-22.6f,-31.2f),new(-22.8f,-29.1f),new(-21.5f,-28.5f),new(-22.0f,-30.2f),new(-22.4f,-30.5f)],
        [new(20.0f,-29.4f),new(22.0f,-29.5f),new(21.0f,-31.1f),new(21.0f,-31.1f),new(21.0f,-27.6f),new(21.1f,-28.7f),new(20.0f,-30.7f),new(21.0f,-31.6f),new(22.2f,-30.5f)]
    ];
    internal static Vector2 PorteurLantern(int row,int frame,float unit,bool flip)
    {
        int authored=frame==0?0:(frame-1)/2+1;
        return Lantern(PorteurLanternAnchors[row][authored],unit,flip);
    }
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
    // Actual imported pixels are the proof; do not lower counts to accommodate a draft atlas.
    internal static string VerifyWalkingSheet(string id,string path)
    {
        var tex=GD.Load<Texture2D>(path)??throw new InvalidOperationException("Planche absente : "+id);
        if(tex.GetSize()!=new Vector2I(AtlasWidth,AtlasHeight))throw new Exception("Planche exploration invalide : "+id);
        using var image=tex.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);var bytes=image.GetData();
        int min=200,max=0;
        for(int r=0;r<DirectionCount;r++)
        {
            var walking=new HashSet<string>();int low=200,high=0;
            for(int f=0;f<=WalkingSlots;f++)
            {
                var b=Coverage(bytes,AtlasWidth,f*Cell,r*Cell,Cell,Cell);int height=b.Bottom-b.Top;
                if(b.Opaque<100||b.Top<2||b.Left<1||b.Right>127||Math.Abs(b.Bottom-FootY)>2)
                    throw new Exception($"Pose ou appui invalide : {id} {r}/{f}, {b}.");
                low=Math.Min(low,height);high=Math.Max(high,height);
                if(f==0){min=Math.Min(min,height);max=Math.Max(max,height);}
                else walking.Add(CellHash(bytes,AtlasWidth,f*Cell,r*Cell,Cell,Cell));
                if(id=="porteur")
                {
                    var lamp=PorteurLantern(r,f,1,false)+new Vector2(FootX,FootY);
                    // Measured centre must still be inside a luminous part of the actual sprite.
                    bool glass=false;
                    for(int dy=-3;dy<=3;dy++)for(int dx=-3;dx<=3;dx++)
                    {
                        int px=(int)MathF.Round(lamp.X)+dx,py=(int)MathF.Round(lamp.Y)+dy;
                        int p=((r*Cell+py)*AtlasWidth+f*Cell+px)*4;
                        if(bytes[p+3]>120&&bytes[p]>150&&bytes[p+1]>100&&bytes[p]>bytes[p+2]+50)glass=true;
                    }
                    if(!glass)throw new Exception($"Centre de lanterne hors du verre : {r}/{f}.");
                }
            }
            if(walking.Count<MinAuthoredWalkingPoses)throw new Exception($"Marche insuffisamment animée : {id}/{r} ({walking.Count} poses).");
            if(high-low>MaxRowHeightSpread)throw new Exception($"Rebond de silhouette excessif : {id}/{r} ({low}–{high}px).");
        }
        if(max-min>5)throw new Exception($"Variation de taille à l'arrêt selon l'orientation : {id} {min}–{max}px.");
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }
    internal static void Verify()
    {
        ExplorationCamera.Verify();
        foreach(string id in HeroKeys)VerifyWalkingSheet(id,WalkPath(id));
        var look=new Attention();
        var first=look.Face(Vector2.Down,Vector2.Right*70,80,.1f,true);
        var near=look.Face(Vector2.Down,Vector2.Right*70,80,.15f,true);
        var linger=look.Face(Vector2.Down,Vector2.Right*87,80,.3f,true);
        var away=look.Face(Vector2.Down,Vector2.Right*110,80,.3f,true);
        if(first.X<=.6f||first.Y<=.6f||near!=Vector2.Right||linger!=Vector2.Right||away!=Vector2.Down||
           look.Face(Vector2.Down,Vector2.Up*15,80,.5f,false)!=Vector2.Down)
            throw new Exception("Le regard du PNJ doit tourner, rester stable au seuil et respecter le scénario.");
        GD.Print("RESIDENT_ATTENTION_OK");
        if(Frame(0,false)!=0||Frame(0,true)!=1||Frame(DistancePerPose*15.1f,true)!=16||Frame(DistancePerPose*16,true)!=1)
            throw new Exception("Boucle d'exploration invalide.");
        if(Math.Abs(WalkCycleDistance-104.166667f)>.001f||Frame(75,true)!=12||Frame(WalkCycleDistance,true)!=1||EncounterDistance.DefaultUnits!=30||
            Enumerable.Range(0,WalkingSlots).Select(i=>Frame(DistancePerPose*(i+.1f),true)).Distinct().Count()!=WalkingSlots)
            throw new Exception("Cadence de marche ou distance de rencontre modifiée à tort.");
        GD.Print("EXPLORATION_GAIT_OK : cycle de 104,17 unités, cadence -10 % supplémentaire, 16 créneaux, distance de rencontre inchangée.");
        if(PorteurLantern(2,1,1,false)!=PorteurLantern(2,2,1,false)||PorteurLantern(2,1,1,true).X!=-PorteurLantern(2,1,1,false).X)
            throw new Exception("Ancre de lanterne ou symétrie invalide.");
        GD.Print("EXPLORATION_CHARSETS_OK : 4 héros, 85 cellules chacun, 5 directions, appuis et proportions vérifiés.");
    }
}
