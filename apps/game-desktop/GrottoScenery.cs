using Godot;
using System.Text.Json;

/// <summary>Isolated authored grotto prototype, in the coordinates of the
/// original painting. The sixteen groups own actual independently rendered
/// nodes; water, collisions, door, vegetation and lighting are not baked rules.</summary>
internal sealed class GrottoScenery
{
    internal static readonly string[] Names=["Architecture","Sol","Canaux","Ponts","Seuils","Porte","Racines","Rochers",
        "Fougeres","Champignons","Mousses","PremierPlan","Runes","Bioluminescence","Lucioles","Ombres"];
    internal readonly Dictionary<string,Node2D> Layers;
    internal sealed record Prop(Sprite2D Sprite,Vector2 Foot,Vector2 Size,Vector2 Radius,float Drift);
    internal sealed record Mote(Vector2 Anchor,Vector2 Extent,float Seed,PointLight2D Light,Sprite2D Halo,Sprite2D Core);
    readonly List<Prop> props=[];
    readonly List<Mote> motes=[];
    internal IReadOnlyList<Mote> Motes=>motes;
    internal readonly Rect2[] Water,Bridges;
    internal readonly CampGrid Grid;
    internal readonly int WalkableCells;
    internal readonly Vector2 Extent,Entrance,Arrival,DoorApproach;
    internal readonly Vector2[] RuneAnchors;
    internal readonly Polygon2D Door;
    readonly Texture2D plate,vegetation,brush;
    readonly bool still;
    readonly Node2D waterPass,sporePass,redSmoke;
    internal readonly AmbientLife Life;
    readonly Prop anomalousPlant;
    readonly Sprite2D heroShadow;
    readonly PointLight2D lantern;
    readonly Node2D[] runes;
    readonly List<PointLight2D> wallLights=[];
    readonly ExplorationPassageMarker returnMarker,fernMarker;
    internal bool PassageMarkersVisible {get;set;}=true;
    internal bool FernPassageAvailable {get;set;}=true;
    readonly ShaderMaterial redPaint,doorPaint,gasPaint;
    readonly Node2D gasPass;
    float gasMix,doorMix;
    readonly CanvasModulate ambient;
    float redMix,plantShake;
    bool plantEmerged;
    internal float RedMix=>redMix;
    internal bool PlantEmerged=>plantEmerged;
    internal Rect2 PlantBounds=>new(anomalousPlant.Sprite.Position,anomalousPlant.Size);
    internal Vector2 PlantFoot=>anomalousPlant.Foot;
    readonly CanvasItemMaterial unshaded=new(){LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
    readonly CanvasItemMaterial additive=new(){LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
    float time;
    internal int LayerCount=>Layers.Values.Count(l=>l.GetChildCount()>0);
    internal bool IsWater(Vector2 p)=>Water.Any(r=>r.HasPoint(p))&&!Bridges.Any(r=>r.HasPoint(p));
    internal bool DoorClosed=>doorMix<.999f;
    internal float DoorOpening=>doorMix;
    internal float GasMix=>gasMix;
    internal int LightCount=>wallLights.Count+motes.Count+1;

    static Vector2 P(JsonElement a)=>new(a[0].GetSingle(),a[1].GetSingle());
    static Rect2 R(JsonElement a)=>new(a[0].GetSingle(),a[1].GetSingle(),a[2].GetSingle(),a[3].GetSingle());
    static Texture2D Load(string name)=>GD.Load<Texture2D>("res://assets/temple/grotte/"+name+".webp")
        ??throw new InvalidDataException("Ressource de grotte absente : "+name);

    static Texture2D LoadMipped(string name)
    {
        using var img=Load(name).GetImage();
        if(img.IsCompressed())img.Decompress();
        if(!img.HasMipmaps())img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    internal GrottoScenery(Node2D parent,JsonElement data,bool reduced)
    {
        still=reduced;Extent=new(data.GetProperty("width").GetSingle(),data.GetProperty("height").GetSingle());
        Entrance=P(data.GetProperty("entrance"));Arrival=P(data.GetProperty("arrival"));DoorApproach=P(data.GetProperty("doorApproach"));
        Water=data.GetProperty("water").EnumerateArray().Select(R).ToArray();
        Bridges=data.GetProperty("bridges").EnumerateArray().Select(R).ToArray();
        RuneAnchors=data.GetProperty("runes").EnumerateArray().Select(P).ToArray();
        if(Water.Length!=2||Bridges.Length!=4||RuneAnchors.Length!=4||!Water[0].Intersects(Water[1]))
            throw new InvalidDataException("La grotte doit avoir deux canaux croisés, quatre ponts et quatre runes.");
        Layers=Names.ToDictionary(name=>name,name=>new Node2D{Name="Calque"+name});
        foreach(var layer in Layers.Values)parent.AddChild(layer);
        plate=Load("architecture");vegetation=LoadMipped("vegetation");brush=MakeBrush();
        redPaint=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform float red_mix = 0.0;
            void fragment(){
                vec4 c=COLOR;
                float cool=clamp((max(c.g,c.b)-c.r)*3.2,0.0,1.0);
                float lum=max(c.g,c.b);
                vec3 crimson=vec3(lum*1.07,c.g*0.19,c.b*0.22);
                vec3 altered=mix(c.rgb,crimson,cool);
                COLOR=vec4(mix(c.rgb,altered,red_mix),c.a);
            }
            """}};

        if(plate.GetSize()!=Extent)throw new InvalidDataException("Coordonnées de la grotte différentes de la peinture.");
        Sprite2D Region(string group,Rect2 r,int depth)
        {
            var sprite=new Sprite2D{Texture=new AtlasTexture{Atlas=plate,Region=r,FilterClip=true},
                Position=r.Position,Centered=false,ZIndex=depth,Material=redPaint,TextureFilter=CanvasItem.TextureFilterEnum.Linear};
            Layers[group].AddChild(sprite);return sprite;
        }
        Region("Architecture",new Rect2(0,0,Extent.X,275),-2000);
        Region("Sol",new Rect2(0,275,Extent.X,Extent.Y-275),-2000);
        // Keep bridges in their own fixed layer, precisely registered with the
        // authored stone decks so the independent water wash cannot cover them.
        foreach(var r in Bridges)Region("Ponts",r,-1997);
        waterPass=new Node2D{Name="RefletsCanaux",ZIndex=-1998,Material=unshaded};
        waterPass.Draw+=DrawWater;Layers["Canaux"].AddChild(waterPass);

        var opening=data.GetProperty("doorMask").EnumerateArray().Select(P).ToArray();
        var bounds=new Rect2(1390,170,91,205);
        doorPaint=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform float red_mix=0.0;
            uniform float open_mix=0.0;
            varying vec2 fixed_position;
            void vertex(){ fixed_position=VERTEX; }
            void fragment(){
                float center=1436.5;
                float side=fixed_position.x<center?-1.0:1.0;
                float travel=open_mix*49.0;
                if(abs(fixed_position.x-center)<travel)discard;
                // The two old leaves slide apart behind the existing painted jambs.
                vec2 slide=vec2(side*travel*(635.0/91.0)*TEXTURE_PIXEL_SIZE.x,0.0);
                vec4 c=texture(TEXTURE,UV+slide);
                float cool=clamp((max(c.g,c.b)-c.r)*3.2,0.0,1.0);
                float lum=max(c.g,c.b);
                vec3 crimson=vec3(lum*1.07,c.g*.19,c.b*.22);
                COLOR=vec4(mix(c.rgb,mix(c.rgb,crimson,cool),red_mix),c.a);
            }
            """}};
        Door=new Polygon2D{Name="VantauxFermes",Polygon=opening,Texture=Load("porte"),ZIndex=-1700,
            Material=doorPaint,UV=opening.Select(p=>new Vector2(828-(p.X-bounds.Position.X)/bounds.Size.X*635,
                44+(p.Y-bounds.Position.Y)/bounds.Size.Y*1400)).ToArray(),TextureFilter=CanvasItem.TextureFilterEnum.Linear};
        Layers["Porte"].AddChild(Door);
        var regions=new Dictionary<string,(string Group,Rect2 Cut)>
        {
            ["fungi"]=("Champignons",new(20,155,446,278)),
            ["fern"]=("Fougeres",new(475,75,575,370)),
            ["roots"]=("Racines",new(1054,85,466,368)),
            ["rocks"]=("Rochers",new(10,480,465,485)),
            ["moss"]=("Mousses",new(490,655,490,270)),
            ["foreground"]=("PremierPlan",new(988,488,542,482)),
            ["foreground-red"]=("PremierPlan",new(130,12,1250,1000))
        };
        Prop? redPlant=null;
        foreach(var entry in data.GetProperty("props").EnumerateArray())
        {
            string type=entry.GetProperty("type").GetString()!;
            var (group,region)=regions[type];var foot=P(entry.GetProperty("at"));var radius=P(entry.GetProperty("radius"));
            float w=entry.GetProperty("width").GetSingle(),drift=entry.TryGetProperty("drift",out var field)?field.GetSingle():0;
            if(drift!=0&&radius!=Vector2.Zero)throw new InvalidDataException("Obstacle en parallaxe.");
            var scale=w/region.Size.X;var size=region.Size*scale;
            bool anomaly=type=="foreground-red";
            var texture=anomaly?LoadMipped("vegetation-rouge"):vegetation;
            var sprite=new Sprite2D{Name=type+props.Count,Texture=new AtlasTexture{Atlas=texture,Region=region,FilterClip=true},
                Centered=false,Scale=Vector2.One*scale,Position=foot-new Vector2(w*.5f,size.Y),
                ZIndex=drift==0?TempleAtriumScenery.Depth(foot.Y):1800,
                Material=redPaint,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,FlipH=!anomaly&&props.Count%2==1};
            // Organic silhouettes receive real cyan light. Keep the edges
            // restrained independently of the already painted base.
            sprite.Modulate=new(.83f,.90f,.94f);
            Layers[group].AddChild(sprite);var prop=new Prop(sprite,foot,size,radius,drift);props.Add(prop);
            if(anomaly)
            {
                if(redPlant!=null)throw new InvalidDataException("La plante singulière doit rester unique.");
                redPlant=prop;
            }
        }
        anomalousPlant=redPlant??throw new InvalidDataException("La plante singulière manque dans la grotte.");
        redSmoke=new Node2D{Name="FumeeRougePlante",ZIndex=1802,Material=unshaded};
        redSmoke.Draw+=DrawRedSmoke;Layers["PremierPlan"].AddChild(redSmoke);
        Vector2[] floor=data.GetProperty("floor").EnumerateArray().Select(P).ToArray();
        const int unit=10;int cols=Mathf.FloorToInt(Extent.X/unit)+1,rows=Mathf.FloorToInt(Extent.Y/unit)+1;
        var mask=new bool[cols*rows];
        var collisionProps=props.Where(p=>p.Radius.X>0).ToArray();
        bool Walkable(Vector2 at)=>Geometry2D.IsPointInPolygon(at,floor)&&!IsWater(at)&&!collisionProps.Any(p=>
            ((at-(p.Foot-new Vector2(0,p.Radius.Y*.38f)))/(p.Radius+new Vector2(7,5))).LengthSquared()<1);
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)mask[y*cols+x]=Walkable(new(x*unit,y*unit));
        Grid=new(cols,rows,unit,mask,Walkable);WalkableCells=mask.Count(p=>p);
        foreach(var prop in props)
        {
            if(prop.Drift==0&&prop.Sprite.ZIndex!=TempleAtriumScenery.Depth(prop.Foot.Y))
                throw new InvalidDataException("Profondeur de végétation incohérente : "+prop.Sprite.Name);
            if(prop.Radius.X>0&&(prop.Drift!=0||Grid.Can(prop.Foot-new Vector2(0,prop.Radius.Y*.38f))))
                throw new InvalidDataException("Végétation traversable à son appui : "+prop.Sprite.Name);
        }
        returnMarker=new(Layers["Seuils"],"Retour",Arrival,Entrance,Grid,reduced);
        fernMarker=new(Layers["Seuils"],"Faille",NativePrologueTravel.GrottoFernReturn,DoorApproach,Grid,reduced);

        runes=RuneAnchors.Select((at,i)=>{
            var n=new Node2D{Name="Rune"+(i+1),Position=at,ZIndex=-1600,Material=additive};
            n.Draw+=()=>DrawRune(n,i);Layers["Runes"].AddChild(n);return n;
        }).ToArray();
        var glowLayer=Layers["Bioluminescence"];
        ambient=new CanvasModulate{Name="NocturneGrotte",Color=new(.36f,.42f,.48f)};
        glowLayer.AddChild(ambient);
        foreach(var p in data.GetProperty("wallLights").EnumerateArray())
        {
            // Fixed source positions follow the painted fungal colonies, not
            // the player; a limited radial texture illuminates their vicinity.
            var light=Light(glowLayer,"Colonie"+wallLights.Count,P(p),new(.25f,.76f,.87f),5.4f,1.35f);
            wallLights.Add(light);
        }
        var floating=Layers["Lucioles"];
        foreach(var item in data.GetProperty("motes").EnumerateArray())
        {
            var at=new Vector2(item[0].GetSingle(),item[1].GetSingle());
            var excursion=new Vector2(item[2].GetSingle(),item[3].GetSingle());
            var l=Light(floating,"LueurMobile"+motes.Count,at,new(.24f,.72f,.95f),3.7f,.72f);
            var halo=new Sprite2D{Name="Halo",Texture=brush,Material=additive,Scale=Vector2.One*.42f,Modulate=new(.24f,.90f,.92f,.38f)};
            var core=new Sprite2D{Name="Coeur",Texture=brush,Material=additive,Scale=Vector2.One*.10f,Modulate=new(.70f,1,.95f,.95f)};
            floating.AddChild(halo);floating.AddChild(core);motes.Add(new(at,excursion,motes.Count*2.7f,l,halo,core));
        }
        sporePass=new Node2D{Name="Spores",Material=additive,ZIndex=1801};
        sporePass.Draw+=DrawSpores;floating.AddChild(sporePass);
        gasPaint=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform float clock=0.0;
            float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
            float noise(vec2 p){
                vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f);
                return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
            }
            void fragment(){
                vec2 q=UV*vec2(5.0,3.8)+vec2(clock*.14,-clock*.09);
                float n=.5*noise(q)+.29*noise(q*2.7)+.15*noise(q*6.8)+.06*noise(q*15.0);
                float veil=smoothstep(.15,.80,n);
                vec4 c=COLOR; float granule=.84+.16*noise(UV*vec2(190.0,90.0));
                COLOR=vec4(c.rgb*mix(.72,1.15,n),c.a*veil*granule);
            }
            """}};
        gasPass=new Node2D{Name="BrumeApresVictoire",ZIndex=-1595,Material=gasPaint,Visible=false};
        gasPass.Draw+=DrawAftermathGas;floating.AddChild(gasPass);
        lantern=Light(glowLayer,"LanternePorteur",Entrance,new(1,.68f,.36f),4.4f,.78f);
        heroShadow=new Sprite2D{Name="OmbreContact",Texture=brush,Scale=new(.58f,.21f),
            Modulate=new(.025f,.019f,.04f,.6f),Material=unshaded,ZIndex=-1996};
        Layers["Ombres"].AddChild(heroShadow);
        Life=new(Layers["Lucioles"],AmbientLife.Room.Grotto,Extent,still);
        if(LayerCount!=Names.Length)throw new InvalidDataException("Les seize calques doivent avoir des éléments réels.");
        Update(Entrance,Entrance,false,0);
    }

    PointLight2D Light(Node2D parent,string name,Vector2 at,Color color,float radius,float energy)
    {
        var light=new PointLight2D{Name=name,Texture=brush,Position=at,Color=color,TextureScale=radius,
            Energy=energy,ShadowEnabled=false,RangeZMin=-4096,RangeZMax=4096,RangeItemCullMask=1};
        parent.AddChild(light);return light;
    }
    static Texture2D MakeBrush()
    {
        using var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)
        {
            var p=new Vector2((x-31.5f)/32,(y-31.5f)/32);
            img.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Max(0,1-p.LengthSquared()),2.8f)));
        }
        return ImageTexture.CreateFromImage(img);
    }

    internal void SetRed(float value)
    {
        float next=Mathf.Clamp(value,0,1);
        if(Mathf.IsEqualApprox(next,redMix))return;
        redMix=next;redPaint.SetShaderParameter("red_mix",redMix);doorPaint.SetShaderParameter("red_mix",redMix);
        ambient.Color=new Color(.36f,.42f,.48f).Lerp(new Color(.37f,.16f,.19f),redMix);
        foreach(var light in wallLights)light.Color=new Color(.25f,.76f,.87f).Lerp(new Color(1,.19f,.24f),redMix);
        foreach(var m in motes)
        {
            m.Light.Color=new Color(.24f,.72f,.95f).Lerp(new Color(1,.16f,.22f),redMix);
            m.Halo.Modulate=new Color(.24f,.90f,.92f,.38f).Lerp(new Color(1,.14f,.22f,.43f),redMix);
            m.Core.Modulate=new Color(.70f,1,.95f,.95f).Lerp(new Color(1,.46f,.34f,.95f),redMix);
        }
        waterPass.QueueRedraw();sporePass.QueueRedraw();foreach(var rune in runes)rune.QueueRedraw();
    }
    Color Biolum(Color cool)=>cool.Lerp(new Color(Mathf.Max(cool.R,Mathf.Max(cool.G,cool.B)),cool.G*.18f,cool.B*.23f,cool.A),redMix);
    internal void ShakePlant(float strength)=>plantShake=still?0:Mathf.Clamp(strength,0,1);
    internal void MarkPlantEmerged(){plantEmerged=true;redSmoke.Hide();}
    internal void SetDoorOpen(float value)
    {
        doorMix=Mathf.Clamp(value,0,1);Door.Visible=doorMix<.999f;
        doorPaint.SetShaderParameter("open_mix",doorMix);
    }
    internal void SetGas(float value)
    {
        gasMix=Mathf.Clamp(value,0,1);gasPass.Visible=gasMix>.001f;gasPass.QueueRedraw();
    }
    void DrawAftermathGas()
    {
        // A low wash diffuses over the floor and channels, not a geometric fog wall.
        Vector2[] origins=[new(843,760),new(1010,735),new(1130,770),new(1330,820),new(850,510),
                           new(1200,515),new(535,510),new(1400,385)];
        for(int i=0;i<origins.Length;i++)
        {
            float t=time*.36f+i*2.399f;
            var center=origins[i]+new Vector2(Mathf.Sin(t)*35,Mathf.Cos(t*.67f)*12);
            var extent=new Vector2(280+(i%3)*55,77+(i%4)*15);
            gasPass.DrawTextureRect(brush,new Rect2(center-extent*.5f,extent),false,
                new Color(.67f,.46f,.48f,gasMix*(.41f+i%3*.045f)));
        }
    }

    internal void Update(Vector2 foot,Vector2 focus,bool flip,float dt)
    {
        if(!still)time+=dt;
        returnMarker.Update(time,PassageMarkersVisible);fernMarker.Update(time,PassageMarkersVisible&&FernPassageAvailable&&!DoorClosed);
        if(gasPass.Visible){gasPaint.SetShaderParameter("clock",time);if(!still)gasPass.QueueRedraw();}
        lantern.Position=foot+new Vector2(flip?-20:20,-40);
        heroShadow.Position=foot+new Vector2(-5,3);
        foreach(var p in props.Where(p=>p.Drift!=0))
            p.Sprite.Position=p.Foot-new Vector2(p.Size.X*.5f,p.Size.Y)+(still?Vector2.Zero:(focus-Extent*.5f)*p.Drift);
        anomalousPlant.Sprite.Position+=new Vector2(Mathf.Sin(time*27)*3.8f*plantShake,Mathf.Cos(time*21)*1.3f*plantShake);
        redSmoke.Position=anomalousPlant.Sprite.Position;
        if(!still&&!plantEmerged)redSmoke.QueueRedraw();
        for(int i=0;i<motes.Count;i++)
        {
            var m=motes[i];float t=m.Seed+time*(.34f+.06f*i);
            var at=m.Anchor+m.Extent*new Vector2(Mathf.Sin(t),Mathf.Cos(t*.83f));
            m.Light.Position=m.Halo.Position=m.Core.Position=at;
            m.Core.ZIndex=TempleAtriumScenery.Depth(at.Y)+4;m.Halo.ZIndex=m.Core.ZIndex-1;
            m.Light.Energy=.72f*(still?1:.9f+.1f*Mathf.Sin(t*2.3f));
        }
        if(!still)
        {
            for(int i=0;i<wallLights.Count;i++)wallLights[i].Energy=1.35f*(.93f+.07f*Mathf.Sin(time*1.3f+i));
            waterPass.QueueRedraw();sporePass.QueueRedraw();
            foreach(var rune in runes)rune.QueueRedraw();
        }
    }

    void DrawWater()
    {
        // A painted cyan wash and narrow moving glints stay on the water.
        // Each reflection is entirely inside its channel; stone decks are
        // composited independently above this pass and thus never shimmer.
        void Reflect(Rect2 arm,Vector2 at,Vector2 size,float opacity)
        {
            Rect2 rect=new(at-size*.5f,size);
            if(!arm.Encloses(rect)||Bridges.Any(b=>b.Intersects(rect)))return;
            waterPass.DrawTextureRect(brush,rect,false,Biolum(new Color(.16f,.70f,.76f,opacity)));
        }
        for(int axis=0;axis<Water.Length;axis++)
        {
            var arm=Water[axis];bool across=axis==0;
            // Uneven stretches of shimmering pools, not a luminous straight line.
            float[] positions=across?[.045f,.32f,.52f,.68f,.95f]:[.06f,.34f,.65f,.91f];
            for(int i=0;i<positions.Length;i++)
            {
                float frac=positions[i]+.012f*Mathf.Sin(time*1.1f+i*2.7f);
                var center=across?new Vector2(arm.Position.X+arm.Size.X*frac,arm.GetCenter().Y)
                                 :new Vector2(arm.GetCenter().X,arm.Position.Y+arm.Size.Y*frac);
                var size=across?new Vector2(108,28):new Vector2(42,91);
                float alpha=.22f+.055f*Mathf.Sin(time*1.5f+i*2.3f);
                Reflect(arm,center,size,alpha);
            }
            // Local moving orbs cast an actual shifting reflection along the closest arm.
            foreach(var m in motes)
            {
                var loc=m.Light.Position;
                var point=across?new Vector2(loc.X,arm.GetCenter().Y):new Vector2(arm.GetCenter().X,loc.Y);
                float attenuation=Mathf.Clamp(1-loc.DistanceTo(point)/220,0,1);
                if(attenuation>.05f)
                    Reflect(arm,point,across?new Vector2(72,29):new Vector2(37,76),attenuation*.38f);
            }
        }
        for(int i=0;i<41;i++)
        {
            bool across=i%2==0;float progress=(i*.382f+time*(across?.035f:.029f))%1;
            var p=across?new Vector2(90+progress*1440,506+i%3*8):new Vector2(824+i%3*14,289+progress*601);
            var end=p+(across?new Vector2(21+i%4*3,0):new Vector2(0,16+i%4*2));
            if(!IsWater(p)||!IsWater(end)||!IsWater(p.Lerp(end,.5f)))continue;
            var mid=p.Lerp(end,.5f);
            var size=across?new Vector2(end.X-p.X,5):new Vector2(5,end.Y-p.Y);
            waterPass.DrawTextureRect(brush,new Rect2(mid-size*.5f,size),false,Biolum(new Color(.40f,.87f,.88f,.28f)));
        }
    }

    void DrawRedSmoke()
    {
        // Two painted red leaf tips are the sources. The haze travels with
        // the independent foreground asset and has no collision or puzzle effect.
        Vector2[] origins=[new(.296f,.928f),new(.74f,.768f)];
        for(int source=0;source<origins.Length;source++)
        {
            var origin=anomalousPlant.Size*origins[source];
            // Soft carmine glow remains on the two tips under cold illumination.
            redSmoke.DrawTextureRect(brush,new Rect2(origin-new Vector2(16,23),new Vector2(32,46)),false,
                new Color(.83f,.09f,.13f,.20f));
            for(int i=0;i<8;i++)
            {
                float age=(time*.24f+i/8f+source*.37f)%1;
                float alpha=Mathf.Sin(age*Mathf.Pi)*(.34f-.10f*age);
                var pos=origin+new Vector2(Mathf.Sin(i*2.1f+time*1.4f+age*2.4f)*(2+age*13),-age*65);
                var size=new Vector2(17+age*26,20+age*31);
                redSmoke.DrawTextureRect(brush,new Rect2(pos-size*.5f,size),false,new Color(.77f,.13f,.19f,alpha));
                redSmoke.DrawTextureRect(brush,new Rect2(pos-size*.34f,size*.68f),false,new Color(.98f,.30f,.29f,alpha*.48f));
            }
        }
    }

    static readonly Vector2[][][] Glyphs=
    [
        [[new(-20,-20),new(0,0),new(20,-20)],[new(0,-29),new(0,30)],[new(-12,12),new(0,24),new(12,12)]],
        [[new(0,-30),new(20,0),new(0,30),new(-20,0),new(0,-30)],[new(-28,0),new(28,0)],[new(0,-14),new(0,14)]],
        [[new(-22,-25),new(22,-25),new(-18,25),new(18,25),new(-22,-25)],[new(0,-33),new(0,33)]],
        [[new(-23,12),new(-23,-10),new(0,-30),new(23,-10),new(23,12)],[new(-23,12),new(0,29),new(23,12)],[new(0,-24),new(0,28)],[new(-12,-5),new(12,-5)]]
    ];

    void DrawRune(Node2D node,int index)
    {
        float p=still?.80f:.80f+.075f*Mathf.Sin(time*1.7f+index*.8f);
        // Four tiny uneven chalk-like glyphs form one handwritten line on
        // the first facing wall, rather than four illuminated emblems.
        node.DrawTextureRect(brush,new Rect2(-20,-18,40,36),false,Biolum(new Color(.13f,.55f,.61f,.13f*p)));
        int stroke=0;
        foreach(var path in Glyphs[index])
        {
            var points=path.Select((v,i)=>new Vector2(v.X*.37f+v.Y*.025f+Mathf.Sin(index*7+stroke*3+i*2)*.55f,
                v.Y*.40f+Mathf.Sin(index*3+stroke*2+i*1.7f)*.65f)).ToArray();
            node.DrawPolyline(points,Biolum(new Color(.09f,.52f,.58f,.20f*p)),4.6f,true);
            node.DrawPolyline(points,Biolum(new Color(.25f,.76f,.72f,.42f*p)),2.3f,true);
            node.DrawPolyline(points,Biolum(new Color(.55f,.88f,.77f,.73f*p)),1.1f,true);
            stroke++;
        }
    }

    void DrawSpores()
    {
        for(int i=0;i<27;i++)
        {
            float t=time*(.18f+(i%5)*.032f)+i;
            var center=wallLights[i%wallLights.Count].Position;
            var at=center+new Vector2(Mathf.Sin(t+i*1.31f)*63,Mathf.Cos(t*.8f)*48);
            float alpha=.15f+.22f*(.5f+.5f*Mathf.Sin(t));
            sporePass.DrawTextureRect(brush,new Rect2(at-new Vector2(4,4),new Vector2(8,8)),false,Biolum(new Color(.25f,.83f,.89f,alpha)));
        }
    }

    internal void Verify()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        Life.Verify(AmbientLife.Room.Grotto);
        Require(LayerCount==16&&Names.All(n=>Layers[n].GetChildCount()>0)&&props.Any(p=>p.Drift!=0),"Seize calques effectifs et parallaxe.");
        Require(Water.Length==2&&RuneAnchors.Length==4&&runes.Select(r=>r.Position).Distinct().Count()==4&&DoorClosed&&Door.GetParent()==Layers["Porte"],"Canaux, quatre runes et porte indépendante fermée.");
        Require(RuneAnchors.Max(p=>p.X)-RuneAnchors.Min(p=>p.X)<100&&RuneAnchors.Max(p=>p.Y)-RuneAnchors.Min(p=>p.Y)<6&&
            RuneAnchors.All(p=>p.X>425&&p.X<600),"Les quatre runes forment une seule petite inscription sur la première paroi.");
        Require(anomalousPlant.Foot.X>Extent.X*.7f&&anomalousPlant.Foot.Y>Extent.Y*.8f&&redSmoke.GetParent()==Layers["PremierPlan"]&&
            redSmoke.Position==anomalousPlant.Sprite.Position&&props.Count(p=>p.Sprite.Name.ToString().StartsWith("foreground-red",StringComparison.Ordinal))==1,
            "Une seule plante anormale et fumée indépendante cohérente au premier plan sud-est.");
        GD.Print("GROTTO_ANOMALY_VISUAL_OK : inscription unique discrète, plante rouge et fumée indépendante, reflets localisés.");
        Require(Grid.Can(Entrance)&&Grid.Can(Arrival)&&Grid.Can(DoorApproach)&&Grid.Path(Entrance,DoorApproach).Length>0&&!Grid.Can(new Vector2(1440,276)),"Seuils accessibles, porte fermée.");
        Require(!Grid.Can(new Vector2(840,510))&&!Grid.Can(new Vector2(720,510))&&!Grid.Can(new Vector2(840,460)),"L’eau bloque le personnage.");
        Require(Bridges.All(b=>Grid.Can(b.GetCenter())),"Quatre ponts traversables.");
        foreach(var p in new Vector2[]{new(540,430),new(1130,440),new(540,660),new(1130,655)})
            Require(Grid.Can(p)&&Grid.Path(Entrance,p).Length>0,"Tous les quartiers doivent être traversables.");
        Require(props.Where(p=>p.Radius.X>0).All(p=>!Grid.Can(p.Foot-new Vector2(0,p.Radius.Y*.38f))),"Les vrais éléments de décor bloquent leurs pieds.");
        Require(wallLights.All(l=>!l.ShadowEnabled)&&motes.All(m=>!m.Light.ShadowEnabled),"Pas d’ombres géométriques dures.");
        var before=motes.Select(m=>m.Light.Position).ToArray();
        Update(Arrival,Arrival,false,1);
        Require(motes.Zip(before).All(m=>still?m.First.Light.Position==m.Second:m.First.Light.Position.DistanceTo(m.Second)>.1f),"Lucioles mobiles, mouvement réduit respecté.");
        GD.Print($"GROTTO_SCENERY_OK : {LayerCount} calques, {WalkableCells} cellules, quatre ponts, quatre runes, porte fermée, {LightCount} lumières locales.");
    }
}
