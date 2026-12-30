using Godot;
using System.Text.Json;

/// <summary>The approved corridor plate, registered occlusion layers, a
/// continuous stone path and local blue-to-gold illumination.</summary>
internal sealed class CorridorScenery
{
    internal readonly Vector2 Extent,Entrance,Arrival,Exit;
    readonly Vector2[] floor;
    readonly bool reduced;
    readonly Dictionary<string,Node2D> layers=[];
    readonly ShaderMaterial paint;
    readonly List<PointLight2D> blue=[],warm=[];
    readonly List<(Sprite2D Sprite,Vector2 Origin)> fringe=[];
    readonly Vector2[] motes;
    readonly Texture2D brush;
    readonly Node2D goldWash,particles;
    internal readonly AmbientLife Life;
    readonly CanvasModulate ambient;
    readonly PointLight2D lantern;
    readonly Sprite2D shadow;
    readonly ExplorationPassageMarker backMarker,forwardMarker;
    internal bool PassageMarkersVisible {get;set;}=true;
    float time,lightLevel;
    internal float LightLevel=>lightLevel;
    internal int LayerCount=>layers.Values.Count(l=>l.GetChildCount()>0);
    internal CampGrid Grid {get;}
    static Vector2 P(JsonElement a)=>new(a[0].GetSingle(),a[1].GetSingle());
    static Vector2[] Poly(JsonElement a)=>a.EnumerateArray().Select(P).ToArray();
    bool Walkable(Vector2 p)=>Geometry2D.IsPointInPolygon(p,floor);
    internal bool Can(Vector2 p)=>Grid.Can(p);
    internal Vector2[] Path(Vector2 from,Vector2 to)=>Grid.Path(from,to,(a,b)=>{
        int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/.75f));
        for(int i=1;i<=n;i++)if(!Can(a.Lerp(b,i/(float)n)))return false;
        return true;
    });
    internal static float Illumination(float normalizedX)=>.18f+.82f*Mathf.SmoothStep(.04f,1,Mathf.Clamp(normalizedX,0,1));

    internal CorridorScenery(Node2D world,JsonElement d,bool reduced)
    {
        this.reduced=reduced;
        Extent=new(d.GetProperty("width").GetSingle(),d.GetProperty("height").GetSingle());
        Entrance=P(d.GetProperty("entrance"));Arrival=P(d.GetProperty("arrival"));Exit=P(d.GetProperty("exit"));
        floor=Poly(d.GetProperty("floor"));motes=Poly(d.GetProperty("motes"));
        const int unit=8;int cols=(int)Extent.X/unit+1,rows=(int)Extent.Y/unit+1;
        var mask=new bool[cols*rows];
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)mask[y*cols+x]=Walkable(new(x*unit,y*unit));
        Grid=new(cols,rows,unit,mask,Walkable);
        if(!Can(Entrance)||!Can(Arrival)||!Can(Exit)||Path(Arrival,Exit).Length<100)
            throw new InvalidDataException("Le corridor exige un sol continu d'un seuil à l'autre.");
        Node2D Layer(string name)
        {
            var n=new Node2D{Name="Calque"+name};layers.Add(name,n);world.AddChild(n);return n;
        }
        var plate=GD.Load<Texture2D>("res://assets/temple/corridor/architecture.webp");
        if(plate.GetSize()!=Extent)throw new InvalidDataException("Peinture du corridor mal enregistrée.");
        paint=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform float illumination=0.18;
            void fragment(){
                vec4 c=texture(TEXTURE,UV);
                float right=smoothstep(.43,1.0,UV.x);
                float gold=right*illumination;
                vec3 rich=c.rgb*(1.0+.11*gold)+vec3(.055,.032,.006)*gold*sqrt(max(c.r,.0));
                COLOR=vec4(clamp(rich,0.0,1.0),c.a);
            }
            """}};
        var unshaded=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
        var additive=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
        Layer("Architecture").AddChild(new Sprite2D{Texture=plate,Centered=false,ZIndex=-2000,Material=paint});
        void Cut(string name,Vector2[] poly,int z)
            =>Layer(name).AddChild(new Polygon2D{Polygon=poly,UV=poly,Texture=plate,ZIndex=z,Material=paint,
                TextureFilter=CanvasItem.TextureFilterEnum.Linear,Antialiased=false});
        Cut("Sol",floor,-1999);
        foreach(var cut in d.GetProperty("cuts").EnumerateArray())
        {
            var name=cut.GetProperty("name").GetString()!;
            var root=P(cut.GetProperty("foot"));
            Cut(name,Poly(cut.GetProperty("polygon")),TempleAtriumScenery.Depth(root.Y));
        }
        // Separate alpha-cut foreground elements move slightly in screen space,
        // never the registered floor or the architectural occlusion masks.
        var propLayer=Layer("Elements");
        var foliage=GD.Load<Texture2D>("res://assets/temple/corridor/fougere.webp");
        foreach(var prop in d.GetProperty("props").EnumerateArray())
        {
            var at=P(prop.GetProperty("at"));float width=prop.GetProperty("width").GetSingle();
            var tex=foliage;
            var size=tex.GetSize()*(width/tex.GetWidth());
            var sprite=new Sprite2D{Texture=tex,Centered=false,Scale=size/tex.GetSize(),
                FlipH=prop.GetProperty("mirror").GetBoolean(),ZIndex=TempleAtriumScenery.Depth(at.Y)+3,
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                Modulate=new Color(.79f,.91f,1f).Lerp(new Color(1f,.96f,.80f),Illumination(at.X/Extent.X))};
            var pos=at-new Vector2(size.X/2,size.Y);sprite.Position=pos;propLayer.AddChild(sprite);fringe.Add((sprite,pos));
        }
        AmbientFoliage.Attach(fringe.Select(p=>p.Sprite),reduced,strength:.008f,maximum:4);
        using(var image=Image.CreateEmpty(96,96,false,Image.Format.Rgba8))
        {
            for(int y=0;y<96;y++)for(int x=0;x<96;x++){
                var p=new Vector2((x-47.5f)/48,(y-47.5f)/48);
                image.SetPixel(x,y,new(1,1,1,Mathf.Pow(Mathf.Max(0,1-p.LengthSquared()),2.8f)));
            }
            brush=ImageTexture.CreateFromImage(image);
        }
        var blueLayer=Layer("LumieresBleues");
        ambient=new CanvasModulate();blueLayer.AddChild(ambient);
        foreach(var at in Poly(d.GetProperty("blueLights")))blue.Add(Light(blueLayer,at,new(.28f,.84f,1f),3.7f,.55f));
        lantern=Light(blueLayer,Arrival,new(1,.73f,.45f),3.4f,.72f);
        var warmLayer=Layer("LumiereOr");
        foreach(var at in Poly(d.GetProperty("warmLights")))warm.Add(Light(warmLayer,at,new(1f,.88f,.58f),5.5f,.69f));
        goldWash=new Node2D{ZIndex=-1997,Material=additive};warmLayer.AddChild(goldWash);
        goldWash.Draw+=()=>{
            var at=Exit-new Vector2(30,170);
            goldWash.DrawTextureRect(brush,new Rect2(at-new Vector2(490,300),new(980,600)),false,new Color(1,.82f,.40f,.25f*lightLevel));
            goldWash.DrawTextureRect(brush,new Rect2(at-new Vector2(750,420),new(1500,840)),false,new Color(1,.81f,.46f,.11f*lightLevel));
        };
        particles=new Node2D{ZIndex=1500,Material=additive};Layer("Particules").AddChild(particles);
        particles.Draw+=()=>{
            for(int i=0;i<78;i++)
            {
                var origin=motes[i%motes.Length];float t=i*2.399f+time*(.17f+i%5*.03f);
                var pos=origin+new Vector2(Mathf.Sin(t)*(16+i%7*9),Mathf.Cos(t*.83f)*(12+i%4*8));
                float glow=Illumination(origin.X/Extent.X);
                var color=new Color(.30f,.82f,1f,.48f).Lerp(new Color(1,.87f,.52f,.60f),glow);
                color.A*=.62f+.30f*Mathf.Sin(t*1.7f);
                particles.DrawCircle(pos,1.4f+i%3*.45f,color,true,-1,true);
            }
        };
        Life=new(particles,AmbientLife.Room.Corridor,Extent,reduced);
        var floorEffects=Layer("SeuilOmbre");
        shadow=new Sprite2D{Texture=brush,Scale=new(.51f,.20f),Modulate=new(.015f,.013f,.029f,.6f),Material=unshaded,ZIndex=-1996};
        floorEffects.AddChild(shadow);
        backMarker=new(floorEffects,"Faille",Arrival,Entrance,Grid,reduced);
        forwardMarker=new(floorEffects,"Sortie",Arrival,Exit,Grid,reduced);
        if(LayerCount!=16)throw new InvalidDataException("Les seize calques du corridor doivent être visibles et enregistrés.");
        Update(Arrival,Arrival,false,0);
    }
    PointLight2D Light(Node parent,Vector2 at,Color color,float radius,float energy)
    {
        var l=new PointLight2D{Texture=brush,Position=at,Color=color,TextureScale=radius,Energy=energy,ShadowEnabled=false,RangeZMin=-4096,RangeZMax=4096};
        parent.AddChild(l);return l;
    }
    internal void Update(Vector2 foot,Vector2 focus,bool flip,float dt)
    {
        if(!reduced)time+=dt;
        lightLevel=Illumination(foot.X/Extent.X);
        paint.SetShaderParameter("illumination",lightLevel);
        ambient.Color=new Color(.40f,.48f,.60f).Lerp(new Color(.83f,.77f,.64f),lightLevel);
        for(int i=0;i<blue.Count;i++)blue[i].Energy=.56f*(1-.45f*lightLevel)*(.97f+.03f*Mathf.Sin(time*1.3f+i));
        for(int i=0;i<warm.Count;i++)warm[i].Energy=.16f+.33f*lightLevel;
        lantern.Position=foot+new Vector2(flip?-20:20,-40);lantern.Energy=.70f*(1-.55f*lightLevel);shadow.Position=foot+new Vector2(0,3);
        foreach(var prop in fringe)prop.Sprite.Position=prop.Origin+(reduced?Vector2.Zero:new Vector2((focus.X-Extent.X/2)*.024f,0));
        backMarker.Update(time,PassageMarkersVisible);forwardMarker.Update(time,PassageMarkersVisible);goldWash.QueueRedraw();particles.QueueRedraw();
    }
}
