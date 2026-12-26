using Godot;

/// <summary>Cosmetic fauna on the registered painted world, never a game entity.
/// A small fixed pool, local schedules and the existing depth/light law.</summary>
internal sealed class AmbientLife
{
    internal enum Species { Butterfly, Bird, Lizard, Moth }
    internal enum Room { Camp, Clearing, Grotto, Fern, Corridor }
    internal sealed record Spec(Species Species, Vector2 Start, Vector2 Bend, Vector2 End,
        float Width, float Lift, float Delay, float Duration, float Rest, bool OnGround=false, bool Startled=false);
    internal sealed class Animal
    {
        internal readonly Spec Plan;
        internal readonly Sprite2D Sprite;
        internal readonly AtlasTexture Cell;
        internal Vector2 Ground;
        internal float Began, Next, Jitter;
        internal int Frame=-1, Visits;
        internal bool Active;
        internal Animal(Spec plan,Sprite2D sprite,AtlasTexture cell)
        {Plan=plan;Sprite=sprite;Cell=cell;Ground=plan.Start;Next=plan.Delay;}
    }
    const int CellSize=128;
    const string AtlasPath="res://assets/ambiance/faune-aquarelle.webp";
    readonly Node2D world;
    readonly Vector2 extent;
    readonly bool reduced;
    readonly PicturalCharacterLight? paintedLight;
    readonly List<Animal> animals=[];
    readonly Func<Vector2,bool>? groundCan;
    readonly Random random;
    float clock;
    internal IReadOnlyList<Animal> Animals=>animals;

