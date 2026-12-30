using Godot;

// Presentation only. All positions are in the 1672 x 941 artwork plane.
// The grid, thresholds, ledger, quest targets and their hit boxes belong to the scene.
internal sealed class AnnexArt
{
    enum Art
    {
        Compass, Carpet, Rose, Orrery, Mat, Moon,
        Desk, Books, Tiles, Kneeler, SunAltar, Candles, Press, Sacks, NightAltar,
        Banner, Column, Lamp, Vine, Shelf, Volumes, Rail, Sun, Roots,
        Pages, Petals, Shards, Split, Brass, Straw, Grit, Damp, Leaves
    }
    const string Source="res://assets/temple/annexes/patine/";
    readonly Dictionary<string,Image> sheets=new();
    readonly Dictionary<Art,Texture2D> cuts=new();
    readonly Node2D world;
    readonly TempleAtriumScenery scene;
    readonly Vector2 units;
    readonly bool reduced;
    readonly List<(Sprite2D Sprite, Vector2 Anchor, float Drift)> foreground=[];
    readonly List<(Sprite2D Sprite, float Phase)> glimmers=[];
    readonly List<(Sprite2D Sprite, Vector2 Foot, Vector2 Size)> tall=[];
    readonly GradientTexture2D wash=new()
    {
        Width=192,Height=192,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
        Gradient=new Gradient{Offsets=[0,.30f,.65f,1],Colors=[Colors.White,new(1,1,1,.65f),new(1,1,1,.13f),new(1,1,1,0)]}
    };
    readonly CanvasItemMaterial add=new(){BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
    float time;
    // Draw on the plate in insertion order, below every ground find (-1999).
    const int Floor=-2000, Surface=-2000, Walls=-2000, Front=2050;
    internal AnnexArt(string room, Node2D parent, TempleAtriumScenery scenery, Vector2 extent, bool still)
    {
        world=parent;scene=scenery;units=extent/new Vector2(1672,941);reduced=still;
        // A cool wash in the corners keeps the central stone and passage legible.
        foreach(var x in new[]{-32,1704})
        {
            Shade(x,516,670,1580,.58f);
            Shade(x,922,932,470,.65f);
        }
        Shade(836,994,2480,350,.40f);
        foreach(var piece in scene.Pieces)
        {
            var p=piece.Foot/units;
            if(piece.Radius.X>0) Shade(p.X,p.Y-2,piece.Size.X/units.X*1.72f,33,.52f);
            if(piece.Group=="luminaires") Fire(p.X,p.Y-19,110,.30f);
        }
        switch(room)
        {
            case "bibliotheque": Library();break;
            case "quartiers": PrayerRoom();break;
            case "culte": Shrine();break;
            case "atelier": Workshop();break;
            case "reserves": Stores();break;
            case "chambre-cachee": Chamber();break;
        }
        foreach(var sheet in sheets.Values)sheet.Dispose();
        sheets.Clear();
    }
    Texture2D Cut(Art art)
    {
        if(cuts.TryGetValue(art,out var cut))return cut;
        int n=(int)art;
        var (sheet,rect)=art switch
        {
            <=Art.Moon=>("motifs",new Rect2(n%3*512,n/3*512,512,512)),
            Art.Desk=>("mobilier",new Rect2(24,7,376,396)),
            Art.Books=>("mobilier",new Rect2(418,74,405,305)),
            Art.Tiles=>("mobilier",new Rect2(848,52,401,312)),
            Art.Kneeler=>("mobilier",new Rect2(44,426,326,380)),
            Art.SunAltar=>("mobilier",new Rect2(397,386,444,416)),
            Art.Candles=>("mobilier",new Rect2(854,422,375,378)),
            Art.Press=>("mobilier",new Rect2(0,835,386,406)),
            Art.Sacks=>("mobilier",new Rect2(390,830,425,424)),
            Art.NightAltar=>("mobilier",new Rect2(827,830,427,401)),
            Art.Banner=>("ornements",new Rect2(101,0,243,449)),
            Art.Column=>("ornements",new Rect2(520,0,193,451)),
            Art.Lamp=>("ornements",new Rect2(892,0,304,451)),
            Art.Vine=>("ornements",new Rect2(0,451,413,388)),
            Art.Shelf=>("ornements",new Rect2(419,462,415,351)),
            Art.Volumes=>("ornements",new Rect2(837,496,417,280)),
            Art.Rail=>("ornements",new Rect2(0,846,381,401)),
            Art.Sun=>("ornements",new Rect2(394,884,464,268)),
            Art.Roots=>("ornements",new Rect2(869,840,385,414)),
            _=>("sol",new Rect2((n-(int)Art.Pages)%3*418,(n-(int)Art.Pages)/3*418,418,418))
        };
        if(!sheets.TryGetValue(sheet,out var atlas))
        {
            sheets[sheet]=atlas=GD.Load<Texture2D>(Source+sheet+".webp").GetImage();
            if(atlas.IsCompressed())atlas.Decompress();
        }
        // Filter each cut on its own. A mip taken from the whole sheet leaks adjacent props.
        using var img=atlas.GetRegion((Rect2I)rect);
        img.GenerateMipmaps();
        return cuts[art]=ImageTexture.CreateFromImage(img);
    }
    Sprite2D Paint(Art art,float x,float y,float width,float height,int layer,float alpha=1,bool mirror=false,float angle=0)
    {
        var tex=Cut(art);
        var s=new Sprite2D{Name=art.ToString(),Texture=tex,Position=new Vector2(x,y)*units,
            Scale=units*new Vector2(width,height)/tex.GetSize(),FlipH=mirror,ZIndex=layer,Rotation=angle,
            Modulate=new Color(1,.94f,.99f,alpha),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
        world.AddChild(s);
        return s;
    }
    // Project the motif on the paving, with the same light and grain as the original plate.
    void Inlay(Art art,float x,float y,float w,float h,float opacity,float rot=0)
    {
        var inlay=Paint(art,x,y,w,h,Floor,opacity,false,rot);
        var mat=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform sampler2D stone : source_color, filter_linear;
            uniform vec2 extent;
            uniform vec2 origin;
            uniform vec2 projected_x;
            uniform vec2 projected_y;
            varying vec2 floor_uv;
            varying float strength;
            void vertex(){strength=COLOR.a;floor_uv=(origin+VERTEX.x*projected_x+VERTEX.y*projected_y)/extent;}
            void fragment(){
                vec2 uv=UV;
                uv.x=.5+(uv.x-.5)*(1.0+.11*(.5-uv.y));
                vec4 ink=texture(TEXTURE,uv);
                vec3 paving=texture(stone,floor_uv).rgb;
                float brightness=dot(paving,vec3(.30,.58,.12));
                vec3 albedo=ink.rgb*(.62+brightness*.88)+paving*.09;
                COLOR=vec4(mix(albedo,paving,.08),ink.a*strength);
            }
            """}};
        mat.SetShaderParameter("stone",scene.Plate);
        mat.SetShaderParameter("extent",units*new Vector2(1672,941));
        mat.SetShaderParameter("origin",inlay.Position);
        mat.SetShaderParameter("projected_x",inlay.Transform.X);
        mat.SetShaderParameter("projected_y",inlay.Transform.Y);
        inlay.Material=mat;
    }
    void Scatter(Art art,float x,float y,float w,float angle=0,float opacity=.8f)=>
        Paint(art,x,y,w,w*.59f,Surface,opacity,angle<0,angle);
    void Shade(float x,float y,float w,float h,float opacity,float angle=0)=>
        Wash(x,y,w,h,new(.034f,.015f,.074f,opacity),angle,-1450);
    Sprite2D Wash(float x,float y,float width,float height,Color tint,float angle,int z)
    {
        var s=new Sprite2D{Name="Lavis",Position=units*new Vector2(x,y),Texture=wash,
            Scale=units*new Vector2(width,height)/wash.GetSize(),Rotation=angle,Modulate=tint,ZIndex=z};
        world.AddChild(s);return s;
    }
    void Fire(float x,float y,float size,float alpha)
    {
        var s=Wash(x,y,size,size,new(1,.46f,.13f,alpha),0,1660);s.Material=add;
        glimmers.Add((s,x*.31f+y*.17f));
        var halo=Wash(x,y,size*2.35f,size*1.31f,new(1,.37f,.09f,alpha*.29f),0,-1020);halo.Material=add;
    }
    void Beam(float x,float y,float w,float h,float angle,float intensity,Color color)
    {
        var s=Wash(x,y,w,h,new Color(color,intensity),angle,1690);s.Material=add;
    }
    // Re-dress only static decorations, preserving their original contact point and Y order.
    void Dress(string id,Art art,float width,float height,bool mirror=false)
    {
        var p=scene.Pieces.Single(e=>e.Id==id);
        var sprite=p.Sprite;
        if(p.Drift!=0||id.StartsWith("livre-"))throw new InvalidDataException("Décor mobile ou interactif "+id);
        var size=units*new Vector2(width,height);
        sprite.Texture=Cut(art);sprite.Scale=size/sprite.Texture.GetSize();sprite.FlipH=mirror;
        sprite.Position=p.Foot-new Vector2(size.X*.5f,size.Y);
        var anchor=p.Foot/units;
        Shade(anchor.X,anchor.Y-3,width*1.55f,width*.35f,.48f);
        if(height>66)
        {
            Shade(anchor.X+width*.29f,anchor.Y+5,width*1.8f,width*.33f,.34f,.21f);
            tall.Add((sprite,p.Foot,size));
        }
    }
    void Frame(Art art,float x,float y,float w,float h,bool flip=false,float drift=1)
    {
        var s=Paint(art,x,y,w,h,Front,1,flip);
        s.Modulate=new Color(.49f,.43f,.57f);
        foreground.Add((s,s.Position,drift));
    }
    void Lamp(float x,float bottom,float w)
    {
        Paint(Art.Lamp,x,bottom-w*.75f,w,w*1.5f,1600);
        Fire(x,bottom-w*.24f,154,.54f);
    }
    void Banner(float x,float y,float w,float h)=>Paint(Art.Banner,x,y,w,h,Walls,.93f);
    static readonly Color Honey=new(1,.62f,.33f), Ice=new(.35f,.70f,.87f);
    internal void Update(Vector2 foot,float delta)
    {
        foreach(var (s,at,size) in tall)
        {
            // Keep the feet behind the obstacle but allow the walker to show through.
            var d=at-foot;
            float cover=d.Y>0 && d.Y<size.Y-12 ? Mathf.Clamp((size.X*.55f+13-Mathf.Abs(d.X))/25,0,1):0;
            float alpha=1-.55f*cover;
            s.SelfModulate=new Color(1,1,1,reduced?alpha:Mathf.MoveToward(s.SelfModulate.A,alpha,delta*6));
        }
        var travel=(foot/units-new Vector2(836,470))*new Vector2(-.018f,-.015f);
        foreach(var (s,at,drift) in foreground)
        {
            if(!reduced)s.Position=at+travel*units*drift;
            var bounds=s.GetRect();
            var point=(foot-s.Position-units*new Vector2(0,30))/s.Scale;
            float target=bounds.HasPoint(point)?.32f:1;
            s.SelfModulate=new Color(1,1,1,reduced?target:Mathf.MoveToward(s.SelfModulate.A,target,5*delta));
        }
        if(reduced)return;
        time+=delta;
        foreach(var (s,phase) in glimmers)
            s.SelfModulate=new Color(1,1,1,.92f+.05f*Mathf.Sin(3.2f*time+phase)+.03f*Mathf.Sin(6.7f*time+phase*2));
    }

    void Library()
    {
        Inlay(Art.Compass,844,529,482,274,.58f);
        Dress("fouilles-1",Art.Desk,115,99);
        Dress("fouilles-2",Art.Desk,116,100,true);
        Dress("fouilles-3",Art.Books,114,69);
        Dress("caisses-8",Art.Books,89,55,true);
        Dress("autels-4",Art.Books,98,63,true);
        Dress("steles-5",Art.Volumes,85,54);
        Paint(Art.Sun,1248,190,154,87,Walls,.93f);
        Paint(Art.Volumes,1249,285,150,76,Walls,.88f);
        Paint(Art.Vine,1020,79,217,180,Walls,.84f);
        Paint(Art.Vine,422,100,170,193,Walls,.80f,true);
        Scatter(Art.Pages,438,514,142,.15f);
        Scatter(Art.Pages,318,731,125,-.29f);
        Scatter(Art.Pages,1197,521,130,-.18f);
        Scatter(Art.Pages,1290,662,91,.25f);
        Scatter(Art.Leaves,480,382,121,.4f,.55f);
        Scatter(Art.Leaves,207,475,170,.28f,.55f);
        Scatter(Art.Grit,1436,800,189,-.21f);
        Scatter(Art.Split,542,844,219,-.12f,.60f);
        Shade(1210,351,884,209,.35f);
        Beam(357,331,1056,149,.465f,.14f,Honey);
        Beam(453,275,1115,58,.455f,.11f,Honey);
        Frame(Art.Rail,83,921,308,265);
        Frame(Art.Vine,50,53,249,351,true);
        Frame(Art.Rail,1605,937,351,281,true,.8f);
        Frame(Art.Vine,1643,25,244,338);
    }
    void Shrine()
    {
        Inlay(Art.Rose,837,606,652,367,.79f);
        Dress("autels-1",Art.SunAltar,188,153);
        Dress("colonnes-4",Art.Column,83,240);
        Dress("colonnes-5",Art.Column,83,240,true);
        Dress("caisses-8",Art.Kneeler,61,73);
        Dress("fouilles-10",Art.Kneeler,72,80,true);
        Dress("ceramiques-6",Art.Candles,53,48);
        Dress("ceramiques-7",Art.Candles,53,48,true);
        Paint(Art.Sun,940,191,202,115,Walls);
        Banner(640,209,82,167);Banner(1252,209,82,167);
        Lamp(154,200,97);Lamp(1518,200,97);
        Fire(777,325,192,.39f);Fire(897,325,192,.39f);
        Fire(592,422,101,.36f);Fire(1072,422,101,.36f);
        Scatter(Art.Petals,615,484,191,-.15f);
        Scatter(Art.Petals,1065,490,169,.1f);
        Scatter(Art.Petals,702,740,213,-.29f);
        Scatter(Art.Petals,984,794,105,.24f);
        Scatter(Art.Petals,282,717,126,-.28f);
        Scatter(Art.Grit,1395,695,169,.08f);
        Scatter(Art.Shards,361,620,87,.09f);
        Scatter(Art.Split,1072,708,294,.15f,.56f);
        Shade(830,415,702,134,.43f);
        Beam(550,250,1012,260,.55f,.15f,Honey);
        Beam(501,244,1023,56,.56f,.105f,Honey);
        Frame(Art.Rail,68,949,391,355);
        Frame(Art.Rail,1604,949,391,355,true);
        Frame(Art.Banner,22,44,174,464);
        Frame(Art.Banner,1650,44,174,464,true);
    }
    void PrayerRoom()
    {
        // The marble benches, votive lamps and statue belong to the prayer scene.
        // Leave the central approach, companions and tablet unobstructed.
        Inlay(Art.Carpet,836,711,402,326,.68f);
        Scatter(Art.Petals,754,562,144,-.07f);
        Scatter(Art.Petals,926,575,118,.19f);
        Scatter(Art.Petals,657,666,161,.41f);
        Scatter(Art.Petals,1021,813,144,-.38f);
        Scatter(Art.Leaves,251,589,100,.32f,.58f);
        Scatter(Art.Leaves,1446,725,152,-.17f,.68f);
        Scatter(Art.Split,454,778,213,-.19f,.44f);
        Scatter(Art.Grit,1155,615,121,.3f,.62f);
        Shade(836,527,580,59,.36f);
        Fire(719,470,106,.39f); Fire(949,470,106,.39f);
        Beam(504,233,965,137,.70f,.12f,Honey);
        Beam(448,268,816,67,.70f,.09f,Honey);
        Frame(Art.Vine,1636,40,306,395);
        Frame(Art.Vine,42,19,322,391,true);
        Frame(Art.Rail,51,965,439,324);
        Frame(Art.Rail,1621,965,439,324,true);
    }
    void Workshop()
    {
        Inlay(Art.Orrery,756,621,509,292,.72f);
        Dress("fouilles-1",Art.Press,148,104);
        Dress("fouilles-2",Art.Press,141,100,true);
        Dress("autels-5",Art.Desk,114,105);
        Dress("steles-6",Art.Books,92,55);
        Dress("caisses-7",Art.Sacks,96,92);
        Dress("colonnes-11",Art.Column,64,171);
        Paint(Art.Sun,976,161,142,87,Walls,.89f);
        Paint(Art.Shelf,265,261,114,106,Walls);
        Paint(Art.Volumes,588,281,105,66,Walls,.82f,true);
        Banner(974,262,68,123);
        Lamp(623,178,88);Lamp(1054,178,88);
        Fire(453,411,262,.22f);Fire(1158,422,258,.21f);
        Scatter(Art.Brass,513,476,126,.31f);
        Scatter(Art.Brass,1081,519,126,-.19f);
        Scatter(Art.Pages,1091,471,92,-.27f);
        Scatter(Art.Pages,335,551,92,-.14f);
        Scatter(Art.Shards,1355,598,114,.25f);
        Scatter(Art.Brass,412,786,107,-.11f);
        Scatter(Art.Split,1054,743,325,.08f,.75f);
        Scatter(Art.Grit,1410,802,211,.12f);
        Scatter(Art.Grit,1037,678,128,.1f);
        Scatter(Art.Split,269,682,233,.1f,.60f);
        Shade(800,347,1200,152,.56f);
        Shade(1540,428,580,640,.57f);
        Beam(780,572,804,403,0,.098f,Honey);
        Frame(Art.Rail,97,935,470,278);
        Frame(Art.Rail,1577,946,407,291,true);
        Frame(Art.Roots,1633,26,232,300,true);
        Frame(Art.Vine,41,38,227,233);
    }
    void Stores()
    {
        Inlay(Art.Mat,441,570,392,227,.54f,-.08f);
        Inlay(Art.Mat,1280,528,287,156,.37f,.14f);
        Dress("caisses-1",Art.Sacks,135,125);
        Dress("caisses-3",Art.Tiles,91,59,true);
        Dress("caisses-4",Art.Sacks,145,131,true);
        Dress("caisses-6",Art.Sacks,126,108);
        Dress("fouilles-7",Art.Shelf,148,115);
        Dress("autels-13",Art.Press,98,81);
        Dress("fouilles-8",Art.Sacks,127,121,true);
        Dress("steles-12",Art.Books,76,45);
        Paint(Art.Volumes,484,245,149,75,Walls,.75f);
        Paint(Art.Shelf,1175,268,146,99,Walls,.91f,true);
        Banner(837,249,81,158);
        Paint(Art.Vine,405,126,217,204,Walls,.7f);
        Paint(Art.Roots,1279,81,190,223,Walls,.66f,true);
        Lamp(612,179,93);
        foreach(var x in new[]{71,1598})
            Beam(x,225,370,545,0,.29f,Ice);
        Beam(850,566,334,895,1.58f,.10f,Honey);
        Scatter(Art.Shards,453,760,140,.18f);
        Scatter(Art.Shards,1328,657,108,-.14f);
        Scatter(Art.Straw,351,723,183,-.09f);
        Scatter(Art.Straw,408,561,207,.24f);
        Scatter(Art.Straw,533,496,126,-.33f);
        Scatter(Art.Straw,1210,488,157,-.13f);
        Scatter(Art.Damp,636,692,326,-.08f,.34f);
        Scatter(Art.Grit,1372,788,222,.12f);
        Scatter(Art.Split,721,672,312,-.06f,.62f);
        Shade(864,380,1500,190,.58f);
        Frame(Art.Sacks,69,958,356,338);
        Frame(Art.Sacks,1619,956,333,334,true);
        Frame(Art.Roots,36,37,240,428);
        Frame(Art.Vine,1640,44,238,338);
    }
    void Chamber()
    {
        // Preserve the six drifting lights and the player's lantern. Only
        // change the cool ambient wash so the edges survive outside the pools.
        world.GetNode<CanvasModulate>("NocturneFolie").Color=new(.25f,.31f,.50f);
        Inlay(Art.Moon,836,609,688,395,.83f);
        Dress("autels-1",Art.NightAltar,185,158);
        Dress("colonnes-4",Art.Column,90,232);
        Dress("fouilles-10",Art.Tiles,96,64);
        Dress("caisses-11",Art.Tiles,91,65);
        Paint(Art.Roots,662,113,317,348,Walls,.90f);
        Paint(Art.Roots,1047,73,276,310,Walls,.86f,true);
        Paint(Art.Roots,283,117,292,308,Walls,.81f,true);
        Paint(Art.Roots,1418,65,283,327,Walls,.84f);
        Scatter(Art.Damp,417,569,403,.09f,.45f);
        Scatter(Art.Damp,1207,523,410,-.21f,.47f);
        Scatter(Art.Damp,684,445,313,.15f,.47f);
        Scatter(Art.Split,1044,405,381,-.72f,.81f);
        Scatter(Art.Split,611,803,374,-.35f,.86f);
        Scatter(Art.Shards,1128,646,120,.21f);
        Scatter(Art.Grit,1281,583,193,-.16f);
        Scatter(Art.Grit,486,735,267,.06f);
        Scatter(Art.Leaves,300,619,155,.07f);
        Scatter(Art.Tiles,1445,773,135,-.21f);
        Frame(Art.Roots,1611,106,389,494,true);
        Frame(Art.Roots,63,59,391,584);
        Frame(Art.Rail,37,942,411,334);
        Frame(Art.Rail,1621,955,352,322,true);
    }
}
