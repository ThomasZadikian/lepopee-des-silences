using Godot;
using System.Text.Json;

/// <summary>Semantic surfaces belong to the painted ground, not its colour,
/// camera, or collision mask. Last matching region overrides the default.</summary>
internal sealed class SoundscapeDefinition
{
    internal record Surface(string Material,Vector2[] Polygon);
    internal record Emitter(string Sound,Vector2[] Points,float Range,float Db);
    internal static readonly string[] Materials=["earth","grass","gravel","stone","wet-stone","wood"];
    internal static readonly string[] Maps=["clairiere","camp","vestibule","galerie","lentilles","folie","grotte","faille","corridor","faille-nord"];
    internal string Default {get;}
    internal float Stride {get;}
    internal bool Inside {get;}
    internal string Bed {get;}
    internal float BedDb {get;}
    internal IReadOnlyList<Surface> Surfaces {get;}
    internal IReadOnlyList<Emitter> Sources {get;}
    static JsonElement Json(string path)=>JsonDocument.Parse(Godot.FileAccess.GetFileAsString(path)).RootElement.Clone();
    static Vector2 P(JsonElement a)=>new(a[0].GetSingle(),a[1].GetSingle());
    static Vector2[] Poly(JsonElement e)=>e.EnumerateArray().Select(P).ToArray();
    internal SoundscapeDefinition(string map)
    {
        var d=Json("res://assets/audio/soundscapes.json").GetProperty(map);
        Default=d.GetProperty("default").GetString()!;
        Stride=d.GetProperty("stride").GetSingle();
        Inside=d.GetProperty("inside").GetBoolean();
        Bed=d.GetProperty("bed").GetString()!;
        BedDb=d.GetProperty("bedDb").GetSingle();
        var extent=P(d.GetProperty("extent"));
        var zones=d.GetProperty("surfaces").EnumerateArray().Select(s=>new Surface(s.GetProperty("material").GetString()!,
            Poly(s.GetProperty("polygon")).Select(p=>p*extent).ToArray())).ToList();
        // These are actual traversable crossings from the same authoritative
        // geometry as movement. Do not copy their shape into an audio map.
        if(d.TryGetProperty("geometry",out var geometry))
        {
            string key=geometry.GetString()!;
            var room=Json("res://assets/temple/"+key+".json");
            if(key=="grotte")
                foreach(var b in room.GetProperty("bridges").EnumerateArray())
                {
                    var r=new Rect2(b[0].GetSingle(),b[1].GetSingle(),b[2].GetSingle(),b[3].GetSingle());
                    zones.Add(new("stone",[r.Position,new(r.End.X,r.Position.Y),r.End,new(r.Position.X,r.End.Y)]));
                }
            else if(key=="faille")
                foreach(var crossing in room.GetProperty("crossings").EnumerateArray())
                    zones.Add(new("stone",Poly(crossing)));
        }
        Surfaces=zones;
        Sources=d.GetProperty("sources").EnumerateArray().Select(s=>new Emitter(s.GetProperty("sound").GetString()!,
            s.TryGetProperty("line",out var line)?Poly(line):[P(s.GetProperty("at"))],s.GetProperty("range").GetSingle(),s.GetProperty("db").GetSingle())).ToArray();
        if(!Materials.Contains(Default)||Stride<20||Surfaces.Any(s=>!Materials.Contains(s.Material)||s.Polygon.Length<3)||
            Sources.Any(s=>s.Points.Length<1||s.Range<=0))throw new InvalidDataException("Invalid soundscape "+map);
    }
    internal string MaterialAt(Vector2 foot)
    {
        for(int i=Surfaces.Count-1;i>=0;i--)
            if(Geometry2D.IsPointInPolygon(foot,Surfaces[i].Polygon))return Surfaces[i].Material;
        return Default;
    }
    internal static Vector2 Nearest(Vector2 foot,Vector2[] points)
    {
        var nearest=points[0];float best=nearest.DistanceSquaredTo(foot);
        for(int i=1;i<points.Length;i++)
        {
            var a=points[i-1];var v=points[i]-a;
            var p=v.LengthSquared()<.0001f?a:a+v*Mathf.Clamp((foot-a).Dot(v)/v.LengthSquared(),0,1);
            float dist=p.DistanceSquaredTo(foot);if(dist<best){nearest=p;best=dist;}
        }
        return nearest;
    }
}

