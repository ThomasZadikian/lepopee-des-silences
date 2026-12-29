using Godot;
using static NoOoluthHotelConversations;

public partial class NoOoluth
{
    // One visitor, five places on the public paving. No plot state or map
    // marker: the route is only ambient staging; all paths use real terrain.
    readonly record struct NotesStop(Vector2 Near,Vector2 LookAt,bool Write);
    static readonly NotesStop[] NotesStops=[
        new(new(8920,8350),NoOoluthHotelLayout.CityDoor,true),
        new(new(9800,8370),new(9920,8140),false),
        new(new(9200,9330),new(9200,9740),true),
        new(new(9200,10010),new(9200,9740),true),
        new(new(8890,9520),NoOoluthLabLocation.DoorFoot,true),
        new(new(8460,8340),new(8380,8070),false)
    ];
    bool InPatrolCity(NoOoluthTerrain.Pose p)=>p.Height==NoOoluthTerrain.Ground&&
        NoOoluthCityGates.InCity(p.Foot)&&terrain.Region(p.Foot).RegionId=="city"&&!NoOoluthCityGates.Blocks(p.Foot);
    bool PatrolSpot(TownActor a,Vector2 p)=>InPatrolCity(new(p,NoOoluthTerrain.Ground))&&
        terrain.Can(p)&&!terrain.Ramp(p)&&p.DistanceTo(NoOoluthHotelLayout.CityDoor)>130&&
        p.DistanceTo(NoOoluthLabLocation.DoorFoot)>110&&
        NoOoluthCityGates.All.All(g=>p.DistanceTo(g.Approach)>155)&&
        NoOoluthTownShops.All.All(s=>p.DistanceTo(s.Foot)>130)&&
        townActors.All(b=>b==a||p.DistanceTo(b.Pose.Foot)>78)&&p.DistanceTo(Foot)>85&&
        new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down}.All(d=>terrain.Can(p+d*22));
    bool PatrolPathStaysInCity(NoOoluthTerrain.Pose from,NoOoluthTerrain.Pose[] path)
    {
        if(path.Length==0)return false;
        foreach(var next in path)
        {
            if(!InPatrolCity(next))return false;
            // Do not accept a compacted A* segment that cuts through an
            // exit or uses an elevated lane even when endpoints are in town.
            int samples=Math.Max(1,Mathf.CeilToInt(from.Foot.DistanceTo(next.Foot)/12));
            for(int i=1;i<=samples;i++)
            {
                var point=from.Foot.Lerp(next.Foot,i/(float)samples);
                if(!InPatrolCity(new(point,NoOoluthTerrain.Ground))||!terrain.Can(point))return false;
            }
            from=next;
        }
        return true;
    }
    NoOoluthTerrain.Pose[] NotesPath(TownActor actor,int index)
    {
        var anchor=NotesStops[index].Near;
        var candidates=new[]{anchor}.Concat(new[]{42f,84f,115f}.SelectMany(radius=>
            Enumerable.Range(0,12).Select(i=>anchor+Vector2.Right.Rotated(i*Mathf.Tau/12)*radius)));
        foreach(var p in candidates.Where(p=>p.DistanceTo(actor.Pose.Foot)>34&&PatrolSpot(actor,p)).Take(8))
        {
            var path=terrain.Path(actor.Pose,p);
            if(PatrolPathStaysInCity(actor.Pose,path))return path;
        }
        return [];
    }
    static int NoteFrame(float elapsed,float remaining,bool reduced)=>reduced?2:
        elapsed<.48f?0:remaining<.48f?3:1+(int)(elapsed/.48f)%2;
    void TickNotesPatrol(TownActor a,float dt)
    {
        if(a.NoteRemaining>0)
        {
            a.NoteRemaining=Math.Max(0,a.NoteRemaining-dt);
            a.NoteElapsed+=dt;return;
        }
        if(a.Wait>0){a.Wait-=dt;return;}
        UpdateTownFootprints(a);
        try
        {
            if(a.PatrolRoute.Count==0)
            {
                if(a.PatrolStop<0)
                    a.PatrolStop=Enumerable.Range(0,NotesStops.Length).OrderBy(i=>NotesStops[i].Near.DistanceSquaredTo(a.Pose.Foot)).First();
                // Try one stop at a time, never jump if a shop/customer/gate
                // temporarily blocks the route; a subsequent idle can retry.
                var route=NotesPath(a,a.PatrolStop);
                if(route.Length==0){a.PatrolStop=(a.PatrolStop+1)%NotesStops.Length;a.Wait=2.2f;return;}
                foreach(var q in route)a.PatrolRoute.Enqueue(q);
            }
            var goal=a.PatrolRoute.Peek();
            var step=a.Pose.Foot.MoveToward(goal.Foot,a.Speed*dt);
            bool clear=InPatrolCity(new(step,NoOoluthTerrain.Ground))&&
                townActors.All(b=>b==a||step.DistanceTo(b.Pose.Foot)>59)&&step.DistanceTo(Foot)>52;
            if(!clear||!terrain.Segment(a.Pose,step,out var next,3)||!InPatrolCity(next))
            {
                a.PatrolRoute.Clear();a.Wait=1.2f;return;
            }
            var motion=next.Foot-a.Pose.Foot;
            if(motion.LengthSquared()>.0001f)
            {a.Stride+=motion.Length();a.Facing=motion.Normalized();a.Pose=next;a.Moving=true;}
            if(a.Pose.Foot.DistanceTo(goal.Foot)>=1)return;
            a.PatrolRoute.Dequeue();
            if(a.PatrolRoute.Count>0)return;
            var stop=NotesStops[a.PatrolStop];
            a.LastPatrolStop=a.PatrolStop;a.PatrolStop=(a.PatrolStop+1)%NotesStops.Length;
            a.Moving=false;a.Wait=stop.Write?1.4f:3.6f;
            var look=(stop.LookAt-a.Pose.Foot).Normalized();
            if(look!=Vector2.Zero)a.Facing=look;
            if(stop.Write){a.NoteElapsed=0;a.NoteRemaining=5.1f;}
        }
        finally{UpdateTownFootprints();}
    }
    async Task VerifyUnknownTraveller(Func<string,Task> capture)
    {
        // Freshly returned from the hotel; verify the real dialogue, then the
        // live route scheduler, with all other citizens and colliders active.
        var a=townActors.Single(n=>n.Spec.Key=="unknown-traveler");
        if(a.WalkAtlas==null||a.NoteAtlas==null||a.NoteAtlas.GetSize()!=new Vector2(512,640))
            throw new Exception("Les deux atlas de l’Inconnue doivent être importés.");
        ExplorationCharsets.VerifyWalkingSheet(a.Spec.Key,NoOoluthResidentArt.WalkPath(a.Spec.Key));
        using(var image=a.NoteAtlas.GetImage())
        {
            if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);
            var pixels=image.GetData();var drawings=new HashSet<string>();
            for(int row=0;row<5;row++)for(int frame=0;frame<4;frame++)
            {
                var b=ExplorationCharsets.Coverage(pixels,512,frame*128,row*128,128,128);
                if(b.Opaque<100||b.Left<1||b.Top<2||b.Right>127||Math.Abs(b.Bottom-114)>2)
                    throw new Exception($"Pose de prise de notes invalide {row}/{frame}.");
                drawings.Add(ExplorationCharsets.CellHash(pixels,512,frame*128,row*128,128,128));
            }
            if(drawings.Count!=20)throw new Exception("Les vingt dessins de notes doivent être distincts.");
        }
        if(NoOoluthResidentArt.Portrait(a.Spec.Key).GetSize()!=new Vector2(640,640))
            throw new Exception("Portrait de l’Inconnue incorrect.");
        Vector2 Stand(float distance)=>Enumerable.Range(0,24)
            .Select(i=>a.Pose.Foot+Vector2.Right.Rotated(i*Mathf.Tau/24)*distance)
            .FirstOrDefault(p=>terrain.Can(p)&&!terrain.Ramp(p)&&InPatrolCity(new(p,NoOoluthTerrain.Ground))&&
            townActors.All(b=>b==a||b.Pose.Foot.DistanceTo(p)>distance+5)&&
            p.DistanceTo(NoOoluthHotelLayout.CityDoor)>110&&p.DistanceTo(NoOoluthLabLocation.DoorFoot)>110);
        var stand=Stand(72);
        if(stand==Vector2.Zero)throw new Exception("L’Inconnue doit être accessible au clavier.");
        pose=new(stand,NoOoluthTerrain.Ground);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
        var bag=System.Text.Json.JsonSerializer.Serialize(inventory.Export());
        var progress=System.Text.Json.JsonSerializer.Serialize(NativeProfile.NoOoluth.Export());
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
        if(!TownTalking||townSpeaker!=a||townLines.Length!=1||townCast.Count!=0||townLines[0]!=a.Spec.Lines[0])
            throw new Exception("Dialogue clavier de l’Inconnue incorrect.");
        await capture("inconnue-dialogue");
        for(int i=0;i<100&&TownTalking;i++)AdvanceTownTalk();
        if(TownTalking||ShopOpen||!CanExplore||bag!=System.Text.Json.JsonSerializer.Serialize(inventory.Export())||
           progress!=System.Text.Json.JsonSerializer.Serialize(NativeProfile.NoOoluth.Export()))
            throw new Exception("La simple réplique ne doit rien déclencher ni modifier la progression.");
        // Check the route from the town to each station with the current
        // collision contract, then let live time run through multiple stops.
        UpdateTownFootprints(a);
        try
        {
            for(int i=0;i<NotesStops.Length;i++)
                if(NotesPath(a,i).Length==0)
                    throw new Exception("Station de l’Inconnue inaccessible : "+i);
        }
        finally{UpdateTownFootprints();}
        var initial=a.Pose.Foot;float travelled=a.Stride;var visited=new HashSet<int>();var notes=new HashSet<int>();
        var noteFrames=new HashSet<int>();bool lower=false,captured=false;float furthest=0;
        for(int i=0;i<2700;i++)
        {
            TickTownLife(.12f);
            if(!InPatrolCity(a.Pose)||townExchange?.Includes(a)==true||
               townActors.Any(b=>b!=a&&a.Pose.Foot.DistanceTo(b.Pose.Foot)<58))
                throw new Exception("L’Inconnue a quitté la cité, chevauché un résident ou parlé en aparté.");
            furthest=Math.Max(furthest,a.Pose.Foot.DistanceTo(initial));
            lower|=terrain.Region(a.Pose.Foot).Id=="city-annex";
            if(a.LastPatrolStop>=0)visited.Add(a.LastPatrolStop);
            if(a.NoteRemaining>0)
            {
                notes.Add(a.LastPatrolStop);noteFrames.Add(NoteFrame(a.NoteElapsed,a.NoteRemaining,false));
                RenderTownActors(0);
                if(a.Sprite.Texture is not AtlasTexture n||n.Atlas!=a.NoteAtlas||n.Region.Size!=new Vector2(128,128)||n.Region.Position.X!=128*NoteFrame(a.NoteElapsed,a.NoteRemaining,reduced))
                    throw new Exception("La prise de notes doit afficher l’atlas réellement dessiné.");
                if(!captured){captured=true;focus=a.Pose.Foot;Layout(0,0);await capture("inconnue-notes");}
            }
            if(visited.Count>=3&&notes.Count>=2&&noteFrames.Count==4&&lower&&furthest>400)break;
        }
        if(a.Stride-travelled<400||visited.Count<3||notes.Count<2||noteFrames.Count!=4||!lower||furthest<400)
            throw new Exception($"Patrouille de l’Inconnue incomplète : {visited.Count} stations, {notes.Count} prises de notes, {noteFrames.Count} poses, annexe {lower}, distance {furthest}.");
        GD.Print($"NOOOLUTH_UNKNOWN_TRAVELLER_OK : dialogue unique, clavier et clic, {visited.Count} stations, {notes.Count} prises de notes, annexe traversée, quatre poses, aucun événement.");
    }
}
