using Godot;
using System.Text.Json;

internal static class NoOoluthEcology
{
    internal enum Detail { Offscreen, Collective, Near }
    internal sealed record Species(string Id,string Name,string[] Biomes,NoOoluthWeather.Climate[] Climates,
        int GroupMin,int GroupMax,string Motion,string[] Traits,float ReactRadius,string? Render);
    internal sealed record Habitat(string Id,Species Species,string Sector,Vector2 Center,Vector2 Radius,int Count,float Period,float BodyWidth,
        NoOoluthWeather.Climate[] Climates,Vector2[] Waypoints,Vector2? Refuge,string Height);
    internal sealed record Frame(string Id,Rect2 Rect,Vector2 Pivot);
    internal sealed record Clip(Frame[] Frames,float Fps);
    internal sealed record Atlas(string Id,string Texture,bool FacesLeft,float ReferenceWidth,IReadOnlyDictionary<string,Clip> Clips);
    internal sealed class Catalog
    {
        internal readonly IReadOnlyDictionary<string,Species> Species;
        internal readonly Habitat[] Habitats;
        internal readonly IReadOnlyDictionary<string,Atlas> Atlases;
        Catalog(Dictionary<string,Species> species,Habitat[] habitats,Dictionary<string,Atlas> atlases){Species=species;Habitats=habitats;Atlases=atlases;}
        static string Str(JsonElement e,string key)=>e.GetProperty(key).GetString()??throw new InvalidDataException(key);
        static string[] Strings(JsonElement e,string key)=>e.GetProperty(key).EnumerateArray().Select(v=>v.GetString()??throw new InvalidDataException(key)).ToArray();
        static Vector2 Pos(JsonElement p)=>new(p[0].GetSingle(),p[1].GetSingle());
        static Vector2 Point(JsonElement e,string key)=>Pos(e.GetProperty(key));
        static NoOoluthWeather.Climate Climate(string key)=>key switch
        {
            "calm"=>NoOoluthWeather.Climate.Calm,"frost"=>NoOoluthWeather.Climate.Frost,"dry"=>NoOoluthWeather.Climate.Drought,
            "storm"=>NoOoluthWeather.Climate.Storm,"dark"=>NoOoluthWeather.Climate.Darkness,"transition"=>NoOoluthWeather.Climate.Transition,
            _=>throw new InvalidDataException("Climat d'habitat : "+key)
        };
        internal static Catalog Load()
        {
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/noooluth-ecology/catalog.json"));
            var root=doc.RootElement;
            if(root.GetProperty("version").GetInt32()!=1)throw new InvalidDataException("Version du catalogue écologique.");
            Dictionary<string,Species> species=[];
            foreach(var e in root.GetProperty("species").EnumerateArray())
            {
                var min=e.GetProperty("groupMin").GetInt32();var max=e.GetProperty("groupMax").GetInt32();
                var motion=Str(e,"motion");var render=e.GetProperty("render").GetString();
                if(min<1||max<min||max>40||motion is not ("aquatic" or "aerial" or "terrestrial")||
                    render is not (null or "moth" or "newt" or "atlas"))throw new InvalidDataException("Espèce invalide.");
                var s=new Species(Str(e,"id"),Str(e,"name"),Strings(e,"biomes"),Strings(e,"climates").Select(Climate).ToArray(),
                    min,max,motion,Strings(e,"traits"),e.GetProperty("reactRadius").GetSingle(),render);
                species.Add(s.Id,s);
            }
            Dictionary<string,Atlas> atlases=[];
            using var art=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/noooluth-ecology/sprite-atlases.json"));
            foreach(var e in art.RootElement.GetProperty("species").EnumerateArray())
            {
                var id=Str(e,"id");var texture=Str(e,"texture");
                var frames=e.GetProperty("frames").EnumerateArray().Select(f=>
                {
                    var r=f.GetProperty("rect");var rect=new Rect2(r[0].GetSingle(),r[1].GetSingle(),r[2].GetSingle(),r[3].GetSingle());
                    if(rect.Size.X<=0||rect.Size.Y<=0)throw new InvalidDataException("Cellule faune vide : "+id);
                    return new Frame(Str(f,"id"),rect,Point(f,"pivot"));
                }).ToDictionary(f=>f.Id);
                Dictionary<string,Clip> clips=[];
                foreach(var c in e.GetProperty("clips").EnumerateObject())
                    clips.Add(c.Name,new(Strings(c.Value,"frames").Select(n=>frames[n]).ToArray(),c.Value.GetProperty("fps").GetSingle()));
                if(!species.ContainsKey(id)||!ResourceLoader.Exists(texture)||!clips.ContainsKey("travel")||clips.Values.Any(c=>c.Frames.Length==0||c.Fps<=0))
                    throw new InvalidDataException("Atlas écologique invalide : "+id);
                atlases.Add(id,new(id,texture,Str(e,"facing")=="left",e.GetProperty("referenceWidth").GetSingle(),clips));
            }
            List<Habitat> habitats=[];HashSet<string> ids=[];
            foreach(var e in root.GetProperty("habitats").EnumerateArray())
            {
                var s=species[Str(e,"species")];var count=e.GetProperty("count").GetInt32();
                var climates=e.TryGetProperty("climates",out var c)?c.EnumerateArray().Select(v=>Climate(v.GetString()!)).ToArray():s.Climates;
                var waypoints=e.TryGetProperty("waypoints",out var w)?w.EnumerateArray().Select(Pos).ToArray():[];
                Vector2? refuge=e.TryGetProperty("refuge",out var r)&&r.ValueKind==JsonValueKind.Array?Pos(r):null;
                var h=new Habitat(Str(e,"id"),s,Str(e,"sector"),Point(e,"center"),Point(e,"radius"),count,e.GetProperty("period").GetSingle(),e.GetProperty("bodyWidth").GetSingle(),
                    climates,waypoints,refuge,e.TryGetProperty("height",out var level)?level.GetString()??"ground":"ground");
                if(!ids.Add(h.Id)||s.Render==null||s.Render=="atlas"&&!atlases.ContainsKey(s.Id)||count<s.GroupMin||count>s.GroupMax||h.Period<=0||h.BodyWidth<=0||
                    h.Radius.X<=0||h.Radius.Y<=0||climates.Length==0||climates.Any(x=>!s.Climates.Contains(x))||h.Height is not ("ground" or "upper"))
                    throw new InvalidDataException("Habitat invalide : "+h.Id);
                habitats.Add(h);
            }
            return new(species,habitats.ToArray(),atlases);
        }
    }

