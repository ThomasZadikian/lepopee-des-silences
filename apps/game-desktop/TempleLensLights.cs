using Godot;
using System.Text.Json;

// Small, independent magic lanterns. Godot's 2D light pass lights the painted
// scenery and existing pixel sprites; each lamp owns its own shadow test.
internal sealed class TempleLensLights
{
    internal sealed record Lens(string Id,Vector2 Source,Vector2 Aim,Color Color,PointLight2D Light);
    readonly List<Lens> lenses=[];
    internal IReadOnlyList<Lens> Lenses=>lenses;
    readonly LightOccluder2D walker;
    readonly Node2D dust;
    readonly Texture2D glow;
    readonly bool still;
    readonly Vector2[] silhouette=[new(-16,0),new(-24,-27),new(-25,-60),new(-18,-79),new(2,-87),new(23,-73),new(25,-33),new(15,0)];
    float time;
    internal TempleLensLights(Node2D world,TempleAtriumScenery scenery,JsonElement data,Vector2 extent,bool reduced)
    {
        still=reduced;
        // An unlit watercolor, not a pre-rendered lighting effect. Only the
        // small projector texture volumes can increase the illumination.
        world.AddChild(new CanvasModulate{Name="NocturneAmbient",Color=new(.67f,.61f,.72f)});
        var cone=MakeCone();
        glow=MakeGlow();
        foreach(var description in data.GetProperty("projectors").EnumerateArray())
        {
            string id=description.GetProperty("id").GetString()!;
            var prop=scenery.Pieces.Single(p=>p.Id==id);
            bool flip=prop.Sprite.FlipH;
            var lensUv=new Vector2(flip?.28f:.72f,.24f);
            var source=prop.Foot-new Vector2(prop.Size.X*.5f,prop.Size.Y)+lensUv*prop.Size;
            var aim=new Vector2(description.GetProperty("aim")[0].GetSingle(),description.GetProperty("aim")[1].GetSingle())*extent;
            Color color=description.GetProperty("color").GetString()=="ambre"?new(1,1.17f,.23f):new(.42f,1.20f,.93f);
            // Texture begins just behind its optical origin; the end falls
            // to zero. Aim is the centre of the brightest ground pool.
            float scale=source.DistanceTo(aim)/319f;
            var projector=new PointLight2D
            {
                Name=id+"-lumiere",Position=source,Rotation=(aim-source).Angle(),
                Texture=cone,TextureScale=scale,Offset=new Vector2((256-40)*scale,0),
                Color=color,Energy=2.05f,ShadowEnabled=true,
                ShadowFilter=Light2D.ShadowFilterEnum.Pcf5,ShadowFilterSmooth=1.6f,
                RangeZMin=-4096,RangeZMax=4096,RangeItemCullMask=1,ShadowItemCullMask=1
            };
            world.AddChild(projector);lenses.Add(new(id,source,aim,color,projector));
            // The lens itself is luminous, even when somebody casts a shadow
            // across the beam. A small additive glass glint, not global bloom.
            var glass=new Sprite2D{Name=id+"-verre",Texture=glow,Position=source,
                Scale=new Vector2(.27f,.32f),Modulate=new Color(color,.84f),
                Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add,LightMode=CanvasItemMaterial.LightModeEnum.Unshaded},
                ZIndex=prop.Sprite.ZIndex+1};
            world.AddChild(glass);
        }
        // Occluders have independent shapes; a pillar can block one projector,
        // never switch off the others. Static masks are never rebuilt per frame.
        foreach(var mask in data.GetProperty("occlusions").EnumerateArray().Where(o=>o.GetProperty("role").GetString()!.StartsWith("pilier")))
        {
            var p=mask.GetProperty("polygon").EnumerateArray().Select(v=>new Vector2(v[0].GetSingle(),v[1].GetSingle())*extent).ToArray();
            AddOccluder(world,mask.GetProperty("role").GetString()!,Geometry2D.ConvexHull(p).SkipLast(1).ToArray(),Vector2.Zero);
        }
        foreach(var p in scenery.Pieces.Where(p=>p.Radius.X>0&&p.Group!="luminaires"))
        {
            float w=p.Size.X*.28f,h=p.Size.Y*.72f;
            AddOccluder(world,p.Id+"-ombre",[new(-w,0),new(-w,-h),new(w,-h),new(w,0)],p.Foot);
        }
        walker=AddOccluder(world,"OmbreMobilePorteur",silhouette,Vector2.Zero);
        dust=new Node2D{Name="PoussiereDesFaisceaux",ZIndex=1901,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        dust.Draw+=DrawDust;world.AddChild(dust);
    }
    static LightOccluder2D AddOccluder(Node2D world,string name,Vector2[] p,Vector2 pos)
    {
        var o=new LightOccluder2D{Name=name,Position=pos,OccluderLightMask=1,Occluder=new OccluderPolygon2D{Polygon=p,Closed=true}};
        world.AddChild(o);return o;
    }
    internal void Update(Vector2 foot,float characterScale,float dt)
    {
        walker.Position=foot;walker.Scale=Vector2.One*characterScale;
        time+=dt;
        for(int i=0;i<lenses.Count;i++)lenses[i].Light.Energy=2.05f*(still?1:1+.018f*Mathf.Sin(time*1.7f+i*1.4f));
        if(!still)dust.QueueRedraw();
    }
    internal bool WalkerBlocks(Lens lens,Vector2 point)
    {
        var points=silhouette.Select(p=>walker.Position+p*walker.Scale).ToArray();
        for(int i=0;i<points.Length;i++)
            if(Geometry2D.SegmentIntersectsSegment(lens.Source,point,points[i],points[(i+1)%points.Length]).VariantType!=Variant.Type.Nil)return true;
        return false;
    }
    void DrawDust()
    {
        if(still)return;
        foreach(var lens in lenses)
        {
            var ray=lens.Aim-lens.Source;
            var normal=ray.Normalized().Orthogonal();
            for(int j=0;j<8;j++)
            {
                float t=.20f+.70f*((j*.37f)%1),phase=j*2.7f+lens.Source.X*.006f;
                var at=lens.Source+ray*t+normal*(Mathf.Sin(time*.58f+phase)*18*t);
                if(WalkerBlocks(lens,at))continue;
                float alpha=.12f+.10f*(.5f+.5f*Mathf.Sin(time*1.4f+phase));
                dust.DrawTextureRect(glow,new Rect2(at-new Vector2(4,4),new Vector2(8,8)),false,new Color(lens.Color,alpha));
            }
        }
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
    static Texture2D MakeCone()
    {
        // Functional light texture: a narrow soft shaft from the physical glass
        // and a finite elliptical landing pool, with transparent outer margins.
        using var img=Image.CreateEmpty(512,256,false,Image.Format.Rgba8);
        for(int y=0;y<256;y++)for(int x=0;x<512;x++)
        {
            float along=x-40,side=y-127.5f,t=Mathf.Clamp(along/390,0,1);
            float width=8+98*t;
            float shaft=along<0?0:Mathf.Pow(Mathf.Max(0,1-Mathf.Pow(side/width,2)),2)
                *Mathf.SmoothStep(0,18,along)*(1-Mathf.SmoothStep(265,425,along))*.70f;
            float pool=Mathf.Pow(Mathf.Max(0,1-Mathf.Pow((along-319)/130,2)-Mathf.Pow(side/99,2)),1.6f);
            float lens=Mathf.Exp(-((along*along+side*side)/190f))*.75f;
            float alpha=Mathf.Clamp(Mathf.Max(shaft,Mathf.Max(pool,lens)),0,1);
            img.SetPixel(x,y,new Color(1,1,1,alpha));
        }
        return ImageTexture.CreateFromImage(img);
    }
}
