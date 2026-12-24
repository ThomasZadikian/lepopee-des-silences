using Godot;
using System.Text.Json;

/// <summary>Drifting blue motes are the only room light emitters; the warm lantern
/// travels with the actual hero. The low canvas ambient is not a visible source.</summary>
internal sealed class TempleFolieLights
{
    internal sealed record Mote(Vector2 Origin,Vector2 Excursion,float Phase,float Energy,
        PointLight2D Light,Sprite2D Halo,Sprite2D Core);
    readonly List<Mote> motes=[];
    internal IReadOnlyList<Mote> Motes=>motes;
    internal PointLight2D Lantern {get;}
    readonly Node2D fineDust;
    readonly Texture2D glow;
    readonly bool still,deepDark;
    internal bool UsesProjectedShadows=>!deepDark;
    readonly Vector2 extent;
    readonly LightOccluder2D walker;
    readonly CanvasItemMaterial additive=new(){BlendMode=CanvasItemMaterial.BlendModeEnum.Add,LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
    readonly List<LightOccluder2D> companionMasks=[];
    static readonly Vector2[] Silhouette=[new(-16,0),new(-24,-27),new(-25,-60),new(-18,-79),new(2,-87),new(23,-73),new(25,-33),new(15,0)];
    float time;

    internal TempleFolieLights(Node2D world,TempleAtriumScenery scenery,JsonElement data,Vector2 extent,bool reduced,bool darkPreview=false)
    {
        this.extent=extent;still=reduced;deepDark=darkPreview;
        if(data.TryGetProperty("projectors",out var obsolete)&&obsolete.GetArrayLength()>0)
            throw new InvalidDataException("Aucun projecteur n’est autorisé dans la Folie.");
        if(scenery.Pieces.Any(piece=>piece.Group=="luminaires"))
            throw new InvalidDataException("Les luminaires doivent être les particules, pas des accessoires fixes.");
        if(!data.TryGetProperty("atmosphere",out var air)||air.GetProperty("pools").GetArrayLength()>0
            ||air.GetProperty("beams").GetArrayLength()>0||air.GetProperty("dust").GetInt32()!=0)
            throw new InvalidDataException("Pas de sources ou de poussières ambiantes pré-éclairées.");
        world.AddChild(new CanvasModulate{Name="NocturneFolie",Color=deepDark?new(.105f,.11f,.16f):new(.43f,.43f,.51f)});
        glow=MakeGlow();
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var sources=data.GetProperty("blueParticles").EnumerateArray().ToArray();
        if(sources.Length is <4 or >7)throw new InvalidDataException("Quatre à sept particules émettrices nécessaires.");
        foreach(var item in sources)
        {
            string id=item.GetProperty("id").GetString()!;
            var origin=Pair(item.GetProperty("at"))*extent;
            var radius=Pair(item.GetProperty("radius"))*extent;
            float phase=item.TryGetProperty("phase",out var p)?p.GetSingle():motes.Count*1.73f;
            float energy=item.TryGetProperty("energy",out var intensity)?intensity.GetSingle():.62f;
            if(string.IsNullOrWhiteSpace(id)||!ids.Add(id)||radius.X<8||radius.Y<8||!float.IsFinite(phase)||energy is <.2f or >1.2f
                ||origin.X-radius.X<24||origin.Y-radius.Y<24||origin.X+radius.X>extent.X-24||origin.Y+radius.Y>extent.Y-24)
                throw new InvalidDataException("Trajectoire de particule bleue invalide : "+id);
            var light=new PointLight2D{Name=id+"-lumiere",Texture=glow,TextureScale=deepDark?5.4f:2.65f,Color=deepDark?new(.32f,.68f,1):new(.24f,.56f,1),
                Energy=energy,ShadowEnabled=!deepDark,ShadowFilter=Light2D.ShadowFilterEnum.Pcf5,ShadowFilterSmooth=deepDark?3.3f:1.5f,
                RangeZMin=-4096,RangeZMax=4096,RangeItemCullMask=1,ShadowItemCullMask=3};
            var halo=new Sprite2D{Name=id+"-halo",Texture=glow,Material=additive,Scale=Vector2.One*.31f,Modulate=new(.32f,.58f,1,.42f)};
            var core=new Sprite2D{Name=id+"-coeur",Texture=glow,Material=additive,Scale=Vector2.One*.095f,Modulate=new(.61f,.84f,1,.91f)};
            world.AddChild(light);world.AddChild(halo);world.AddChild(core);motes.Add(new(origin,radius,phase,energy,light,halo,core));
        }
        // Extra tiny specks are drawn in depth-separated passes, not dozens of expensive lights.
        var rearDust=new Node2D{Name="ParticulesBleuesArriere",ZIndex=85,Material=additive};
        rearDust.Draw+=()=>DrawDust(rearDust,0);world.AddChild(rearDust);
        fineDust=new Node2D{Name="ParticulesBleuesAvant",ZIndex=1900,Material=additive};
        fineDust.Draw+=()=>DrawDust(fineDust,1);world.AddChild(fineDust);
        rear=rearDust;
        scenery.RegisterDynamicGroup("luminaires",motes.SelectMany(m=>new CanvasItem[]{m.Light,m.Halo,m.Core}).Concat([rearDust,fineDust]));
        scenery.VerifyCompleteLayers();

        // The near-black watercolor variant retains the painted and soft contact shadows
        // but omits hard geometric casts from the point-light occluders.
        foreach(var mask in data.GetProperty("occlusions").EnumerateArray()
            .Where(item=>item.GetProperty("role").GetString()!.StartsWith("pilier",StringComparison.Ordinal)))
        {
            var points=mask.GetProperty("polygon").EnumerateArray().Select(p=>Pair(p)*extent).ToArray();
            AddOccluder(world,mask.GetProperty("role").GetString()!+"-ombre",Geometry2D.ConvexHull(points).SkipLast(1).ToArray(),Vector2.Zero,1);
        }
        foreach(var piece in scenery.Pieces.Where(p=>p.Radius.X>0&&p.Radius.Y>0))
        {
            float w=piece.Size.X*.28f,h=piece.Size.Y*.72f;
            AddOccluder(world,piece.Id+"-ombre",[new(-w,0),new(-w,-h),new(w,-h),new(w,0)],piece.Foot,1);
        }
        walker=AddOccluder(world,"OmbreMobilePorteur",Silhouette,Vector2.Zero,2);
        // The hero does not cast a shadow on his own lantern, but does on the passing motes.
        Lantern=new PointLight2D{Name="LanternePorteur",Texture=glow,TextureScale=deepDark?5.8f:3.1f,Offset=new(0,27),
            Color=deepDark?new(1,.77f,.43f):new(1,1.08f,.40f),Energy=1.12f,ShadowEnabled=!deepDark,ShadowFilter=Light2D.ShadowFilterEnum.Pcf5,
            ShadowFilterSmooth=deepDark?3.3f:1.5f,RangeZMin=-4096,RangeZMax=4096,RangeItemCullMask=1,ShadowItemCullMask=1};
        world.AddChild(Lantern);
        Update(Vector2.Zero,1,false,0);
    }
    readonly Node2D rear;
    static Vector2 Pair(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());
    static LightOccluder2D AddOccluder(Node2D world,string name,Vector2[] p,Vector2 at,int mask)
    {
        var shape=new LightOccluder2D{Name=name,Position=at,OccluderLightMask=mask,Occluder=new OccluderPolygon2D{Polygon=p,Closed=true}};
        world.AddChild(shape);return shape;
    }
    static Texture2D MakeGlow()
    {
        using var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)
        {
            float r=new Vector2((x-31.5f)/32,(y-31.5f)/32).LengthSquared();
            img.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Max(0,1-r),3)));
        }
        return ImageTexture.CreateFromImage(img);
    }
    internal void Update(Vector2 foot,float characterScale,bool flip,float dt)
    {
        if(!still)time+=dt;
        walker.Position=foot;walker.Scale=Vector2.One*characterScale;
        Lantern.Position=foot+new Vector2(flip?-25:25,-47)*characterScale;
        Lantern.Energy=(deepDark?1.85f:1.12f)*(still?1:1+.035f*Mathf.Sin(time*3.1f));
        for(int i=0;i<motes.Count;i++)
        {
            var mote=motes[i];float t=time*(.22f+.037f*i)+mote.Phase;
            var at=mote.Origin+mote.Excursion*new Vector2(.78f*Mathf.Sin(t)+.18f*Mathf.Sin(t*1.6f),.76f*Mathf.Cos(t*.83f)+.20f*Mathf.Sin(t*1.4f));
            mote.Light.Position=mote.Core.Position=mote.Halo.Position=at;
            mote.Core.ZIndex=TempleAtriumScenery.Depth(at.Y)+4;mote.Halo.ZIndex=mote.Core.ZIndex-1;
            mote.Light.Energy=mote.Energy*(deepDark?2.25f:1)*(still?1:.90f+.10f*Mathf.Sin(t*2.35f));
        }
        if(!still){rear.QueueRedraw();fineDust.QueueRedraw();}
    }
    internal void UpdateCompanions(Node2D world,IReadOnlyList<(Vector2 Foot,float Scale)> companions)
    {
        while(companionMasks.Count<companions.Count)
            companionMasks.Add(AddOccluder(world,"OmbreCompagnon"+companionMasks.Count,Silhouette,Vector2.Zero,2));
        for(int i=0;i<companionMasks.Count;i++)
        {
            var o=companionMasks[i];o.Visible=i<companions.Count;
            if(!o.Visible)continue;
            o.Position=companions[i].Foot;o.Scale=Vector2.One*companions[i].Scale;
        }
    }
    void DrawDust(Node2D node,int plane)
    {
        for(int i=plane;i<48;i+=2)
        {
            float a=i*19.317f,b=i*73.611f,t=time*(.18f+(i%7)*.038f)+i;
            var home=new Vector2((.5f+.42f*Mathf.Sin(a))*extent.X,(.5f+.39f*Mathf.Cos(b))*extent.Y);
            var at=home+new Vector2(Mathf.Sin(t)*58,Mathf.Cos(t*.77f)*34);
            float alpha=.15f+.22f*(.5f+.5f*Mathf.Sin(t*1.9f));
            float size=plane==0?2.0f:3.8f;
            node.DrawTextureRect(glow,new Rect2(at-Vector2.One*size*2,Vector2.One*size*4),false,new Color(.25f,.54f,1,alpha*.65f));
            node.DrawTextureRect(glow,new Rect2(at-Vector2.One*size*.5f,Vector2.One*size),false,new Color(.68f,.84f,1,alpha));
        }
    }
}