    internal readonly record struct Sample(Vector2 Position,Vector2 Direction,float Width,float Alpha,int Frame,float Phase,string Action,float AnimationTime,NoOoluthStride? Stride=null,float Dust=0);
    // Logical group clock outlives streamed chunks and weather rebuilds.
    // Neighbouring groups need no per-member physics outside the camera.
    internal sealed class Simulation(Catalog catalog)
    {
        internal Catalog Catalog=>catalog;
        internal bool QuietAtTuff;
        internal float GroveReveal;
        internal float GroveFlight;
        internal double LastGroveRush=double.NegativeInfinity;
        double time;
        internal float Seconds=>(float)(time%100000);
        readonly Dictionary<string,NoOoluthHerd> herds=[];
        NoOoluthWeather.Climate? announced;
        float anticipation;
        readonly Dictionary<string,float> presence=catalog.Habitats.ToDictionary(h=>h.Id,_=>0f);
        internal void Announce(NoOoluthWeather.Climate next){if(announced!=next){announced=next;anticipation=0;}}
        internal void FinishAnnouncement(){announced=null;anticipation=0;}
        internal float Presence(Habitat h)=>presence[h.Id];
        internal void Advance(float dt,NoOoluthWeather.Climate climate)=>Advance(dt,_=>climate);
        internal void Advance(float dt,Func<Habitat,NoOoluthWeather.Climate> climateAt)
        {
            dt=Mathf.Max(0,dt);time+=dt;
            if(announced.HasValue)anticipation=Mathf.MoveToward(anticipation,1,dt/4);
            foreach(var h in catalog.Habitats)
                presence[h.Id]=Mathf.MoveToward(presence[h.Id],h.Climates.Contains(climateAt(h))&&(!announced.HasValue||h.Climates.Contains(announced.Value))?1:0,dt/2.5f);
        }
        internal Detail Level(Habitat h,Vector2 origin,Vector2 viewer)
        {
            float d=Mathf.Max(0,viewer.DistanceTo(origin+h.Center)-h.Radius.Length()*.45f);
            return d<850?Detail.Near:d<1650?Detail.Collective:Detail.Offscreen;
        }
        static float Seed(string id)
        {
            uint n=2166136261;foreach(char c in id){n^=c;n*=16777619;}
            return (n%1000)/1000f;
        }
        static Vector2 Track(Habitat h,float u,out Vector2 direction)
        {
            u=Mathf.PosMod(u,1);
            if(h.Waypoints.Length<2)
            {
                float a=u*Mathf.Tau;direction=new(-Mathf.Sin(a)*h.Radius.X,Mathf.Cos(a)*h.Radius.Y);
                return h.Center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*h.Radius*.78f;
            }
            float index=u*h.Waypoints.Length;int i=Mathf.FloorToInt(index)%h.Waypoints.Length;
            Vector2 a0=h.Waypoints[i],b=h.Waypoints[(i+1)%h.Waypoints.Length];
            float blend=index-i;
            direction=b-a0;
            if(h.Species.Motion=="terrestrial"||h.Waypoints.Length<4)return a0.Lerp(b,blend);
            var prior=h.Waypoints[(i+h.Waypoints.Length-1)%h.Waypoints.Length];
            var next=h.Waypoints[(i+2)%h.Waypoints.Length];
            var p=a0.CubicInterpolate(b,prior,next,blend);
            direction=a0.CubicInterpolate(b,prior,next,blend+.012f)-p;
            return p;
        }
        internal Sample Sample(Habitat h,int member,Vector2 relativeViewer,bool near,bool reduced=false,Func<Vector2,bool>? support=null)
        {
            if(h.Species.Id is "oreanes" or "veloceres" && h.Waypoints.Length>1)
            {
                if(!herds.TryGetValue(h.Id,out var herd))
                    herds[h.Id]=herd=new(h,Seed(h.Id=="oreanes-refuge"?"oreanes-banks":h.Id));
                herd.Update(time,relativeViewer,near,reduced,announced.HasValue?anticipation:0,support??(_=>true));
                var pose=herd.Pose(member,presence[h.Id],reduced);
                if(h.Id=="veloceres-bosquet"&&pose.Action=="flight"&&time-LastGroveRush>5)LastGroveRush=time;
                return pose;
            }
            float t=reduced?0:Seconds;
            bool land=h.Species.Motion=="terrestrial";
            bool ramure=h.Id=="ramures-rouges-bosquet";
            // Camouflaged animals keep their feet on the authored circuit.
            // A close approach pushes the troupe along it instead of across obstacles.
            float movement=ramure?GroveFlight*.14f:0;
            float leader=t/h.Period+Seed(h.Id)+movement;
            float u=leader+member/(float)h.Count;
            float rhythm=Mathf.PosMod(u,1);
            float walk=h.Species.Id switch{"cuirasses-tuf"=>.48f,"longues-aigrettes"=>.65f,_=>.84f};
            if(land)u=Mathf.Floor(u)+Mathf.Min(1,rhythm/walk);
            var p=Track(h,u,out var v);var basePoint=p;
            if(!reduced&&h.Species.Render=="moth")
            {
                float beat=t*(1.71f+.07f*member)+member*2.7f;
                p+=new Vector2(17*Mathf.Sin(beat)+6*Mathf.Cos(beat*2.2f),11*Mathf.Cos(beat*.83f));
            }
            float startled=0;
            if(near&&!reduced&&!(QuietAtTuff&&h.Id=="cuirasses-tuf-pied"))
            {
                float d=relativeViewer.DistanceTo(p);
                startled=1-Mathf.SmoothStep(h.Species.ReactRadius*.2f,h.Species.ReactRadius,d);
                var push=(p-relativeViewer).Normalized()*startled*(land?24:18);
                Vector2 local=p-h.Center+push;
                float norm=(local/h.Radius).Length();
                if(norm>.98f)local*=.98f/norm;
                p=h.Center+local;if(land)v+=push;
                if(h.Refuge is {} refuge&&announced is NoOoluthWeather.Climate.Storm or NoOoluthWeather.Climate.Frost or NoOoluthWeather.Climate.Drought)
                    p=p.Lerp(refuge,anticipation*.65f);
            }
            if(h.Id=="noctaires-rouges"&&!reduced)
                p+=new Vector2(-60,-32)*GroveReveal;
            if(support!=null&&!support(p))p=basePoint;
            bool rest=land&&rhythm>=walk;
            string action=reduced?"idle":rest?"special":"travel";
            if(h.Species.Id=="longues-aigrettes"&&rhythm>.65f)action=rhythm>.92f?"special":"idle";
            if(h.Species.Id=="noctaires"&&startled>.4f)action="special";
            float width=h.BodyWidth*(member%3==0?.74f:1f);

            float a=u*Mathf.Tau;
            int frame=0;
            float dust=h.Id=="fouisseurs-craie-fossiles"&&!reduced?Mathf.Clamp((rhythm-.93f)/.07f,0,1):0;
            return new(p,v.Normalized(),width,presence[h.Id],frame,a,action,t+member*.37f,Dust:dust);
        }
    }
}

