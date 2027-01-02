using Godot;

// Indoor rendering shares the live regional climate, but never the regional
// collision/weather exposure. No independently simulated time or combat here.
internal sealed partial class NoOoluthHotel : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    readonly Action<int,Vector2> save;
    readonly Func<NativePrologueInventory?>? movementInventory;
    bool enduranceGaugeFree;
    readonly Action leave;
    readonly Action<int> dialogue;
    sealed record Resident(int Id,int Floor,Vector2 Foot){internal string Name=>NoOoluthHotelConversations.Get(Id).Name;}
    static readonly Resident[] AllResidents=[
        new(0,0,new(438,275)),new(1,0,new(649,357)),new(2,0,new(529,490)),new(3,0,new(1026,365)),
        new(4,0,new(1380,620)),new(5,0,new(1060,640)),new(6,1,new(1075,411)),new(7,0,new(895,350))];
    IEnumerable<Resident> Residents=>NativeProfile.NoOoluth.MinaDreamWakeFinished?AllResidents.Where(n=>n.Id is 0 or 6):AllResidents;
    internal int ResidentCount=>residents.Count;
    readonly Dictionary<int,ExplorationCharsets.Attention> looks=[];
    Resident? pendingResident;
    readonly List<Sprite2D> residents=[];
    readonly List<(Sprite2D Sprite,Vector2 Foot,string Key)> cast=[];
    Vector2 castTarget;
    NoOoluthHotelConversations.Gesture gesture;
    float gestureTime;
    internal int CastCount=>cast.Count;
    bool reduced;
    internal void SetReducedMotion(bool value)=>reduced=value;
    readonly Queue<Vector2> path=new();
    Node2D[] layers=[];
    CampGrid grid=null!;
    internal CampGrid RadarGrid=>grid;
    Sprite2D hero=null!,heroShadow=null!;
    Texture2D plate=null!;
    ShaderMaterial glass=null!;
    readonly List<Sprite2D> glow=[],windowLight=[];
    readonly List<(Sprite2D Sprite,Vector2 Foot)> furnishings=[];
    Color currentWindowSpill=new(.76f,.86f,.55f,.19f);
    static readonly Color PersonBaseTint=new(.91f,.83f,.73f),FurnitureBaseTint=new(.92f,.85f,.77f);
    Node2D atmosphere=null!;
    readonly List<Polygon2D> covers=[];
    float elapsed,stride;
    int row;bool flip,hold;
    internal int Floor {get;private set;}
    internal Vector2 Foot {get;private set;}
    internal bool NearStair=>Floor==0 ? Foot.DistanceTo(NoOoluthHotelLayout.GroundStairs)<28 :
        Foot.Y<=344&&Mathf.Abs(Foot.X-NoOoluthHotelLayout.UpperStairs.X)<57;
    // Speaking over the receptionist's own counter is legitimate; do not
    // allow a dialogue through any other furniture or a bedroom wall.
    bool ResidentContact(Resident n,Vector2 from)=>n.Floor==Floor&&InteractionApproach.Reaches(from,n.Foot,p=>
        NoOoluthHotelLayout.Can(Floor,p)||(n.Id==0&&new Rect2(355,267,166,55).HasPoint(p)));
    Resident? NearestResident=>Residents.Where(n=>ResidentContact(n,Foot))
        .OrderBy(n=>Foot.DistanceSquaredTo(n.Foot)).FirstOrDefault();
    sealed record HotelContact(Vector2 Anchor,string Hint,Func<bool> Use);
    HotelContact? SelectedContact()
    {
        var contacts=new List<HotelContact>();
        foreach(var loot in new[]{"crystal","apple"}.Where(LootNear))
            contacts.Add(new(loot=="crystal"?CrystalFoot:AppleReach,"Ramasser",()=>CollectLoot(loot)));
        if(NearestResident is {} n)contacts.Add(new(n.Foot,"Parler à "+n.Name,()=>{StopPath();dialogue(n.Id);return true;}));
        return contacts.OrderBy(c=>Foot.DistanceSquaredTo(c.Anchor)).FirstOrDefault();
    }
    internal string? NearbyHint=>SelectedContact()?.Hint;
    void ChangeFloor()=>Mount(1-Floor,Floor==0?NoOoluthHotelLayout.UpperStairs+new Vector2(0,84):NoOoluthHotelLayout.GroundStairs+new Vector2(0,65));
    internal bool NearExit=>Floor==0&&Foot.DistanceTo(NoOoluthHotelLayout.Exit)<30;
    internal int LayerCount=>layers.Length;
    internal void VerifyDepth()
    {
        foreach(var p in NoOoluthHotelProps.All.Where(p=>p.Floor==Floor))
        {
            var sprite=layers[p.Layer].GetChildren().OfType<Sprite2D>().Single(s=>Mathf.IsEqualApprox(s.Position.Y,p.Foot.Y-p.Height)&&Mathf.IsEqualApprox(s.Position.X+s.Texture.GetWidth()*s.Scale.X/2,p.Foot.X));
            if(sprite.ZIndex!=(int)p.Foot.Y+120||!NoOoluthHotelProps.Blocks(Floor,p.Footprint.GetCenter()))throw new InvalidOperationException("Appui meuble incohérent : "+p.Asset);
            // The plane is determined by ground contact, not the top of the bitmap.
            // Verify that a legal point behind/in front, when available, sorts correctly.
            foreach(var sign in new[]{-1,1})
            {
                var point=p.Foot+new Vector2(0,sign<0?-p.Depth-15:15);
                if(!grid.Can(point))continue;
                if(sign<0&&(int)point.Y+120>=sprite.ZIndex||sign>0&&(int)point.Y+120<=sprite.ZIndex)throw new InvalidOperationException("Profondeur meuble incohérente : "+p.Asset);
            }
        }
        foreach(var resident in residents)
            if(resident.Texture is not AtlasTexture a||a.Atlas.GetWidth()!=2176||a.Atlas.GetHeight()!=640)throw new InvalidOperationException("Atlas de marche PNJ incomplet");
        if(windowLight.Count!=(Floor==0?4:8))throw new InvalidOperationException("Eclairage incident hôtel incomplet");
        foreach(var n in Residents.Where(n=>n.Floor==Floor))
            if(residentSprites.TryGetValue(n.Id,out var sprite)&&sprite.Modulate!=WindowTint(currencyResident?.Id==n.Id?currencyAt:n.Foot,PersonBaseTint))
                throw new InvalidOperationException("PNJ non éclairé par les fenêtres : "+n.Name);
        foreach(var (sprite,at) in furnishings)
            if(sprite.Modulate!=WindowTint(at,FurnitureBaseTint,.60f))throw new InvalidOperationException("Meuble non éclairé par les fenêtres.");

    }
    internal NoOoluthHotel(Action<int,Vector2> save,Action leave,Action<int> dialogue,bool reduced,Func<NativePrologueInventory> bag,Action checkpoint,Action<int> currencySpeech,Func<NativePrologueInventory?>? movementInventory=null){this.movementInventory=movementInventory;this.save=save;this.leave=leave;this.dialogue=dialogue;this.reduced=reduced;this.bag=bag;this.checkpoint=checkpoint;this.currencySpeech=currencySpeech;}
    static Vector2[] P(params float[] xy)=>Enumerable.Range(0,xy.Length/2).Select(i=>new Vector2(xy[i*2],xy[i*2+1])).ToArray();
    static Vector2[] R(float x,float y,float w,float h)=>P(x,y,x+w,y,x+w,y+h,x,y+h);
    internal void Mount(int floor,Vector2 foot)
    {
        EndConversation();Floor=floor;
        bool pass(Vector2 p)=>NoOoluthHotelLayout.Can(floor,p)&&!Residents.Any(n=>n.Floor==floor&&p.DistanceTo(n.Foot)<18);
        const int unit=10,cols=168,rows=95;grid=new CampGrid(cols,rows,unit,Enumerable.Range(0,cols*rows).Select(i=>pass(new(i%cols*unit,i/cols*unit))).ToArray(),pass);Foot=grid.Recover(foot,floor==0?NoOoluthHotelLayout.Entry:NoOoluthHotelLayout.UpperStairs);
        foreach(var layer in layers){RemoveChild(layer);layer.QueueFree();}
        glow.Clear();windowLight.Clear();furnishings.Clear();covers.Clear();residents.Clear();residentSprites.Clear();looks.Clear();pendingResident=null;path.Clear();row=0;flip=false;hold=true;
        // 16 ordered semantic passes retain the No'Ooluth scene convention.
        layers=Enumerable.Range(0,16).Select(i=>new Node2D{Name=$"HotelLayer{i:00}"}).ToArray();foreach(var l in layers)AddChild(l);
        plate=GD.Load<Texture2D>($"res://assets/noooluth-hotel/rework/{(floor==0?"ground":"upper")}-shell.png");
        var backdrop=new Sprite2D{Texture=plate,Centered=false,Scale=NoOoluthHotelLayout.Extent/plate.GetSize(),ZIndex=-2000};layers[0].AddChild(backdrop);
        // Floor and fixed architecture are baked at the rear. The front wall,
        // door arch and partitions are clipped precisely and drawn separately.
        foreach(var prop in NoOoluthHotelProps.All.Where(p=>p.Floor==floor))
        {
            var shadow=new Sprite2D{Texture=Radial(),Position=prop.Foot-new Vector2(0,prop.Depth*.35f),Scale=new Vector2((prop.Width+14)/160,(prop.Depth+14)/160),Modulate=new Color(.09f,.045f,.025f,.48f),ZIndex=(int)prop.Foot.Y+118};
            layers[7].AddChild(shadow);
            var propSprite=NoOoluthHotelProps.Build(prop);
            layers[prop.Layer].AddChild(propSprite);furnishings.Add((propSprite,prop.Foot));
        }
        glass=new ShaderMaterial{Shader=GD.Load<Shader>("res://HotelWindow.gdshader")};
        var panes=floor==0?new[]{P(66,326,65,228,72,200,94,183,112,192,124,218,124,284),P(715,181,715,119,728,91,755,70,789,61,825,65,850,90,858,119,858,181),P(993,182,993,123,1006,90,1035,69,1062,63,1093,70,1120,93,1135,124,1135,182),P(1586,526,1586,442,1595,420,1608,406,1621,415,1633,444,1633,572)}:
        new[]{P(65,326,65,227,75,201,97,181,115,192,124,227,124,283),P(445,163,445,117,458,90,478,72,505,64,537,67,558,87,570,117,570,163),P(863,158,863,113,878,84,906,65,933,60,961,68,985,88,996,115,996,158),P(188,806,197,782,232,760,265,762,291,784,299,806),P(613,801,624,781,651,761,686,760,714,781,723,801),P(1003,803,1013,781,1039,765,1070,763,1095,781,1104,803),P(1189,803,1199,780,1227,762,1259,764,1284,782,1293,803),P(1380,802,1390,778,1417,762,1446,764,1472,783,1480,802)};
        foreach(var pane in panes){var poly=Cut(pane,-1900,2);poly.Material=glass;}
        var incident=floor==0?new[]{new Vector2(796,360),new(1060,362),new(207,319),new(1515,608)}:new[]{new Vector2(483,277),new(933,266),new(190,251),new(245,717),new(672,722),new(1060,722),new(1240,722),new(1430,722)};
        foreach(var point in incident){var light=new Sprite2D{Texture=Radial(),Position=point,Scale=new Vector2(2.15f,1.08f),ZIndex=-1100,Modulate=currentWindowSpill,Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};layers[4].AddChild(light);windowLight.Add(light);}
        atmosphere=new Node2D{ZIndex=1550};layers[15].AddChild(atmosphere);atmosphere.Draw+=()=>{
            if(reduced)return;
            if(Floor==0)for(int i=0;i<17;i++){float phase=(elapsed*.28f+i*.173f)%1;Vector2 p=new(175+Mathf.Sin(i*2.7f+phase*2)*22,535-phase*87);atmosphere.DrawCircle(p,1.2f+.7f*Mathf.Sin(i*3),new Color(1,.58f,.18f,.55f*(1-phase)));}
            for(int i=0;i<22;i++){float phase=(elapsed*.055f+i*.137f)%1;var p=new Vector2(250+(i*97)%1130,350+(i*61)%290)+new Vector2(14*Mathf.Sin(elapsed*.35f+i),-phase*24);atmosphere.DrawCircle(p,.65f,new Color(1,.88f,.58f,.14f*Mathf.Sin(phase*Mathf.Pi)));}
        };
        // Only permanent structural occlusion is cut from the plate.
        // Portable furnishings already have transparent silhouettes and y-sort.
        var shapes=floor==0?new[]{
            (P(0,664,96,717,238,736,415,758,502,788,608,791,679,770,679,941,0,941),900),
            (P(902,786,1024,793,1147,758,1440,737,1571,700,1672,620,1672,941,902,941),900),
            (P(652,903,652,811,688,761,744,730,798,713,852,715,905,737,946,781,976,815,976,903,881,903,881,825,855,793,816,768,777,776,739,800,724,835,724,903),893)}:
            new[]{(R(0,479,225,65),535),(R(322,479,126,65),535),(R(449,479,59,335),813),(R(510,479,117,65),535),(R(720,479,142,65),535),(R(857,479,70,335),813),(R(927,479,244,65),535),(R(1272,479,298,65),535)};
        foreach(var (poly,z) in shapes)covers.Add(Cut(poly,z+120,13));
        foreach(var n in Residents.Where(n=>n.Floor==floor)){
            looks[n.Id]=new();
            var sprite=NoOoluthResidentArt.Sprite(n.Id);NoOoluthResidentArt.Place(sprite,n.Foot,Vector2.Down);
            layers[8].AddChild(sprite);residents.Add(sprite);residentSprites[n.Id]=sprite;
        }
        var lights=floor==0?new[]{new Vector2(157,526),new(371,240),new(664,142),new(929,150),new(1190,161),new(1181,408),new(1214,552),new(1482,79)}:new[]{new Vector2(290,209),new(402,215),new(755,248),new(868,232),new(1070,211),new(1511,79),new(323,661),new(743,654),new(1140,669),new(1324,667)};
        foreach(var light in lights){var s=new Sprite2D{Texture=Radial(),Position=light,Scale=new Vector2(1.7f,.9f),ZIndex=1700,Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add},Modulate=new Color(1,.46f,.10f,.20f)};layers[14].AddChild(s);glow.Add(s);}
        heroShadow=new Sprite2D{Texture=Radial(),Scale=new Vector2(.23f,.08f),Modulate=new Color(0,0,0,.60f),ZIndex=0};layers[7].AddChild(heroShadow);
        hero=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};ExplorationCharsets.Configure(hero);layers[8].AddChild(hero);
        if(!HasNode("EnduranceHUD"))ExplorationEnduranceGauge.Attach(this,()=>hero,()=>movementInventory?.Invoke(),()=>enduranceGaugeFree);
        MountLoot();MountHotelPassages();save(Floor,Foot);RenderHero(false);RefreshWindowLighting();
    }
    Polygon2D Cut(Vector2[] p,int z,int layer)
    {
        var node=new Polygon2D{Polygon=p,Texture=plate,UV=p.Select(v=>v*plate.GetSize()/NoOoluthHotelLayout.Extent).ToArray(),ZIndex=z};layers[layer].AddChild(node);return node;
    }
    static Texture2D? radial;
    static Texture2D Radial()
    {
        if(radial!=null)return radial;
        using var img=Image.CreateEmpty(160,160,false,Image.Format.Rgba8);
        for(int y=0;y<160;y++)for(int x=0;x<160;x++){float a=Mathf.Max(0,1-new Vector2((x-79.5f)/79.5f,(y-79.5f)/79.5f).Length());img.SetPixel(x,y,new Color(1,1,1,a*a));}
        return radial=ImageTexture.CreateFromImage(img);
    }
    internal void Tick(float dt,NoOoluthWeather.Climate climate,bool input,float night=0,float dawn=0,float dusk=0)
    {
        enduranceGaugeFree=input&&!Sleeping&&!CurrencyBusy;
        elapsed+=dt;gestureTime+=dt;LayoutHotelPassages(input);atmosphere.QueueRedraw();glass.SetShaderParameter("weather_kind",(int)climate);glass.SetShaderParameter("motion",reduced?0f:1f);glass.SetShaderParameter("clock",elapsed);glass.SetShaderParameter("night_amount",night);glass.SetShaderParameter("dawn",dawn);glass.SetShaderParameter("dusk",dusk);
        for(int i=0;i<glow.Count;i++){float k=reduced?.17f:.17f+.04f*Mathf.Sin(elapsed*2.7f+i*1.9f)+.025f*Mathf.Sin(elapsed*6.6f+i);glow[i].Modulate=new Color(1,.46f,.1f,k);}
        float lightning=reduced?0:Mathf.Max(0,1-Mathf.Abs(elapsed%8-3)*9);
        var spill=climate switch{NoOoluthWeather.Climate.Drought=>new Color(1,.59f,.14f,.38f),NoOoluthWeather.Climate.Frost=>new Color(.44f,.68f,1,.26f),NoOoluthWeather.Climate.Storm=>new Color(.29f,.53f,.94f,.09f+lightning*.3f),NoOoluthWeather.Climate.Darkness=>new Color(.12f,.29f,.58f,.035f),NoOoluthWeather.Climate.Transition=>new Color(.58f,.42f,.75f,.15f),_=>new Color(.76f,.86f,.55f,.19f)};
        currentWindowSpill=spill.Lerp(new Color(1f,.68f,.36f,.20f),dawn*.45f)
            .Lerp(new Color(.93f,.42f,.31f,.20f),dusk*.55f)
            .Lerp(new Color(.20f,.34f,.65f,.06f),night);
        foreach(var light in windowLight)light.Modulate=currentWindowSpill;
        if(Sleeping){explorationCamera.Suspend();Scale=Vector2.One;Position=Vector2.Zero;AdvanceSleep(dt);RefreshWindowLighting();return;}
        AdvanceCurrency(dt);if(CurrencyBusy){explorationCamera.Suspend();Scale=Vector2.One;Position=Vector2.Zero;}
        if(input&&!CurrencyBusy&&cast.Count==0)
            foreach(var n in Residents)
                if(residentSprites.TryGetValue(n.Id,out var sprite))
                {
                    var facing=looks[n.Id].Face(Vector2.Down,Foot-n.Foot,Reach(n),dt,!reduced);
                    NoOoluthResidentArt.Place(sprite,n.Foot,facing);
                }
        RefreshWindowLighting();RenderCast();if(CurrencyBusy)input=false;
        var before=Foot;var d=input?ExplorationMovement.Direction():Vector2.Zero;
        if(d==Vector2.Zero)hold=false;
        if(input&&!hold)
        {
            var bag=movementInventory?.Invoke();var party=NativePrologueInventory.ForestExplorationParty(NativeProfile.NoOoluth.HizumiMissing);
            if(d!=Vector2.Zero){path.Clear();pendingResident=null;pendingLoot=null;Foot=ExplorationMovement.MovePlayer(Foot,d,145*dt,grid.Can,bag,party,dt);}
            else Foot=ExplorationMovement.FollowPlayer(Foot,path,145*dt,grid.Can,out _,bag,party,dt);
        }
        var moved=Foot-before;if(moved.LengthSquared()>.001f){stride+=moved.Length();row=new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(moved.X),moved.Y)*4/Mathf.Pi)];flip=moved.X<0;save(Floor,Foot);}
        RenderHero(moved.LengthSquared()>.001f);SetVeil(showingVeil);
        if(input)explorationCamera.Apply(this,GetViewportRect().Size,NoOoluthHotelLayout.Extent,Foot,dt,reduced,ExplorationCameraProfile.Close);
        else if(dt==0){explorationCamera.Suspend();Scale=Vector2.One;Position=Vector2.Zero;}
        if(input&&pendingLoot is {} loot&&LootNear(loot)){CollectLoot(loot);return;}
        if(input&&pendingResident is {} target&&ResidentContact(target,Foot)){path.Clear();pendingResident=null;dialogue(target.Id);return;}
        if(input&&!hold&&moved.LengthSquared()>.001f){if(NearExit){leave();return;}if(NearStair)ChangeFloor();}
    }
    Color WindowTint(Vector2 at,Color baseTint,float influence=.8f)
    {
        var result=baseTint;
        foreach(var light in windowLight)
        {
            float strength=Mathf.Clamp(1-at.DistanceTo(light.Position)/135,0,1)*light.Modulate.A;
            result=result.Lerp(new Color(light.Modulate.R,light.Modulate.G,light.Modulate.B),strength*influence);
        }
        return result;
    }
    void RefreshWindowLighting()
    {
        foreach(var n in Residents.Where(n=>n.Floor==Floor))
            if(residentSprites.TryGetValue(n.Id,out var sprite))
                sprite.Modulate=WindowTint(currencyResident?.Id==n.Id?currencyAt:n.Foot,PersonBaseTint);
        foreach(var (sprite,at) in furnishings)sprite.Modulate=WindowTint(at,FurnitureBaseTint,.60f);
        foreach(var a in sleepers)if(GodotObject.IsInstanceValid(a.Sprite))a.Sprite.Modulate=WindowTint(a.Foot,PersonBaseTint);
        foreach(var h in sleepingHeads)if(GodotObject.IsInstanceValid(h))h.Modulate=WindowTint(h.Position,PersonBaseTint);
    }
    void RenderHero(bool moving)
    {
        heroShadow.Position=Foot;heroShadow.ZIndex=(int)Foot.Y+119;
        ExplorationCharsets.Place(hero,Foot,NoOoluthHotelProps.ActorCell,row,ExplorationCharsets.Frame(stride,moving),flip);
        hero.ZIndex=(int)Foot.Y+120;hero.Modulate=WindowTint(Foot,PersonBaseTint);
    }
    internal void StageConversation(int id,NoOoluthHotelConversations.Line[] lines)
    {
        EndConversation();path.Clear();pendingResident=null;
        castTarget=currencyResident is {} curr&&curr.Id==id?currencyAt:Residents.Single(n=>n.Id==id).Foot;
        if(residentSprites.TryGetValue(id,out var residentActor)){NoOoluthResidentArt.Place(residentActor,castTarget,(Foot-castTarget).Normalized());residentActor.Modulate=WindowTint(castTarget,PersonBaseTint);}
        var direction=(castTarget-Foot).Normalized();if(direction==Vector2.Zero)direction=Vector2.Up;
        foreach(var (speaker,key,sign) in new[]{(NoOoluthHotelConversations.Speaker.Mina,"mina",-1),(NoOoluthHotelConversations.Speaker.Satyr,"thomas",1)})
        {
            if(!lines.Any(l=>l.Who==speaker))continue;
            var want=Foot+direction.Rotated(sign*Mathf.Pi*.5f)*58;
            var candidates=Enumerable.Range(0,32).SelectMany(a=>new[]{45f,64f,83f}.Select(dist=>Foot+Vector2.Right.Rotated(a*Mathf.Tau/32)*dist))
                .Where(p=>grid.Can(p)&&cast.All(c=>c.Foot.DistanceTo(p)>42)&&p.DistanceTo(castTarget)>34).OrderBy(p=>p.DistanceSquaredTo(want)).ToArray();
            if(candidates.Length==0)continue;
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);layers[8].AddChild(sprite);cast.Add((sprite,candidates[0],key));
        }
        // The player and companions face the person they are addressing.
        row=new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(direction.X),direction.Y)*4/Mathf.Pi)];flip=direction.X<0;RenderHero(false);RenderCast();
    }
    internal void SetGesture(NoOoluthHotelConversations.Gesture next){gesture=next;gestureTime=0;RenderCast();}
    internal void EndConversation(){foreach(var actor in cast)actor.Sprite.QueueFree();cast.Clear();gesture=NoOoluthHotelConversations.Gesture.None;gestureTime=0;}
    void RenderCast()
    {
        foreach(var (sprite,at,key) in cast)
        {
            var d=(castTarget-at).Normalized();if(d==Vector2.Zero)d=Vector2.Down;
            var foot=at;float angle=0;
            if(key=="mina"&&gesture==NoOoluthHotelConversations.Gesture.ShowOurson)
            {
                var offered=at+d*(reduced?8:12*Mathf.SmoothStep(0,.35f,Math.Min(gestureTime,.35f)));if(grid.Can(offered))foot=offered;
            }
            if(key=="mina"&&gesture==NoOoluthHotelConversations.Gesture.Nod&&!reduced)angle=Mathf.Sin(Math.Min(gestureTime,.65f)/.65f*Mathf.Pi*2)*.035f;
            int facing=new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi)];
            ExplorationCharsets.Place(sprite,foot,NoOoluthHotelProps.ActorCell,facing,0,d.X<0);sprite.Rotation=angle;
            if(angle!=0)sprite.Position=foot-(new Vector2(ExplorationCharsets.FootX,ExplorationCharsets.FootY)*sprite.Scale).Rotated(angle);
            sprite.ZIndex=(int)foot.Y+120;sprite.Modulate=WindowTint(foot,PersonBaseTint);
        }
    }
    internal void VerifyTalkAt(int id,NoOoluthWeather.Climate climate,Func<bool> talking)
    {
        var n=Residents.Single(r=>r.Id==id&&r.Floor==Floor);
        var click=GetGlobalTransformWithCanvas()*(VisualFoot(n)-new Vector2(0,40));
        if(!InputEvent(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=click}))throw new Exception("Clic PNJ non reconnu.");
        for(int i=0;i<2000&&!talking();i++)Tick(.06f,climate,true);
        if(!talking()||!ResidentContact(n,Foot))throw new Exception("Approche de "+n.Name+" impossible.");
    }
    internal void VerifyTravel(Vector2 destination,int next,NoOoluthWeather.Climate climate)
    {
        var route=grid.Path(Foot,destination);if(route.Length==0)throw new Exception("Trajet hôtel indisponible.");
        path.Clear();foreach(var p in route)path.Enqueue(p);
        for(int i=0;i<2000&&Floor!=next;i++)Tick(.06f,climate,true);
        if(Floor!=next)throw new Exception("Escalier hôtel non franchi.");
    }
    internal void VerifyResidents()
    {
        foreach(var n in Residents.Where(n=>n.Floor==Floor))
        {
            var candidates=InteractionApproach.Ring(n.Foot,Reach(n)-12,32).Where(p=>grid.Can(p)&&ResidentContact(n,p));
            if(!candidates.Any(p=>grid.Path(Foot,p).Length>0))throw new InvalidOperationException("PNJ hôtel inaccessible : "+n.Name);
        }
        if(residents.Count!=Residents.Count(n=>n.Floor==Floor))throw new InvalidOperationException("PNJ hôtel absent.");
    }
    static Vector2 VisualFoot(Resident n)=>n.Foot;
    static float Reach(Resident n)=>InteractionApproach.Radius;
    internal void CaptureClimatePhase(NoOoluthWeather.Climate climate){elapsed=climate==NoOoluthWeather.Climate.Storm?2.99f:.2f;Tick(0,climate,false);}
    internal bool InputEvent(InputEvent e)
    {
        if(explorationCamera.Handle(e,ExplorationCameraProfile.Close))return true;
        if(CurrencyBusy||Sleeping)return true;
        if(GameControls.Interact(e))
        {
            if(SelectedContact() is {} contact&&contact.Use())return true;
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse){var at=GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;if(Floor==1&&new Rect2(1358,145,174,199).HasPoint(at))at=NoOoluthHotelLayout.UpperStairs;
            if(LootClick(at))return true;pendingLoot=null;var target=Residents.Where(n=>n.Floor==Floor&&new Rect2(VisualFoot(n)-new Vector2(36,80),new(72,83)).HasPoint(at)).OrderBy(n=>at.DistanceSquaredTo(n.Foot)).FirstOrDefault();
            if(target!=null){if(ResidentContact(target,Foot)){path.Clear();pendingResident=null;dialogue(target.Id);return true;}foreach(var cand in InteractionApproach.NearestRing(target.Foot,Reach(target)-12,16,Foot,p=>grid.Can(p)&&ResidentContact(target,p))){var steps=grid.Path(Foot,cand);if(steps.Length==0)continue;path.Clear();foreach(var step in steps)path.Enqueue(step);pendingResident=target;break;}return true;}
            pendingResident=null;var route=grid.Path(Foot,at);if(route.Length>0){path.Clear();foreach(var p in route)path.Enqueue(p);}return true;}return false;
    }
}