    internal AmbientLife(Node2D world,Room room,Vector2 extent,bool reduced,
        Func<Vector2,bool>? groundCan=null,PicturalCharacterLight? paintedLight=null)
    {
        this.world=world;this.extent=extent;this.reduced=reduced;this.groundCan=groundCan;this.paintedLight=paintedLight;
        random=new Random(12073+(int)room*193);
        if(reduced)return;
        var sheet=GD.Load<Texture2D>(AtlasPath)??throw new InvalidDataException("Atlas de faune peinte absent.");
        if(sheet.GetSize()!=new Vector2(512,512))throw new InvalidDataException("Atlas de faune : 4 lignes et 4 cellules de 128 px.");
        foreach(var plan in Profiles(room))
        {
            if(plan.OnGround&&!Traversable(plan,groundCan))
                throw new InvalidDataException("Trajet décoratif non praticable : "+room+"/"+plan.Species);
            var cell=new AtlasTexture{Atlas=sheet,Region=new Rect2(0,(int)plan.Species*CellSize,CellSize,CellSize),FilterClip=true};
            var sprite=new Sprite2D{Name="Faune_"+plan.Species+"_"+animals.Count,Texture=cell,Centered=true,
                Scale=Vector2.One*(plan.Width/CellSize),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                Visible=false,ZAsRelative=false,ZIndex=TempleAtriumScenery.Depth(plan.Start.Y)+2,
                Position=plan.Start};
            world.AddChild(sprite);
            if(plan.OnGround)
            {
                // Very small diffuse contact shadow, contained in the same registered
                // depth entry as the animal: it cannot cast collision or light.
                var shade=new Sprite2D{Name="OmbreFaune",Texture=ShadowBrush(),Position=new Vector2(0,CellSize*.16f),
                    Scale=new Vector2(1.05f,.28f),Modulate=new Color(.025f,.019f,.044f,.53f),
                    ShowBehindParent=true,ZIndex=-1,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded}};
                sprite.AddChild(shade);
            }
            animals.Add(new Animal(plan,sprite,cell));
        }
    }

    static Spec[] Profiles(Room room)=>room switch
    {
        Room.Camp=>[
            new(Species.Butterfly,new(954,398),new(830,490),new(725,417),38,24,1.3f,7.4f,20),
            new(Species.Bird,new(312,265),new(580,250),new(875,292),52,90,7.5f,3.8f,32,Startled:true),
            new(Species.Lizard,new(840,760),new(925,770),new(1000,790),52,0,4.0f,5.6f,28,OnGround:true)],
        Room.Clearing=>[
            new(Species.Butterfly,new(985,735),new(1155,665),new(1260,704),38,28,1.0f,6.8f,22),
            new(Species.Bird,new(420,277),new(740,250),new(1090,286),54,80,6.5f,4.5f,35,Startled:true)],
        Room.Grotto=>[
            new(Species.Moth,new(275,454),new(440,422),new(495,338),36,27,1.7f,6.7f,25)],
        Room.Fern=>[
            new(Species.Moth,new(335,574),new(500,472),new(595,520),40,32,1.2f,7.5f,22),
            new(Species.Moth,new(1080,490),new(1220,395),new(1314,465),34,33,6.5f,7.3f,31)],
        Room.Corridor=>[
            new(Species.Moth,new(1030,823),new(1220,772),new(1410,815),38,28,1.6f,9.0f,23)],
        _=>[]
    };
    static Vector2 Point(Spec p,float t)
    {
        t=Mathf.Clamp(t,0,1);float v=1-t;
        return p.Start*v*v+p.Bend*(2*v*t)+p.End*t*t;
    }
    static bool Traversable(Spec plan,Func<Vector2,bool>? can)
    {
        if(can==null)return false;
        int n=Math.Max(16,Mathf.CeilToInt((plan.Start.DistanceTo(plan.Bend)+plan.Bend.DistanceTo(plan.End))/4));
        for(int i=0;i<=n;i++)if(!can(Point(plan,i/(float)n)))return false;
        return true;
    }
    static Texture2D? shadeAtlas;
    static Texture2D ShadowBrush()
    {
        if(shadeAtlas!=null&&GodotObject.IsInstanceValid(shadeAtlas))return shadeAtlas;
        using var img=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)
        {var v=new Vector2((x-31.5f)/32,(y-31.5f)/32);img.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Max(0,1-v.LengthSquared()),2.8f)));}
        return shadeAtlas=ImageTexture.CreateFromImage(img);
    }

    /// <summary>Only active, in-view animals update their rendering. Their
    /// flight is projected onto an authored ground anchor for depth.</summary>
    internal void Update(float dt,Vector2 viewer,bool enabled=true,bool assignDepth=true)
    {
        if(reduced)return;
        if(!enabled)
        {
            foreach(var a in animals)a.Sprite.Hide();
            return;
        }
        clock+=Mathf.Clamp(dt,0,.1f);
        var viewport=world.GetViewport().GetVisibleRect().Grow(100);
        var transform=world.GetGlobalTransformWithCanvas();
        foreach(var a in animals)
        {
            var p=a.Plan;
            if(!a.Active)
            {
                // Approach can make a resting bird take off, after a real
                // cooldown. This is purely visual and consumes no input.
                bool startled=p.Startled&&clock>=a.Next-3f&&viewer.DistanceTo(p.Start)<165;
                if(clock<a.Next&&!startled){a.Sprite.Hide();continue;}
                a.Active=true;a.Began=clock;a.Jitter=random.NextSingle()*Mathf.Tau;a.Visits++;
            }
            float elapsed=clock-a.Began,u=elapsed/p.Duration;
            if(u>=1)
            {
                a.Active=false;a.Next=clock+p.Rest*(.78f+random.NextSingle()*.48f);a.Sprite.Hide();continue;
            }
            // Ground creature trots with small hesitations, birds accelerate
            // smoothly; insects hover on uneven curved trajectories.
            float travel=p.OnGround?Mathf.Clamp(u+.035f*Mathf.Sin(u*Mathf.Tau*3),0,1):
                p.Species==Species.Bird?Mathf.SmoothStep(0,1,u):Mathf.Clamp(u+.023f*Mathf.Sin(u*Mathf.Tau*2),0,1);
            a.Ground=Point(p,travel);
            if(p.OnGround&&groundCan!=null&&!groundCan(a.Ground)){a.Sprite.Hide();continue;}
            float bob=p.OnGround?0:p.Species==Species.Bird?Mathf.Sin(u*Mathf.Pi)*18:
                Mathf.Sin(elapsed*3.1f+a.Jitter)*6+Mathf.Sin(elapsed*1.72f+a.Jitter)*4;
            float lift=p.Lift+bob;
            var at=a.Ground-new Vector2(0,lift+(p.OnGround?p.Width*.16f:0));
            if(!viewport.HasPoint(transform*at)){a.Sprite.Hide();continue;}
            int fps=p.Species switch{Species.Bird=>8,Species.Lizard=>6,Species.Moth=>5,_=>7};
            int frame=Mathf.PosMod(Mathf.FloorToInt(elapsed*fps+1.15f*Mathf.Sin(elapsed*1.35f+a.Jitter)),4);
            if(frame!=a.Frame){a.Frame=frame;a.Cell.Region=new Rect2(frame*CellSize,(int)p.Species*CellSize,CellSize,CellSize);}
            var direction=Point(p,Mathf.Min(travel+.025f,1))-Point(p,Mathf.Max(travel-.025f,0));
            a.Sprite.FlipH=direction.X<0;
            a.Sprite.Position=at;
            if(assignDepth)a.Sprite.ZIndex=TempleAtriumScenery.Depth(a.Ground.Y)+2;
            var tint=paintedLight?.Tint(a.Ground/extent,.08f)??Colors.White;
            tint.A=Mathf.SmoothStep(0,.14f,u)*(1-Mathf.SmoothStep(.84f,1,u))*(p.Species==Species.Moth?.83f:.94f);
            a.Sprite.Modulate=tint;a.Sprite.Visible=true;
        }
    }

    internal void Verify(Room room)
    {
        int count=Profiles(room).Length;
        if(reduced?animals.Count!=0:animals.Count!=count||animals.Count>3)
            throw new InvalidOperationException("Budget de faune ou mouvement réduit.");
        foreach(var a in animals)
        {
            if(a.Sprite.GetParent()!=world||a.Sprite.Texture!=a.Cell||a.Sprite.GetChildren().Any(n=>n is CollisionObject2D))
                throw new InvalidOperationException("La faune doit rester une couche graphique, jamais une cible physique.");
            if(a.Plan.OnGround&&!Traversable(a.Plan,groundCan))
                throw new InvalidOperationException("Trajet terrestre hors sol praticable.");
            if(Point(a.Plan,0)!=a.Plan.Start||Point(a.Plan,1)!=a.Plan.End)
                throw new InvalidOperationException("Trajectoire décorative non ancrée.");
        }
        if(!reduced)
        {
            // Exercise the real pooled sprites, visibility and four-frame atlas
            // without a separate preview renderer or scene mutation.
            for(int i=0;i<38;i++)Update(.05f,Vector2.One*500);
            if(animals.All(a=>a.Visits==0))throw new InvalidOperationException("Aucune vie locale n'est jouée.");
            Update(0,Vector2.Zero,false);
            if(animals.Any(a=>a.Sprite.Visible))throw new InvalidOperationException("La faune doit s’effacer pendant la mise en scène.");
            foreach(var a in animals){a.Active=false;a.Visits=0;a.Next=a.Plan.Delay;a.Frame=-1;a.Ground=a.Plan.Start;}
            clock=0;
        }
        GD.Print($"AMBIENT_FAUNA_OK {room} : {animals.Count} animaux décoratifs, trajet, atlas, budget et mouvement réduit.");
    }
}