// Real runtime rendering. Cull on authored world bounds, use one shared
// species atlas, and limit complete visible populations to a finite budget.
internal sealed class NoOoluthEcologyView(Node2D parent,NoOoluthEcology.Simulation simulation,bool reduced,Texture2D brush)
{
    internal const string AtlasPath="res://assets/noooluth-bassin/faune.webp";
    const int Budget=48;
    readonly Dictionary<(string,int),Line2D> wakes=[];
    readonly Dictionary<(string,int),Sprite2D> dust=[];
    // The frozen plate has no open water. Only this authored circuit lies under ice.
    internal static bool UnderIce(NoOoluthEcology.Habitat h,string climate)
        =>h.Id=="nacrelles-vasque"&&climate=="frost";
    readonly Dictionary<(string,int),NoOoluthFlutter> small=[];
    readonly Dictionary<(string,int),(Sprite2D Sprite,AtlasTexture Cell,Sprite2D Glow)> nodes=[];
    readonly Dictionary<string,Texture2D> sheets=[];
    readonly CanvasItemMaterial glowMaterial=new(){LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
    readonly CanvasItemMaterial shadowMaterial=new(){LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
    // A broad flank may cross the player for seconds. Reveal only the small
    // area over the walker, keeping the rest of the animal solid.
    readonly ShaderMaterial foreground=new(){Shader=new(){Code="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform vec3 walker;
        varying vec2 offset_from_chest;
        void vertex(){
            vec2 at=(MODEL_MATRIX*vec4(VERTEX,0.,1.)).xy;
            offset_from_chest=(at-walker.xy)/max(walker.z,.01)+vec2(0.,38.);
        }
        void fragment(){
            float d=length(offset_from_chest/vec2(38.,55.));
            COLOR.a*=mix(.18,1.,smoothstep(.53,1.48,d));
        }
        """}};
    internal int Count=>nodes.Count;
    internal int CountFor(string habitat)=>nodes.Keys.Count(k=>k.Item1==habitat);
    internal int VisibleCount=>nodes.Values.Count(v=>v.Sprite.Visible);
    internal void Update(NoOoluthTerrain terrain,NoOoluthWeather.Climate climate,Rect2 visible,Vector2 viewer,float dt,bool ambient,Func<Vector2,Color>? lighting=null)
    {
        // A modal pauses the simulation, not the visible ecosystem. Keep nodes
        // and their last cels intact until exploration resumes.
        if(!ambient)return;
        var owners=terrain.PlayableById;
        var foot=parent.ToGlobal(viewer);
        foreground.SetShaderParameter("walker",new Vector3(foot.X,foot.Y,parent.GlobalScale.Y));
        simulation.Advance(dt,h=>NoOoluthWeather.FromKey(owners.GetValueOrDefault(h.Sector)?.ClimateKey??"calm"));
        HashSet<(string,int)> keep=[];HashSet<string> usedTextures=[];
        var ordered=simulation.Catalog.Habitats.Where(h=>owners.ContainsKey(h.Sector))
            .OrderBy(h=>viewer.DistanceSquaredTo(owners[h.Sector].Origin+h.Center));
        foreach(var h in ordered)
        {
            var s=owners[h.Sector];
            if(!h.Species.Biomes.Contains(s.RegionId)||simulation.Presence(h)<=0)continue;
            var detail=simulation.Level(h,s.Origin,viewer);
            if(detail==NoOoluthEcology.Detail.Offscreen||!visible.Grow(400).Intersects(new Rect2(s.Origin+h.Center-h.Radius,h.Radius*2)))continue;
            bool near=detail==NoOoluthEcology.Detail.Near;
            bool swim=h.Species.Motion=="aquatic",land=h.Species.Motion=="terrestrial";
            bool ice=UnderIce(h,s.ClimateKey);
            bool Support(Vector2 local)=>ice?((local-h.Center)/h.Radius).LengthSquared()<=1:swim?s.ContainsWater(s.Origin+local):!land||terrain.Can(s.Origin+local,h.Height);
            var members=Enumerable.Range(0,h.Count).Select(i=>(i,a:simulation.Sample(h,i,viewer-s.Origin,near,reduced,Support)))
                .OrderBy(p=>viewer.DistanceSquaredTo(s.Origin+p.a.Position));
            foreach(var (i,a) in members)
            {
                if(keep.Count>=Budget)break;
                if(a.Alpha<=0||!Support(a.Position))continue;
                Vector2 at=s.Origin+a.Position;
                float lift=!land&&!swim?(h.Species.Id=="ecorchebrumes"?220:65):0;
                var silhouette=new Rect2(at-new Vector2(a.Width*.75f,a.Width*.9f+lift),new Vector2(a.Width*1.5f,a.Width*1.1f+lift));
                if(!visible.Grow(100).Intersects(silhouette))continue;
                var key=(h.Id,i);keep.Add(key);
                var atlas=simulation.Catalog.Atlases.GetValueOrDefault(h.Species.Id);
                var texturePath=atlas?.Texture??AtlasPath;
                Texture2D Sheet(string path)
                {
                    usedTextures.Add(path);
                    if(!sheets.TryGetValue(path,out var value))
                        sheets[path]=value=GD.Load<Texture2D>(path)??throw new InvalidDataException("Atlas de faune absent "+path);
                    return value;
                }
                var sheet=Sheet(texturePath);
                if(!nodes.TryGetValue(key,out var node))
                {
                    var cell=new AtlasTexture{Atlas=sheet,FilterClip=true};
                    var sprite=new Sprite2D{Name=$"Habitat_{h.Id}_{i}",Texture=cell,Centered=false,
                        ZAsRelative=false,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
                    parent.AddChild(sprite);
                    var glow=new Sprite2D{Name=$"Reflet_{h.Id}_{i}",Texture=brush,ZAsRelative=false,
                        Material=h.Species.Render is "moth" or "newt"||h.Species.Id=="meduses-aeriennes"?glowMaterial:shadowMaterial};
                    parent.AddChild(glow);node=(sprite,cell,glow);nodes.Add(key,node);
                }
                float t=reduced?0:simulation.Seconds;
                if(h.Species.Id=="oreanes"&&atlas!=null)
                {
                    NoOoluthOreane.Pose(a,atlas,node.Cell,node.Sprite,sheet,Sheet(NoOoluthOreane.Views),reduced);
                    node.Sprite.Position=at;
                }
                else if(h.Species.Id=="veloceres"&&a.Frame is not (0 or 4))
                {
                    NoOoluthVelocere.Pose(a,node.Cell,node.Sprite,Sheet(NoOoluthVelocere.Views),t,reduced);
                    node.Sprite.Position=at;
                }
                else if(atlas!=null)
                {
                    if(node.Cell.Atlas!=sheet)node.Cell.Atlas=sheet;
                    float flyLift=0;
                    bool watch=h.Id=="aigrettes-guet"&&NativeProfile.NoOoluth.CityLabBriefed&&
                        !NativeProfile.NoOoluth.HunterGone&&viewer.DistanceTo(s.Origin+h.Center)<600;
                    string action=watch&&a.Action=="special"?"idle":a.Action;
                    var sequence=atlas.Clips.GetValueOrDefault(action)??atlas.Clips["travel"];
                    bool herd=h.Species.Id=="veloceres";
                    float cadence=herd&&action is "travel" or "flight"?sequence.Frames.Length:sequence.Fps;
                    int index=reduced?0:Mathf.PosMod(Mathf.FloorToInt(a.AnimationTime*cadence),sequence.Frames.Length);
                    var draw=sequence.Frames[index];node.Cell.Region=draw.Rect;
                    bool flip=Mathf.Abs(a.Direction.X)<.075f?node.Sprite.FlipH:atlas.FacesLeft?a.Direction.X>0:a.Direction.X<0;
                    node.Sprite.FlipH=flip;node.Sprite.Offset=new Vector2(-(flip?draw.Rect.Size.X-draw.Pivot.X:draw.Pivot.X),-draw.Pivot.Y);
                    node.Sprite.Scale=Vector2.One*(a.Width/atlas.ReferenceWidth);
                    if(!land&&!swim)flyLift=(h.Species.Id=="ecorchebrumes"?220:65)+(reduced?0:16*Mathf.Sin(a.Phase*2));
                    node.Sprite.Position=at-new Vector2(0,flyLift);
                    node.Sprite.Rotation=land||reduced?0:Mathf.Clamp(a.Direction.Y,-1,1)*(flip?-.24f:.24f);
                    if(!land&&!reduced)node.Sprite.Position+=Vector2.Up*(a.Width*.032f*Mathf.Sin(t*2.8f+i*2.35f));
                }
                else
                {
                    if(!small.TryGetValue(key,out var rig))
                    {
                        node.Sprite.Texture=null;
                        small[key]=rig=new();
                        node.Sprite.AddChild(rig);rig.Setup(sheet,swim);
                    }
                    float beat=t*(swim?6.7f+i*.21f:10.3f+i*.42f)+i*2.17f;
                    rig.Animate(a.Width,beat,reduced);
                    float hover=reduced?0:8*Mathf.Sin(t*2.39f+i*1.7f)+1.4f*Mathf.Sin(beat);
                    node.Sprite.Position=at-Vector2.Down*(swim?0:34+hover);
                    node.Sprite.Rotation=swim?a.Direction.Angle():.13f*a.Direction.X;
                }
                node.Sprite.ZIndex=swim?-3500:NoOoluthScenery.ActorDepth(new(at,h.Height))+1;
                Color tint=lighting?.Invoke(at)??Colors.White;
                if(h.Species.Render is "moth" or "newt"||h.Species.Id=="meduses-aeriennes")
                    tint=swim?new Color(.80f,1,1):new Color(1,.91f,.74f);
                var cover=land&&at.Y>=viewer.Y-6&&at.Y-viewer.Y<a.Width+100&&Mathf.Abs(viewer.X-at.X)<a.Width+64;
                node.Sprite.Material=cover?foreground:null;
                if(h.Id=="ramures-rouges-bosquet")
                {
                    float mask=(1-simulation.GroveReveal)*.68f;
                    tint=tint.Lerp(new Color(.35f,.23f,.23f),mask);
                }
                if(h.Id=="cuirasses-tuf-pied"&&s.ClimateKey=="dry"&&a.Action!="travel")
                {
                    // The resting animal is half buried. Keep the uncut frame's pivot.
                    var rect=node.Cell.Region;
                    float breath=reduced?0:.036f*Mathf.Sin(2*t+i);
                    node.Cell.Region=new Rect2(rect.Position,rect.Size*new Vector2(1,.63f+breath));
                    tint=tint.Lerp(new Color("957858"),simulation.QuietAtTuff?.18f:.52f);
                }
                if(ice)tint=tint.Lerp(new Color("91c6db"),.5f);
                tint.A=a.Alpha*(ice?.34f:swim?.84f:1);
                node.Sprite.Modulate=tint;
                node.Sprite.Visible=true;
                if(h.Id=="leviathins-basin"&&!reduced)
                {
                    if(!wakes.TryGetValue(key,out var wake))
                    {
                        wakes[key]=wake=new Line2D{Width=2,Antialiased=true,ZIndex=-3499,
                            Points=[new(-.78f,-.21f),new(-.38f,-.14f),new(0,0),new(-.38f,.14f),new(-.78f,.21f)]};
                        parent.AddChild(wake);
                    }
                    wake.Position=at;wake.Rotation=a.Direction.Angle();
                    wake.Scale=Vector2.One*a.Width;wake.Width=2.2f/a.Width;
                    wake.DefaultColor=new Color(.83f,.96f,.91f,a.Alpha*(.29f+.07f*Mathf.Sin(t*2+i)));
                    wake.Visible=wake.Points.All(p=>s.ContainsWater(wake.Transform*p));
                }
                if(h.Id=="fouisseurs-craie-fossiles")
                {
                    if(!dust.TryGetValue(key,out var puff))
                    {
                        dust[key]=puff=new Sprite2D{Texture=brush,ZAsRelative=false,Material=shadowMaterial};
                        parent.AddChild(puff);
                    }
                    // The last moment of the dig raises a short puff as the animal emerges.
                    float u=a.Dust;
                    puff.Visible=!reduced&&u>0;
                    puff.Position=at+new Vector2(16*u,3-22*u);
                    puff.Scale=new Vector2(96,59)*(.44f+.83f*u)/brush.GetSize();
                    puff.ZIndex=node.Sprite.ZIndex+1;
                    puff.Modulate=new Color(.97f,.88f,.72f,a.Alpha*.56f*Mathf.Sin(Mathf.Pi*u));
                }
                var luminous=h.Species.Render is "moth" or "newt"||h.Species.Id=="meduses-aeriennes";
                node.Glow.Position=luminous?node.Sprite.Position-(swim?a.Direction*a.Width*.17f:Vector2.Zero):at;
                float shadowWidth=h.Species.Id=="oreanes" ? (a.Frame is 2 or 6 ? .28f : a.Frame is 1 or 3 or 5 or 7 ? .48f : .62f) : land ? .62f : .78f;
                node.Glow.Scale=(luminous?(swim?new Vector2(a.Width*1.35f,a.Width*.52f):Vector2.One*a.Width*1.45f):
                    new Vector2(a.Width*shadowWidth,a.Width*(land?.17f:.22f)))/brush.GetSize();
                node.Glow.Rotation=swim||h.Id=="ecorchebrumes-massif"?a.Direction.Angle():0;
                node.Glow.ZIndex=swim?-3501:NoOoluthScenery.ActorDepth(new(at,h.Height))-2;
                node.Glow.Modulate=luminous?(swim?new Color(.14f,.83f,1,a.Alpha*.28f):new Color(1,.70f,.25f,a.Alpha*.22f)):
                    new Color(.015f,.022f,.027f,a.Alpha*(land?.56f:.20f));
            }
        }
        foreach(var key in nodes.Keys.Where(k=>!keep.Contains(k)).ToArray())
        {
            if(wakes.Remove(key,out var wake))wake.QueueFree();
            if(dust.Remove(key,out var puff))puff.QueueFree();
            var entry=nodes[key];parent.RemoveChild(entry.Sprite);entry.Sprite.QueueFree();parent.RemoveChild(entry.Glow);entry.Glow.QueueFree();nodes.Remove(key);small.Remove(key);
        }
        foreach(var path in sheets.Keys.Where(k=>!usedTextures.Contains(k)).ToArray())sheets.Remove(path);
    }
}
