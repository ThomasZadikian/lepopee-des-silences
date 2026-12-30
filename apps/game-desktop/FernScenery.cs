using Godot;
using System.Text.Json;

/// <summary>Registered painted layers of the approved Faille composition. Footprints,
/// waterways and stepping stones are authored in the same painting coordinates.</summary>
internal sealed class FernScenery
{
    internal static readonly string[] Names=["Fond","Voûte","Eau","Gués","FougèresGauche","ÎlotCentral","FougèreGéante","RiveDroite",
        "AvantPlanGauche","AvantPlanCentre","AvantPlanDroit","Inscriptions","Lumières","Particules","Seuils","Ombres"];
    readonly Dictionary<string,Node2D> layers;
    readonly Texture2D plate,brush;
    readonly bool reduced;
    readonly ShaderMaterial waterMaterial;
    readonly List<ShaderMaterial> leaves=[];
    readonly List<PointLight2D> fixedLights=[];
    readonly List<(Sprite2D Sprite,Vector2 Origin)> fringe=[];
    readonly List<(PointLight2D Light,Sprite2D Halo,Vector2 Origin)> floating=[];
    readonly Sprite2D shadow;
    readonly PointLight2D lantern;
    readonly Node2D spores,reflections;
    internal readonly AmbientLife Life;
    readonly ExplorationPassageMarker marker,exitMarker;
    internal bool ExitConnected {get;set;}
    internal bool PassageMarkersVisible {get;set;}=true;
    readonly Vector2[][] banks,obstacles;
    internal readonly Vector2[][] Crossings;
    internal readonly Vector2 Extent,Entrance,Arrival,Exit,ReturnStand;
    internal readonly Vector2[] Runes;
    internal CampGrid Grid {get;private set;}=null!;
    internal bool EntranceBlocked {get;private set;}
    static readonly Vector2[] CollapseFootprint=[new(36,460),new(184,460),new(200,510),new(195,557),new(146,568),new(63,550)];
    internal int LayerCount=>layers.Values.Count(l=>l.GetChildCount()>0);
    float time;
    static Vector2 P(JsonElement a)=>new(a[0].GetSingle(),a[1].GetSingle());
    static Vector2[] Poly(JsonElement a)=>a.EnumerateArray().Select(P).ToArray();
    static Vector2[][] Polys(JsonElement a)=>a.EnumerateArray().Select(Poly).ToArray();
    static bool In(Vector2 p,Vector2[] poly)=>Geometry2D.IsPointInPolygon(p,poly);
    internal bool Walkable(Vector2 p)=>(!EntranceBlocked||!In(p,CollapseFootprint))&&!obstacles.Any(o=>In(p,o))&&(banks.Any(b=>In(p,b))||Crossings.Any(c=>In(p,c)));
    internal bool Can(Vector2 p)=>Grid.Can(p);
    internal Vector2[] Path(Vector2 from,Vector2 to)=>Grid.Path(from,to,(a,b)=>
    {
        int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/.75f));
        for(int i=1;i<=n;i++)if(!Can(a.Lerp(b,i/(float)n)))return false;
        return true;
    });
    internal FernScenery(Node2D world,JsonElement d,bool reduced)
    {
        this.reduced=reduced;Extent=new(d.GetProperty("width").GetSingle(),d.GetProperty("height").GetSingle());
        Entrance=P(d.GetProperty("entrance"));Arrival=P(d.GetProperty("arrival"));ReturnStand=P(d.GetProperty("returnStand"));Exit=P(d.GetProperty("exit"));
        Runes=Poly(d.GetProperty("runes"));banks=Polys(d.GetProperty("banks"));obstacles=Polys(d.GetProperty("obstacles"));Crossings=Polys(d.GetProperty("crossings"));
        plate=GD.Load<Texture2D>("res://assets/temple/faille/architecture.webp");
        if(plate.GetSize()!=Extent)throw new InvalidDataException("Dimensions de la Faille incompatibles.");
        layers=Names.ToDictionary(n=>n,n=>new Node2D{Name="Calque"+n});
        foreach(var layer in layers.Values)world.AddChild(layer);
        var unshaded=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
        var additive=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
        layers["Fond"].AddChild(new Sprite2D{Texture=plate,Centered=false,ZIndex=-2000,Material=unshaded});
        // Registered painted sections preserve the approved source image. The
        // foreground plants are independent overdraws ordered by their roots.
        Polygon2D Cut(string group,Vector2[] poly,int z,Material material)
        {
            var n=new Polygon2D{Polygon=poly,UV=poly,Texture=plate,ZIndex=z,Material=material,
                TextureFilter=CanvasItem.TextureFilterEnum.Linear,Antialiased=false};
            layers[group].AddChild(n);return n;
        }
        Cut("Voûte",[new(0,0),new(1672,0),new(1672,140),new(1380,133),new(1000,120),new(600,150),new(0,220)],-1999,unshaded);
        waterMaterial=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform float clock=0.0;
            void fragment(){
                vec4 c=texture(TEXTURE,UV);
                float cyan=smoothstep(.04,.25,c.g-c.r)*smoothstep(.025,.19,c.b-c.r);
                vec2 flow=vec2(sin(UV.y*42.0+clock*1.9),cos(UV.x*31.0-clock*1.6))*TEXTURE_PIXEL_SIZE*1.65;
                vec4 q=texture(TEXTURE,UV+flow*cyan);
                COLOR=mix(c,q,cyan*.58)*vec4(1.0,1.0+.035*cyan*sin(clock*1.2+UV.y*35.0),1.0,1.0);
            }
            """}};
        Cut("Eau",Poly(d.GetProperty("waterPaint")),-1998,waterMaterial);
        foreach(var crossing in Crossings)Cut("Gués",crossing,-1997,unshaded);
        foreach(var prop in d.GetProperty("plants").EnumerateArray())
        {
            var name=prop.GetProperty("name").GetString()!;
            var points=Poly(prop.GetProperty("polygon"));var root=P(prop.GetProperty("foot"));
            var mat=new ShaderMaterial{Shader=new Shader{Code="""
                shader_type canvas_item;
                render_mode unshaded;
                uniform float clock=0.0;
                void fragment(){
                    vec4 c=texture(TEXTURE,UV);
                    // Sway only green painted fronds; stone and root anchors remain fixed.
                    float g=smoothstep(.025,.18,c.g-c.r)*smoothstep(.015,.16,c.g-c.b);
                    vec2 offset=vec2(sin(clock*.9+UV.y*32.0),cos(clock*.7+UV.x*39.0))*TEXTURE_PIXEL_SIZE*1.4*g;
                    COLOR=mix(c,texture(TEXTURE,UV+offset),g*.55);
                }
                """}};
            Cut(name,points,TempleAtriumScenery.Depth(root.Y),mat);leaves.Add(mat);
        }
        // True parallax only on separate transparent, decorative foreground
        // foliage placed outside the navigable floor. Never move a collidable root.
        var atlas=GD.Load<Texture2D>("res://assets/temple/grotte/vegetation.webp");
        foreach(var (group,at,w,mirror) in new[]{("AvantPlanGauche",new Vector2(63,742),165f,false),("AvantPlanDroit",new Vector2(1480,750),164f,true)})
        {
            var sprite=new Sprite2D{Texture=new AtlasTexture{Atlas=atlas,Region=new Rect2(475,75,575,370),FilterClip=true},
                Position=at,Centered=false,Scale=Vector2.One*(w/575),FlipH=mirror,ZIndex=1700,Material=unshaded,
                Modulate=new(.65f,.75f,.81f),TextureFilter=CanvasItem.TextureFilterEnum.Linear};
            layers[group].AddChild(sprite);fringe.Add((sprite,at));
        }
        RebuildGrid();
        // Existing engravings stay painted rather than becoming large luminous glyphs.
        foreach(var at in Runes)
        {
            var box=new Rect2(at-new Vector2(26,22),new Vector2(52,44));
            Cut("Inscriptions",[box.Position,new(box.End.X,box.Position.Y),box.End,new(box.Position.X,box.End.Y)],-1996,unshaded);
        }
        brush=Brush();
        layers["Lumières"].AddChild(new CanvasModulate{Color=new(.40f,.48f,.57f)});
        foreach(var at in Poly(d.GetProperty("lightAnchors")))
            fixedLights.Add(Light(layers["Lumières"],at,new(.30f,.84f,.88f),3.7f,.80f));
        reflections=new Node2D{ZIndex=-1995,Material=additive};layers["Lumières"].AddChild(reflections);
        reflections.Draw+=()=>{
            foreach(var l in fixedLights)
                reflections.DrawTextureRect(brush,new Rect2(l.Position-new Vector2(45,28),new(90,56)),false,new(.20f,.75f,.8f,.12f*l.Energy));
        };
        foreach(var at in Poly(d.GetProperty("motes")))
        {
            var l=Light(layers["Particules"],at,new(.28f,.8f,1),2.6f,.46f);
            var halo=new Sprite2D{Texture=brush,Material=additive,Scale=new(.31f,.31f),Modulate=new(.24f,.91f,1,.65f)};
            layers["Particules"].AddChild(halo);floating.Add((l,halo,at));
        }
        spores=new Node2D{ZIndex=1600,Material=additive};layers["Particules"].AddChild(spores);
        spores.Draw+=()=>{
            for(int i=0;i<116;i++){
                var m=floating[i%floating.Count];float t=i*2.399f+time*(.17f+i%5*.04f);
                var p=m.Origin+new Vector2(Mathf.Sin(t)* (22+i%7*9),Mathf.Cos(t*.83f)*(12+i%6*7));
                float a=.25f+.30f*Mathf.Pow(.5f+.5f*Mathf.Sin(t*1.9f),2);
                spores.DrawCircle(p,1.3f+i%4*.45f,new Color(.43f,.90f,1,a),true,-1,true);
            }
        };
        Life=new(layers["Particules"],AmbientLife.Room.Fern,Extent,reduced);
        marker=new(layers["Seuils"],"Retour",Arrival,Entrance,Grid,reduced);
        exitMarker=new(layers["Seuils"],"Corridor",NativePrologueTravel.FernCorridorReturn,Exit,Grid,reduced);
        lantern=Light(layers["Lumières"],Entrance,new(1,.72f,.42f),3.8f,.85f);
        shadow=new Sprite2D{Texture=brush,Scale=new(.58f,.21f),Modulate=new(.025f,.019f,.04f,.65f),Material=unshaded,ZIndex=-1994};
        layers["Ombres"].AddChild(shadow);
        if(LayerCount!=Names.Length)throw new InvalidDataException("Seize couches de la Faille incomplètes.");
        Update(Arrival,Extent*.5f,false,0);
    }
    void RebuildGrid()
    {
        const int unit=8;int cols=(int)Extent.X/unit+1,rows=(int)Extent.Y/unit+1;
        var mask=new bool[cols*rows];
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)mask[y*cols+x]=Walkable(new(x*unit,y*unit));
        Grid=new(cols,rows,unit,mask,Walkable);
    }
    internal void BlockEntrance()
    {
        if(EntranceBlocked)return;EntranceBlocked=true;RebuildGrid();marker.Update(time,false);
    }
    PointLight2D Light(Node parent,Vector2 p,Color color,float radius,float energy)
    {
        var l=new PointLight2D{Texture=brush,Position=p,Color=color,TextureScale=radius,Energy=energy,ShadowEnabled=false,RangeZMin=-4096,RangeZMax=4096};
        parent.AddChild(l);return l;
    }
    static Texture2D Brush()
    {
        using var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            var p=new Vector2((x-31.5f)/32,(y-31.5f)/32);
            img.SetPixel(x,y,new(1,1,1,Mathf.Pow(Mathf.Max(0,1-p.LengthSquared()),2.8f)));
        }
        return ImageTexture.CreateFromImage(img);
    }
    internal void Update(Vector2 foot,Vector2 focus,bool flip,float dt)
    {
        if(!reduced)time+=dt;
        waterMaterial.SetShaderParameter("clock",time);
        foreach(var m in leaves)m.SetShaderParameter("clock",time);
        for(int i=0;i<fixedLights.Count;i++)fixedLights[i].Energy=.80f*(.93f+.07f*Mathf.Sin(time*1.2f+i));
        for(int i=0;i<floating.Count;i++){
            var m=floating[i];float t=i*2.399f+time*(.35f+.035f*i);
            var p=m.Origin+new Vector2(Mathf.Sin(t)*32,Mathf.Cos(t*.83f)*21);
            m.Light.Position=m.Halo.Position=p;m.Halo.ZIndex=TempleAtriumScenery.Depth(p.Y)+2;m.Light.Energy=.46f*(.92f+.08f*Mathf.Sin(t*2));
        }
        foreach(var (sprite,at) in fringe)sprite.Position=at+(reduced?Vector2.Zero:(focus-Extent*.5f)*.045f);
        lantern.Position=foot+new Vector2(flip?-20:20,-40);shadow.Position=foot+new Vector2(-5,3);
        marker.Update(time,PassageMarkersVisible&&!EntranceBlocked);exitMarker.Update(time,PassageMarkersVisible&&ExitConnected);reflections.QueueRedraw();spores.QueueRedraw();
    }
}
