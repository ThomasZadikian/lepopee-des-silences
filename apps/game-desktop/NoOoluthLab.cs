using Godot;

// Independent indoor stage; the outside world remains mounted and supplies
// astronomy, weather and checkpoint state. The map uses separated depth
// planes clipped from the approved paint, like the inn.
internal sealed partial class NoOoluthLab : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    readonly Action<int,Vector2> save;
    readonly Func<NativePrologueInventory?>? movementInventory;
    bool enduranceGaugeFree;
    readonly Action leave;
    readonly Action<string> interact;
    readonly Func<NoOoluthAstronomy.ForecastPeriod[]> forecasts;
    bool reduced;
    internal void SetReducedMotion(bool value)=>reduced=value;
    Node2D[] layers=[];
    readonly Queue<Vector2> path=new();
    sealed class Actor
    {
        internal required NoOoluthLabLayout.Resident Spec;
        internal required Sprite2D Sprite;
        internal Vector2 Foot,Facing=Vector2.Down;
        internal bool Returning;
        internal float Wait=2,Travel;
        internal readonly ExplorationCharsets.Attention Look=new();
    }
    readonly List<Actor> residents=[];
    sealed class BriefingActor
    {
        internal required string Key;
        internal required Sprite2D Sprite;
        internal Vector2 Foot,Facing=Vector2.Down;
        internal float Stride;
        internal Queue<Vector2> Route=new();
    }
    readonly List<BriefingActor> briefing=[];
    internal bool BriefingMoving=>briefing.Any(a=>a.Route.Count>0);
    internal bool BriefingAtCalendar=>briefing.Count==4&&briefing.All(a=>a.Foot.X>=1170&&a.Foot.Y<=560&&BriefingPass(a.Foot));
    internal int BriefingActorCount=>briefing.Count;
    bool BriefingPass(Vector2 p)=>NoOoluthLabLayout.Can(Floor,p)&&residents.Where(a=>a.Spec.Key!="moteno").All(a=>a.Foot.DistanceTo(p)>24);
    internal void BeginBriefing()
    {
        StopPath();
        var moteno=residents.Single(a=>a.Spec.Key=="moteno");
        briefing.Clear();briefing.Add(new(){Key="porteur",Sprite=hero,Foot=Foot});
        briefing.Add(new(){Key="moteno",Sprite=moteno.Sprite,Foot=moteno.Foot});
        var candidates=Enumerable.Range(0,32).SelectMany(i=>new[]{65f,95f,130f}.Select(r=>Foot+Vector2.FromAngle(i*Mathf.Tau/32)*r)).Where(BriefingPass).ToArray();
        foreach(string key in new[]{"thomas","mina"})
        {
            var at=candidates.Where(p=>briefing.All(a=>a.Foot.DistanceTo(p)>45)).OrderBy(p=>p.DistanceSquaredTo(Foot)).First();
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);layers[8].AddChild(sprite);briefing.Add(new(){Key=key,Sprite=sprite,Foot=at});
        }
        FaceBriefing("moteno");
    }
    internal void FaceBriefing(string speaker)
    {
        if(briefing.Count==0)return;
        var target=briefing.Single(a=>a.Key==speaker);
        foreach(var a in briefing)
        {
            var face=a==target?briefing.Where(b=>b!=a).Select(b=>b.Foot).Aggregate(Vector2.Zero,(x,y)=>x+y)/(briefing.Count-1):target.Foot;
            if(face.DistanceSquaredTo(a.Foot)>1)a.Facing=(face-a.Foot).Normalized();
            RenderBriefingActor(a,false);
        }
    }
    internal void WalkBriefingToCalendar()
    {
        var routeGrid=NoOoluthLabLayout.Grid(Floor,BriefingPass);
        // Keep all four feet on the right aisle, away from the dialogue frame.
        Vector2[] positions=[new(1255,475),new(1185,415),new(1300,430),new(1240,545)];
        for(int i=0;i<briefing.Count;i++)
        {
            var a=briefing[i];var target=positions[i];
            var route=routeGrid.Path(a.Foot,target);
            if(a.Foot.DistanceTo(target)>4&&route.Length==0)throw new InvalidOperationException("Trajet de briefing inaccessible : "+a.Key);
            a.Route=new Queue<Vector2>(route);
        }
    }
    void RenderBriefingActor(BriefingActor a,bool moving)
    {
        if(a.Key=="porteur"){Foot=a.Foot;row=NoOoluthResidentArt.Facing(a.Facing);flip=a.Facing.X<0;stride=a.Stride;RenderHero(moving);}
        else
        {
            NoOoluthResidentArt.Place(a.Sprite,a.Foot,a.Facing,a.Stride,moving);a.Sprite.Modulate=Tint(a.Foot);
            if(a.Key=="moteno"){var resident=residents.Single(r=>r.Spec.Key=="moteno");resident.Foot=a.Foot;resident.Facing=a.Facing;resident.Travel=a.Stride;}
        }
    }
    void TickBriefing(float dt)
    {
        foreach(var a in briefing)
        {
            var old=a.Foot;
            a.Foot=ExplorationMovement.Follow(a.Foot,a.Route,145*dt,BriefingPass,out float travelled);
            bool moving=travelled>.01f;if(moving){a.Stride+=travelled;a.Facing=(a.Foot-old).Normalized();}
            RenderBriefingActor(a,moving);
        }
        save(Floor,Foot);
    }
    internal void EndBriefing()
    {
        foreach(var a in briefing.Where(a=>a.Key is "mina" or "thomas"))a.Sprite.QueueFree();
        briefing.Clear();StopPath();save(Floor,Foot);
    }
    readonly List<Sprite2D> lights=[],glows=[];
    readonly List<ShaderMaterial> weather=[];
    Texture2D plate=null!;
    CampGrid grid=null!;
    internal CampGrid RadarGrid=>grid;
    Sprite2D hero=null!,shadow=null!;
    Node2D particles=null!,dialLayer=null!;
    static Image? terraceExposure;
    ShaderMaterial? terraceWeather;
    Color terraceActorTint=new(.91f,.83f,.73f);
    readonly List<Polygon2D> windowPanes=[];
    float elapsed,stride,transitionLock;
    NoOoluthLabLayout.Passage? touchedPassage;
    string? pending;
    int row;bool flip;
    internal int Floor {get;private set;}
    internal Vector2 Foot {get;private set;}
    internal int LayerCount=>layers.Length;
    internal int ResidentCount=>residents.Count;
    internal string Title=>Floor switch{0=>"Laboratoire · Salle des prévisions",1=>"Laboratoire · Observatoire",_=>"Laboratoire · Réserves"};
    internal string? NearbyHint=>Closest()?.Hint;
    void Travel(NoOoluthLabLayout.Passage passage)
    {
        touchedPassage=null;StopPath();
        if(passage.To<0)leave();else Mount(passage.To,passage.Arrival);
    }
    record Target(string Key,string Hint,Vector2 At,Rect2 Hit,bool Npc);
    public NoOoluthLab(Action<int,Vector2> save,Action leave,Action<string> interact,Func<NoOoluthAstronomy.ForecastPeriod[]> forecasts,bool reduced,Func<NativePrologueInventory?>? movementInventory=null)
    {this.movementInventory=movementInventory;this.save=save;this.leave=leave;this.interact=interact;this.forecasts=forecasts;this.reduced=reduced;}
    static Vector2[] P(params float[] xy)=>Enumerable.Range(0,xy.Length/2).Select(i=>new Vector2(xy[i*2],xy[i*2+1])).ToArray();
    Polygon2D Cut(Vector2[] p,int z,int layer)
    {
        var node=new Polygon2D{Polygon=p,Texture=plate,UV=p.Select(v=>v*plate.GetSize()/NoOoluthLabLayout.Extent).ToArray(),ZIndex=z};
        layers[layer].AddChild(node);return node;
    }
    bool Pass(Vector2 p)=>NoOoluthLabLayout.Can(Floor,p)&&residents.All(a=>a.Foot.DistanceTo(p)>21);
    internal void Mount(int floor,Vector2 at)
    {
        foreach(var layer in layers){RemoveChild(layer);layer.QueueFree();}
        Floor=floor;terraceWeather=null;windowPanes.Clear();briefing.Clear();path.Clear();pending=null;residents.Clear();lights.Clear();glows.Clear();weather.Clear();transitionLock=.45f;touchedPassage=null;stride=0;row=0;flip=false;
        layers=Enumerable.Range(0,16).Select(i=>new Node2D{Name=$"LabLayer{i:00}"}).ToArray();foreach(var l in layers)AddChild(l);
        plate=GD.Load<Texture2D>($"res://assets/noooluth-lab/{(floor==0?"ground":floor==1?"upper":"basement")}.webp");
        var backdrop=new Sprite2D{Texture=plate,Centered=false,Scale=NoOoluthLabLayout.Extent/plate.GetSize(),ZIndex=-2000};
        layers[2].AddChild(backdrop);
        if(floor==1)
        {
            // Every copy of the painting uses the same exposure matte. In
            // particular, a depth cut redraws the telescope with the exact
            // lighting of its base, not an untreated strip over the sky.
            var exposure=GD.Load<Texture2D>("res://assets/noooluth-lab/terrace-exposure.png");
            terraceExposure??=exposure.GetImage();
            if(terraceExposure.IsCompressed())terraceExposure.Decompress();
            terraceWeather=new ShaderMaterial{Shader=GD.Load<Shader>("res://NoOoluthTerraceNight.gdshader")};
            terraceWeather.SetShaderParameter("exposure_mask",exposure);
            backdrop.Material=terraceWeather;weather.Add(terraceWeather);
        }
        foreach(var plane in NoOoluthLabLayout.Covers[floor])
        {
            var cover=Cut(plane.Poly,(int)plane.Foot+120,plane.Layer);
            if(terraceWeather!=null)cover.Material=terraceWeather;
        }
        // Trace the actual four glazed openings on each inhabited level.
        // Keep the surrounding stone and timber outside the glass shader;
        // the basement has no outside light.
        var panes=floor==0?new[]{P(64,325,64,220,80,193,103,184,121,208,124,286),
            P(715,181,715,119,728,91,755,70,789,61,825,65,850,90,858,119,858,181),
            P(993,182,993,123,1006,90,1035,69,1062,63,1093,70,1120,93,1135,124,1135,182),
            P(1587,528,1587,430,1593,408,1603,400,1615,405,1626,427,1630,463,1630,575,1618,563,1604,548)}:
            floor==1?new[]{
            P(56,386,56,292,64,265,80,244,95,241,99,269,99,353),
            P(120,331,120,240,133,204,147,178,163,165,176,168,190,192,190,295),
            P(44,628,44,542,52,509,65,491,75,488,90,503,92,592),
            P(1586,553,1586,466,1593,446,1606,436,1616,438,1624,457,1628,489,1628,595,1612,578,1598,568)}:Array.Empty<Vector2[]>();
        foreach(var p in panes){var cut=Cut(p,-1900,4);var mat=new ShaderMaterial{Shader=GD.Load<Shader>("res://HotelWindow.gdshader")};cut.Material=mat;weather.Add(mat);windowPanes.Add(cut);}
        var points=floor==0?new[]{new Vector2(796,360),new(1060,362),new(207,319),new(1515,608)}:
            floor==1?new[]{new Vector2(1100,365),new(1350,370),new(147,390),new(205,357),new(158,627),new(1515,620)}:[];
        foreach(var p in points)lights.Add(Glow(p,new(2.4f,1.25f),-1020,4));
        var lampPoints=floor==0?new[]{new Vector2(293,155),new(665,142),new(930,149),new(1193,151),new(1417,79),new(614,410),new(1079,409),new(190,557)}:
            floor==1?new[]{new Vector2(245,233),new(457,152),new(867,281),new(971,202),new(1203,195),new(1577,248)}:
            new[]{new Vector2(342,151),new(687,192),new(945,117),new(1194,167),new(1230,510),new(1560,181),new(70,581)};
        foreach(var lamp in lampPoints)glows.Add(Glow(lamp,new(.85f,.85f),1700,14));
        foreach(var r in NoOoluthLabLayout.Residents.Where(r=>r.Floor==floor))
        {
            var sprite=NoOoluthResidentArt.Sprite(r.Key);layers[8].AddChild(sprite);
            residents.Add(new(){Spec=r,Sprite=sprite,Foot=r.Home,Wait=2+residents.Count});
            NoOoluthResidentArt.Place(sprite,r.Home,Vector2.Down);
        }
        grid=NoOoluthLabLayout.Grid(floor,Pass);Foot=grid.Recover(at,at);
        if(!Pass(Foot))Foot=grid.Recover(NoOoluthLabLayout.Passages.First(p=>p.To==floor).Arrival,NoOoluthLabLayout.Entry);
        hero=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};ExplorationCharsets.Configure(hero);layers[8].AddChild(hero);
        if(!HasNode("EnduranceHUD"))ExplorationEnduranceGauge.Attach(this,()=>hero,()=>movementInventory?.Invoke(),()=>enduranceGaugeFree);
        shadow=Glow(Foot,new(.19f,.065f),0,7,false);shadow.Modulate=new Color(0,0,0,.60f);
        particles=new Node2D{ZIndex=1600};layers[15].AddChild(particles);
        particles.Draw+=()=>{
            if(reduced)return;
            for(int i=0;i<18;i++){float phase=(elapsed*.055f+i*.17f)%1;Vector2 p=new(350+(i*137)%1000,380+(i*71)%240);particles.DrawCircle(p+new Vector2(Mathf.Sin(elapsed*.4f+i)*13,-phase*28),.75f,new Color(1,.82f,.47f,.18f*Mathf.Sin(phase*Mathf.Pi)));}
        };
        if(floor==0){dialLayer=new Node2D{ZIndex=750};layers[10].AddChild(dialLayer);dialLayer.Draw+=DrawDials;}
        MountLaboratoryPassages();save(Floor,Foot);RenderHero(false);
    }
    static Texture2D? radial;
    static Texture2D Radial()
    {
        if(radial!=null)return radial;
        using var img=Image.CreateEmpty(160,160,false,Image.Format.Rgba8);
        for(int y=0;y<160;y++)for(int x=0;x<160;x++){float a=Mathf.Max(0,1-new Vector2((x-79.5f)/79.5f,(y-79.5f)/79.5f).Length());img.SetPixel(x,y,new Color(1,1,1,a*a));}
        return radial=ImageTexture.CreateFromImage(img);
    }
    Sprite2D Glow(Vector2 p,Vector2 scale,int z,int layer,bool add=true)
    {
        var s=new Sprite2D{Texture=Radial(),Position=p,Scale=scale,ZIndex=z,Modulate=Colors.Transparent};
        if(add)s.Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add};layers[layer].AddChild(s);return s;
    }
    static Color DialColor(NoOoluthWeather.Climate c)=>c switch{NoOoluthWeather.Climate.Frost=>new("#8cb3c8"),NoOoluthWeather.Climate.Drought=>new("#d8a552"),NoOoluthWeather.Climate.Storm=>new("#7389af"),NoOoluthWeather.Climate.Darkness=>new("#504a76"),NoOoluthWeather.Climate.Transition=>new("#b094b9"),_=>new("#abd092")};
    void DrawDials()
    {
        var f=forecasts();if(f.Length==0)return;
        Vector2[] centers=[new(641,498),new(701,515),new(771,526),new(843,532),new(914,526),new(985,515),new(1049,498)];
        for(int i=0;i<Math.Min(7,f.Length);i++)
        {
            var center=centers[i];dialLayer.DrawCircle(center,23,new Color("#263447"));
            dialLayer.DrawArc(center,16,-Mathf.Pi/2,Mathf.Pi*1.5f-.025f,64,DialColor(f[i].Climate),5,true);
            dialLayer.DrawCircle(center,2.4f,new Color("#be934f"));float needle=-Mathf.Pi/2+((elapsed*.06f+i*.1f)%1)*Mathf.Tau;
            dialLayer.DrawLine(center,center+Vector2.FromAngle(needle)*11,new Color("#ecbd6c"),1.7f,true);
        }
    }
    Target[] Targets()=>NoOoluthLabLayout.Stations.Where(x=>x.Floor==Floor).Select(x=>new Target(x.Key,
            x.Key=="office"&&NativeProfile.NoOoluth.CanTraceGalleries?"Comparer le dessin":x.Hint,x.At,x.Hit,false))
        .Concat(residents.Select(a=>new Target(a.Spec.Key,"Parler à "+a.Spec.Name,a.Foot,new Rect2(a.Foot-new Vector2(36,80),new(72,90)),true))).ToArray();
    bool TargetNear(Target t,Vector2 from)=>InteractionApproach.Reaches(from,t.At,p=>NoOoluthLabLayout.Can(Floor,p));
    Target? Closest()=>Targets().Where(t=>TargetNear(t,Foot)).OrderBy(t=>t.At.DistanceSquaredTo(Foot)).FirstOrDefault();
    internal void StopPath(){path.Clear();pending=null;}
    void Queue(Vector2 at,string? key=null)
    {
        path.Clear();pending=null;if(!Pass(at))return;
        if(Foot.DistanceTo(at)<4){if(key!=null)interact(key);return;}
        var p=grid.Path(Foot,at);if(p.Length==0)return;foreach(var n in p)path.Enqueue(n);pending=key;
    }
    internal bool InputEvent(InputEvent e)
    {
        if(explorationCamera.Handle(e,ExplorationCameraProfile.Close))return true;
        if(GameControls.Interact(e))
        {
            if(Closest() is {} n){StopPath();interact(n.Key);return true;}
        }
        if(e is not InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)return false;
        Vector2 p=GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
        if(Floor==0&&new Rect2(735,743,200,192).HasPoint(p))
        {
            var door=NoOoluthLabLayout.Passages.Single(x=>x.To<0);
            Queue(door.At);
            return true;
        }
        if(Targets().Where(t=>t.Hit.HasPoint(p)).OrderBy(t=>t.At.DistanceSquaredTo(p)).FirstOrDefault() is {} target)
        {
            if(TargetNear(target,Foot)){StopPath();interact(target.Key);return true;}
            Vector2 at=target.At;
            if(target.Npc)at=InteractionApproach.NearestRing(target.At,InteractionApproach.Radius-12,16,Foot,p=>Pass(p)&&TargetNear(target,p)).FirstOrDefault();
            Queue(at,target.Key);return true;
        }
        Queue(p);return true;
    }
    void RenderHero(bool moving)
    {
        ExplorationCharsets.Place(hero,Foot,NoOoluthHotelProps.ActorCell,row,ExplorationCharsets.Frame(stride,moving),flip);
        hero.ZIndex=(int)Foot.Y+120;shadow.Position=Foot;shadow.ZIndex=hero.ZIndex-1;
        hero.Modulate=Tint(Foot);
    }
    Color Tint(Vector2 at)
    {
        var result=new Color(.91f,.83f,.73f);
        if(Floor==1&&TerraceExposed(at))result=terraceActorTint;
        foreach(var l in lights)result=result.Lerp(new Color(l.Modulate.R,l.Modulate.G,l.Modulate.B),Mathf.Clamp(1-at.DistanceTo(l.Position)/180,0,1)*l.Modulate.A);
        return result;
    }
    static bool TerraceExposed(Vector2 foot)
    {
        if(terraceExposure==null||foot.X<0||foot.Y<0||foot.X>=1672||foot.Y>=941)return false;
        return terraceExposure.GetPixel((int)foot.X,(int)foot.Y).R>.5f;
    }
    void WalkResidents(float dt,bool free)
    {
        foreach(var a in residents)
        {
            bool moved=false;
            if(free&&a.Foot.DistanceTo(Foot)>82)
            {
                a.Wait-=dt;
                if(a.Wait<=0)
                {
                    Vector2 to=a.Returning?a.Spec.Home:a.Spec.Task;
                    Vector2 old=a.Foot;
                    a.Foot=ExplorationMovement.Move(a.Foot,(to-a.Foot).Normalized(),Math.Min(31*dt,a.Foot.DistanceTo(to)),p=>NoOoluthLabLayout.Can(Floor,p)&&p.DistanceTo(Foot)>45&&residents.All(o=>o==a||o.Foot.DistanceTo(p)>40));
                    moved=a.Foot.DistanceTo(old)>.01f;if(moved){a.Travel+=old.DistanceTo(a.Foot);a.Facing=(a.Foot-old).Normalized();}
                    if(a.Foot.DistanceTo(to)<4||!moved){a.Returning=!a.Returning;a.Wait=3.5f;}
                }
            }
            var facing=a.Look.Face(a.Facing,Foot-a.Foot,82,dt,!moved&&!reduced);
            NoOoluthResidentArt.Place(a.Sprite,a.Foot,facing,a.Travel,moved);
            a.Sprite.Modulate=Tint(a.Foot);
        }
    }
    internal void Tick(float dt,NoOoluthWeather.Climate climate,bool input,float night=0,float dawn=0,float dusk=0)
    {
        elapsed+=dt;transitionLock=Math.Max(0,transitionLock-dt);LayoutLaboratoryPassages(input);
        foreach(var mat in weather){mat.SetShaderParameter("weather_kind",(int)climate);mat.SetShaderParameter("motion",reduced?0f:1f);mat.SetShaderParameter("clock",elapsed);mat.SetShaderParameter("night_amount",night);mat.SetShaderParameter("dawn",dawn);mat.SetShaderParameter("dusk",dusk);}
        float flash=reduced?0:Mathf.Max(0,1-Mathf.Abs(elapsed%8-3)*9);
        Color color=climate switch{NoOoluthWeather.Climate.Drought=>new(1,.59f,.14f,.38f),NoOoluthWeather.Climate.Frost=>new(.44f,.68f,1,.26f),NoOoluthWeather.Climate.Storm=>new(.29f,.53f,.94f,.09f+flash*.3f),NoOoluthWeather.Climate.Darkness=>new(.12f,.29f,.58f,.035f),NoOoluthWeather.Climate.Transition=>new(.58f,.42f,.75f,.15f),_=>new(.76f,.86f,.55f,.19f)};
        foreach(var l in lights)l.Modulate=color.Lerp(new Color(.20f,.34f,.65f,.06f),night);
        terraceActorTint=new Color(.91f,.83f,.73f).Lerp(new Color(color.R,color.G,color.B),.30f+Mathf.Min(.18f,color.A*.4f))
            .Lerp(new Color(1f,.77f,.55f),dawn*.14f+dusk*.28f)
            .Lerp(new Color(.45f,.52f,.75f),night*.52f);
        for(int i=0;i<glows.Count;i++)glows[i].Modulate=new Color(1,.48f,.13f,reduced?.13f:.13f+.035f*Mathf.Sin(elapsed*3+i*1.6f));
        particles.QueueRedraw();if(Floor==0)dialLayer.QueueRedraw();
        enduranceGaugeFree=input&&briefing.Count==0;
        if(briefing.Count>0){explorationCamera.Suspend();Scale=Vector2.One;Position=Vector2.Zero;TickBriefing(dt);return;}
        Vector2 before=Foot;
        if(input)
        {
            var d=ExplorationMovement.Direction();
            var bag=movementInventory?.Invoke();var party=NativePrologueInventory.ForestExplorationParty(NativeProfile.NoOoluth.HizumiMissing);
            if(d!=Vector2.Zero){StopPath();Foot=ExplorationMovement.MovePlayer(Foot,d,145*dt,Pass,bag,party,dt);}
            else Foot=ExplorationMovement.FollowPlayer(Foot,path,145*dt,Pass,out _,bag,party,dt);
        }
        var delta=Foot-before;bool moved=delta.LengthSquared()>.001f;
        if(moved){stride+=delta.Length();row=NoOoluthResidentArt.Facing(delta.Normalized());flip=delta.X<0;save(Floor,Foot);}
        RenderHero(moved);WalkResidents(dt,input&&pending is null);
        if(input)explorationCamera.Apply(this,GetViewportRect().Size,NoOoluthLabLayout.Extent,Foot,dt,reduced,ExplorationCameraProfile.Close);
        else if(dt==0){explorationCamera.Suspend();Scale=Vector2.One;Position=Vector2.Zero;}
        if(input&&pending is {} key&&Targets().FirstOrDefault(t=>t.Key==key) is {} target&&TargetNear(target,Foot)){StopPath();interact(key);return;}
        if(input&&path.Count==0&&pending!=null)pending=null;
        // Preserve the short arrival lock, but remember an actual approach
        // performed during it. A click close to the door may finish walking
        // before the lock expires; it must not become a dead end.
        var passage=input?NoOoluthLabLayout.Passages.FirstOrDefault(p=>p.From==Floor&&
            (p.To<0 ? Foot.Y>=p.At.Y-18&&Mathf.Abs(Foot.X-p.At.X)<84 : p.At.DistanceTo(Foot)<22)):null;
        if(passage==null||moved&&Foot.DistanceSquaredTo(passage.At)>before.DistanceSquaredTo(passage.At)+.001f)touchedPassage=null;
        else if(moved&&Foot.DistanceSquaredTo(passage.At)<before.DistanceSquaredTo(passage.At)-.001f)
            touchedPassage=passage;
        if(touchedPassage!=null&&touchedPassage==passage&&transitionLock<=0)
            Travel(touchedPassage);
    }
    internal void VerifyDepth()
    {
        if(layers.Length!=16||layers.SelectMany(l=>l.GetChildren()).OfType<Polygon2D>().Count()<NoOoluthLabLayout.Covers[Floor].Length)throw new Exception("Plans de profondeur laboratoire manquants.");
        if(windowPanes.Count!=(Floor==NoOoluthLabLayout.Basement?0:4))throw new Exception("Vitrage laboratoire incomplet.");
        if(Floor==NoOoluthLabLayout.Upper)
        {
            if(terraceWeather==null||weather.Count!=5||terraceExposure==null||
                !TerraceExposed(new(1300,360))||TerraceExposed(new(820,460))||TerraceExposed(new(1600,540)))
                throw new Exception("Eclairage terrasse mal séparé de l’intérieur.");
            // Every redrawn architectural/foreground cut must sample the
            // same exposure matte rather than undoing the background shader.
            foreach(var cover in layers.SelectMany(l=>l.GetChildren()).OfType<Polygon2D>().Except(windowPanes))
                if(cover.Material!=terraceWeather)throw new Exception("Météo disjointe sur un meuble extérieur.");
            foreach(var p in new[]{new Vector2(1390,84),new(1280,287),new(1028,303),new(1460,350)})
            {
                var m=terraceExposure.GetPixel((int)p.X,(int)p.Y);
                if(m.R<.9f||m.G>.1f||m.B>.1f)throw new Exception($"Instrument de terrasse non protégé : {p}.");
            }
        }
        if(Floor==NoOoluthLabLayout.Ground)
        {
            // A19: the planetarium's higher projection may overlap a legal
            // rear foot, but its physical base is solid and sorts by y=630.
            var calendar=NoOoluthLabLayout.Covers[0][0];
            if(calendar.Foot!=630||!Geometry2D.IsPointInPolygon(new(835,400),calendar.Poly)||
                !NoOoluthLabLayout.Can(0,new(835,400))||NoOoluthLabLayout.Can(0,new(835,550))||
                400+120>=calendar.Foot+120||665+120<=calendar.Foot+120)
                throw new Exception("Appui/profondeur du planétaire incohérent.");
        }
        foreach(var a in residents)if(a.Sprite.Texture is not AtlasTexture tex||tex.Atlas.GetWidth()!=2176||tex.Atlas.GetHeight()!=640||!NoOoluthLabLayout.Can(Floor,a.Foot))throw new Exception("Charset/appui "+a.Spec.Key);
        foreach(var t in Targets())
        {
            var p=t.Npc?Enumerable.Range(0,16).Select(i=>t.At+Vector2.FromAngle(i*Mathf.Tau/16)*54).FirstOrDefault(Pass):t.At;
            if(grid.Path(Foot,p).Length==0&&Foot.DistanceTo(p)>10)throw new Exception("Interaction inaccessible "+t.Key);
        }
    }
    internal void VerifyInteract(string key,NoOoluthWeather.Climate climate,Func<bool> opened)
    {
        var t=Targets().Single(x=>x.Key==key);
        var click=GetGlobalTransformWithCanvas()*t.Hit.GetCenter();
        if(!InputEvent(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=click}))throw new Exception("Clic non reconnu "+key);
        for(int i=0;i<1500&&!opened();i++)Tick(.06f,climate,true);
        if(!opened())throw new Exception($"Interaction {key} non atteinte depuis {Foot}.");
    }
    internal void VerifyTravel(Vector2 to,int next,NoOoluthWeather.Climate climate)
    {
        transitionLock=0;Queue(to);for(int i=0;i<1800&&Floor!=next;i++)Tick(.06f,climate,true);
        if(Floor!=next)throw new Exception($"Passage laboratoire {Floor} vers {next} impossible à {Foot}.");
    }
}