/// <summary>One step per travelled ground distance, with no footfalls from
/// camera pans, stationary attempts, teleports, dialogue or menu movement.</summary>
internal sealed class FootfallClock(float stride)
{
    Vector2 previous;
    bool started;
    float distance,idle;
    internal Vector2? Advance(Vector2 foot,float elapsed)
    {
        if(!started){started=true;previous=foot;distance=stride*.40f;return null;}
        var from=previous;previous=foot;
        float moved=from.DistanceTo(foot);
        if(moved>Math.Max(48,stride*1.35f)){distance=stride*.40f;idle=0;return null;}
        if(moved<.025f)
        {
            idle+=elapsed;
            if(idle>.20f)distance=stride*.40f;
            return null;
        }
        idle=0;
        var prior=distance;distance+=moved;
        if(distance<stride)return null;
        var landing=from.Lerp(foot,Mathf.Clamp((stride-prior)/moved,0,1));
        distance%=stride;return landing;
    }
}

/// <summary>Scene-owned, reusable audio presentation. Its listener lives in
/// semantic map coordinates, independent of the painted camera/parallax.</summary>
internal partial class ExplorationSoundscape : Node2D
{
    const string NodeName="ExplorationSoundscape", Root="res://assets/audio/";
    const string FoleyBus="Foley", CaveBus="FoleyGrotte", AmbienceBus="Ambiance";
    internal static readonly string[] Cues=["pickup","rune","veil","lantern","foliage","rock","rumble","splash","door","growl","impact","flame"];
    Func<Vector2> footprint=null!;
    SoundscapeDefinition definition=null!;
    FootfallClock clock=null!;
    AudioListener2D listener=null!;
    AudioStreamPlayer? bed;
    readonly List<(AudioStreamPlayer2D Player,SoundscapeDefinition.Emitter Spec)> emitters=[];
    readonly Dictionary<string,int> lastStep=[];
    readonly Dictionary<string,AudioStreamWav> samples=[];
    readonly List<AudioStreamPlayer> oneShots=[];
    readonly List<AudioStreamPlayer2D> localShots=[];
    int steps;
    float fade;
    bool enabled;
    internal static bool TestMode=>OS.GetCmdlineUserArgs().Any(a=>a.EndsWith("-smoke")||a=="--map-audit");
    internal static void Attach(Node scene,string map,Func<Vector2> foot)
    {
        if(TestMode||OS.GetCmdlineUserArgs().Contains("--mute-sfx"))return;
        scene.AddChild(new ExplorationSoundscape{Name=NodeName,footprint=foot,definition=new(map)});
    }
    static void EnsureBus(string name,float volume,bool cave=false)
    {
        if(AudioServer.GetBusIndex(name)>=0)return;
        AudioServer.AddBus();int i=AudioServer.BusCount-1;AudioServer.SetBusName(i,name);
        AudioServer.SetBusVolumeDb(i,volume);
        if(cave)AudioServer.AddBusEffect(i,new AudioEffectReverb{RoomSize=.57f,Damping=.66f,Wet=.15f,Dry=.85f});
    }
    static void Buses()
    {
        EnsureBus(FoleyBus,-1);EnsureBus(CaveBus,-1,true);EnsureBus(AmbienceBus,-1);
    }
    AudioStreamWav Sample(string name)
    {
        if(samples.TryGetValue(name,out var stream))return stream;
        return samples[name]=GD.Load<AudioStreamWav>(Root+name+".wav")??throw new InvalidDataException(name);
    }
    static AudioStreamWav Loop(string key)
    {
        var source=GD.Load<AudioStreamWav>(Root+"ambience/"+key+".wav")??throw new InvalidDataException(key);
        var stream=(AudioStreamWav)source.Duplicate();
        stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;stream.LoopBegin=0;
        stream.LoopEnd=(int)Math.Round(stream.GetLength()*stream.MixRate);
        return stream;
    }
    public override void _Ready()
    {
        Buses();clock=new(definition.Stride);enabled=true;
        listener=new AudioListener2D{Name="Auditeur"};AddChild(listener);listener.MakeCurrent();
        bed=new AudioStreamPlayer{Stream=Loop(definition.Bed),VolumeDb=-60,Bus=AmbienceBus};
        AddChild(bed);bed.Play();
        foreach(var source in definition.Sources)
        {
            var stream=Loop(source.Sound);
            var player=new AudioStreamPlayer2D{Stream=stream,VolumeDb=-60,Bus=AmbienceBus,
                Position=source.Points[0],MaxDistance=source.Range,Attenuation=1.35f,PanningStrength=.60f};
            AddChild(player);player.Play((float)(emitters.Count*3.1f%stream.GetLength()));emitters.Add((player,source));
        }
    }
    public override void _Process(double delta)
    {
        if(!enabled)return;
        float dt=(float)Math.Min(delta,.10);var foot=footprint();
        listener.Position=foot;
        fade=Mathf.Min(1,fade+dt/1.1f);
        float attenuation=Mathf.LinearToDb(Mathf.Max(.001f,fade));
        if(bed!=null)bed.VolumeDb=definition.BedDb+attenuation;
        foreach(var source in emitters)
        {
            source.Player.Position=SoundscapeDefinition.Nearest(foot,source.Spec.Points);
            source.Player.VolumeDb=source.Spec.Db+attenuation;
        }
        if(clock.Advance(foot,dt) is {} at)
        {
            string material=definition.MaterialAt(at);
            int last=lastStep.GetValueOrDefault(material);
            int variation=(last+Random.Shared.Next(1,4)-1)%4+1;
            lastStep[material]=variation;
            PlayLocal("steps/"+material+"-"+variation,at,-6,Random.Shared.NextSingle()*.12f+.94f,430);
            if(++steps%6==0)PlayLocal("cues/lantern",foot,-21,1,220);
        }
        foreach(var shot in oneShots.Where(p=>!p.Playing).ToArray()){oneShots.Remove(shot);shot.QueueFree();}
        foreach(var shot in localShots.Where(p=>!p.Playing).ToArray()){localShots.Remove(shot);shot.QueueFree();}
    }
    void PlayLocal(string sample,Vector2 at,float db,float pitch,float range)
    {
        if(localShots.Count>=12)return;
        var player=new AudioStreamPlayer2D{Stream=Sample(sample),Position=at,VolumeDb=db,
            PitchScale=pitch,MaxDistance=range,PanningStrength=.65f,Bus=definition.Inside?CaveBus:FoleyBus};
        AddChild(player);localShots.Add(player);player.Play();
    }
    internal void PlayCue(string key,Vector2? at,float db)
    {
        if(!enabled||!Cues.Contains(key))return;
        if(at is {} point){PlayLocal("cues/"+key,point,db+5,1,650);return;}
        if(oneShots.Count>=6)return;
        var player=new AudioStreamPlayer{Stream=Sample("cues/"+key),VolumeDb=db+5,Bus=definition.Inside?CaveBus:FoleyBus};
        AddChild(player);oneShots.Add(player);player.Play();
    }
    internal static void Cue(Node caller,string key,Vector2? at=null,float db=-14)
    {
        // Find the owning scene even for a palette nested under a CanvasLayer.
        for(Node? n=caller;n!=null;n=n.GetParent())
            if(n.GetNodeOrNull<ExplorationSoundscape>(NodeName) is {} audio)
            {audio.PlayCue(key,at,db);return;}
    }
    public override void _ExitTree()=>StopAll();
    void StopAll()
    {
        enabled=false;
        if(bed!=null){bed.Stop();bed.Stream=null;bed=null;}
        foreach(var s in emitters){s.Player.Stop();s.Player.Stream=null;}
        foreach(var p in localShots){p.Stop();p.Stream=null;}
        foreach(var p in oneShots){p.Stop();p.Stream=null;}
        emitters.Clear();localShots.Clear();oneShots.Clear();samples.Clear();
    }
    // Actual Godot playback on the same AudioStreamPlayer nodes used in
    // normal scenes; stop and let the mixer release its playback on scene exit.
    internal static async Task VerifyRuntime(Node host)
    {
        Vector2 foot=new(383,475);
        var audio=new ExplorationSoundscape{Name=NodeName,footprint=()=>foot,definition=new("grotte")};
        host.AddChild(audio);audio.SetProcess(false);
        audio._Process(.016);
        for(int i=1;i<=14;i++){foot=new(383,475+i*5);audio._Process(.04);}
        if(audio.steps<1||!audio.lastStep.ContainsKey("stone")||audio.listener.Position!=foot||
            audio.emitters.Count!=2||audio.bed?.Playing!=true||!audio.emitters.All(e=>e.Player.Playing))
            throw new Exception("Le mixeur doit suivre l'appui et ouvrir les sources réelles.");
        int steps=audio.steps;
        for(int i=0;i<20;i++)audio._Process(.04);
        if(audio.steps!=steps)throw new Exception("Pas entendu à l'arrêt.");
        Cue(host,"pickup");
        if(audio.oneShots.Count!=1||!audio.oneShots[0].Playing||AudioServer.GetBusEffectCount(AudioServer.GetBusIndex(CaveBus))!=1)
            throw new Exception("Lecture de l'effet ou réverbération du temple absente.");
        // Stop while the fixture is still attached, then wait for the real
        // audio thread (not the simulated scene clock) to retire playback.
        audio.StopAll();
        await Task.Delay(300);
        host.RemoveChild(audio);audio.QueueFree();
        await Task.Delay(300);
        await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
        if(host.GetNodeOrNull<ExplorationSoundscape>(NodeName)!=null)
            throw new Exception("Une source sonore a survécu à sa scène.");
        GD.Print("EXPLORATION_SOUND_RUNTIME_OK : lecture, appui, position, buses, arrêt et libération.");
    }
    internal static void Verify()
    {
        foreach(var key in new[]{"forest","cave","wind","water","fire","magic"})
        {
            var stream=Loop(key);if(stream.GetLength()<20||stream.LoopMode!=AudioStreamWav.LoopModeEnum.Forward||
                stream.LoopEnd<20*stream.MixRate)throw new Exception("Boucle sonore invalide : "+key);
        }
        foreach(var map in SoundscapeDefinition.Maps)
        {
            var d=new SoundscapeDefinition(map);
            if(d.MaterialAt(new(-100,-100))!=d.Default||Loop(d.Bed).GetLength()<20)
                throw new Exception("Carte sonore invalide : "+map);
            foreach(var e in d.Sources)if(Loop(e.Sound).GetLength()<20)throw new Exception("Ambiance locale invalide.");
        }
        var camp=new SoundscapeDefinition("camp");var clearing=new SoundscapeDefinition("clairiere");
        if(camp.MaterialAt(new(704,704))!="earth"||camp.MaterialAt(new(1360,278))!="stone"||
            clearing.MaterialAt(new(970,720))!="grass"||clearing.MaterialAt(new(850,500))!="earth")
            throw new Exception("Matériau de sol inattendu.");
        var grotto=new SoundscapeDefinition("grotte");var fern=new SoundscapeDefinition("faille");
        if(grotto.MaterialAt(new(383,511))!="stone"||grotto.MaterialAt(new(500,600))!="wet-stone"||
            fern.MaterialAt(new(713,421))!="stone")throw new Exception("Appui des ponts/pierres mal classé.");
        if(SoundscapeDefinition.Nearest(new(50,50),[new(0,0),new(100,0)])!=new Vector2(50,0))
            throw new Exception("Source linéaire incorrecte.");
        var clock=new FootfallClock(40);int count=0;
        clock.Advance(Vector2.Zero,.016f);
        for(int i=1;i<=200;i++)if(clock.Advance(new(i,0),.016f)!=null)count++;
        if(count!=5||clock.Advance(new(1000,1000),.016f)!=null||clock.Advance(new(1000,1000),.1f)!=null)
            throw new Exception("Cadence ou saut de position incorrect.");
        foreach(var k in SoundscapeDefinition.Materials)
            for(int i=1;i<=4;i++)if(GD.Load<AudioStreamWav>($"{Root}steps/{k}-{i}.wav").GetLength()<.2f)throw new Exception("Pas introuvable.");
        foreach(var k in Cues)if(GD.Load<AudioStreamWav>(Root+"cues/"+k+".wav").GetLength()<.20f)throw new Exception("Bruit introuvable.");
        GD.Print("EXPLORATION_SOUND_BANK_OK : 10 cartes, 6 matières, 24 variations, 6 ambiances, 12 effets, cadence et appuis des traversées.");
    }
}
