using Godot;
using static NoOoluthHotelConversations;

public partial class NoOoluth
{
    sealed class TownActor
    {
        internal required NoOoluthTownConversations.Citizen Spec;
        internal required Sprite2D Sprite;
        internal required NoOoluthTerrain.Pose Pose;
        internal Vector2 Facing=Vector2.Down;
        internal Vector2 Home;
        internal Vector2? Destination;
        internal float Wait,Stride,Speed;
        internal bool Moving;
        internal NoOoluthCityGates.Gate? Gate;
    }
    readonly List<TownActor> townActors=[];
    Dictionary<string,(Vector2 Foot,Vector2 Home,Vector2 Facing,float Stride)>? townWeatherPositions;
    readonly List<(Sprite2D Sprite,NoOoluthTerrain.Pose Pose)> townCast=[];
    TownActor? townPending,townSpeaker;
    NoOoluthCityGates.Gate? townGuardLatch;
    NativeConversationOverlay? townDialog;
    Line[] townLines=[];
    string[] townPages=[];
    int townLine,townPage;
    bool TownTalking=>townDialog?.Visible==true;
    bool TownActive=>NativeProfile.NoOoluth.MinaDreamWakeFinished&&!CityActive&&!HotelActive&&!WakeActive&&!DreamActive&&regionId=="city";
    const float TownReach=94;
    void ClearTownActors()
    {
        StopTownExchange(0);
        foreach(var a in townActors){a.Sprite.GetParent()?.RemoveChild(a.Sprite);a.Sprite.QueueFree();}
        foreach(var a in townCast){a.Sprite.GetParent()?.RemoveChild(a.Sprite);a.Sprite.QueueFree();}
        townActors.Clear();townCast.Clear();townPending=null;townSpeaker=null;townGuardLatch=null;townDialog?.Hide();
        terrain.CityResidentFootprints=[];
    }
    Vector2 TownStand(NoOoluthTownConversations.Citizen spec,NoOoluthCityGates.Gate? gate)
    {
        var anchor=gate?.Foot??spec.Anchor;
        // Seeded placement gives a natural distribution that stays stable
        // during weather swaps and after reloading the same scene.
        var seed=spec.Key.Aggregate(17,(n,c)=>unchecked(n*31+c));
        var rng=new Random(seed);
        var candidates=(gate!=null||spec.Merchant?new[]{anchor}:Enumerable.Range(0,28)
            .Select(i=>anchor+Vector2.Right.Rotated((float)rng.NextDouble()*Mathf.Tau)*(20+(float)rng.NextDouble()*65)).Append(anchor))
            .Concat(Enumerable.Range(1,7).SelectMany(r=>Enumerable.Range(0,16).Select(a=>anchor+Vector2.Right.Rotated(a*Mathf.Tau/16)*(r*18))));
        foreach(var p in candidates)
        {
            if(terrain.Region(p).RegionId!="city"||!terrain.Can(p)||terrain.Ramp(p)||p.DistanceTo(NoOoluthHotelLayout.CityDoor)<105||p.DistanceTo(NoOoluthLabLocation.DoorFoot)<65||
               townActors.Any(n=>n.Pose.Foot.DistanceTo(p)<92)||(!spec.Key.Equals("arthur")&&!spec.Key.Equals("selane")&&!spec.Key.Equals("chef")&&NoOoluthCityGates.All.Any(g=>p.DistanceTo(g.Approach)<120)))continue;
            if(gate==null&&!new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down}.All(d=>terrain.Can(p+d*22)))continue;
            return p;
        }
        throw new InvalidOperationException("Appui habitant introuvable "+spec.Key);
    }
    void RefreshTownActors()
    {
        if(!TownActive){if(townActors.Count>0)ClearTownActors();return;}
        if(townActors.Count!=0)return;
        foreach(var spec in NoOoluthTownConversations.All)
        {
            var gate=NoOoluthCityGates.All.FirstOrDefault(g=>g.Resident==spec.Key);
            var p=TownStand(spec,gate);
            var home=p;var facing=gate!=null?-gate.Outward:Vector2.Down;float travelled=0;
            if(townWeatherPositions?.TryGetValue(spec.Key,out var old)==true&&terrain.Can(old.Foot)&&!terrain.Ramp(old.Foot)&&
                terrain.Region(old.Foot).RegionId=="city"&&townActors.All(a=>a.Pose.Foot.DistanceTo(old.Foot)>60))
            {p=old.Foot;home=old.Home;facing=old.Facing;travelled=old.Stride;}
            var sprite=NoOoluthResidentArt.Sprite(spec.Key);
            sprite.Name="Town-"+spec.Key;scenery.AddActor(sprite);
            townActors.Add(new(){Spec=spec,Sprite=sprite,Pose=new(p,NoOoluthTerrain.Ground),Home=home,Stride=travelled,Wait=1.4f+(float)townRandom.NextDouble()*5,Speed=34+(float)townRandom.NextDouble()*12,Facing=facing,Gate=gate});
        }
        townWeatherPositions=null;
        UpdateTownFootprints();
        // A resumed save may have occupied a previously unused footpoint.
        // Recover only the tiny overlap caused by the new resident.
        if(!terrain.Can(Foot,Height))pose=terrain.RecoverPose(pose,NoOoluthHotelLayout.CityDoor+new Vector2(0,42));
    }
    void RenderTownActors(float dt)
    {
        foreach(var a in townActors)
        {
            ExplorationCharsets.Place(a.Sprite,a.Pose.Foot,Cell,NoOoluthResidentArt.Facing(a.Facing),ExplorationCharsets.Frame(a.Stride,a.Moving),a.Facing.X<0);
            a.Sprite.ZIndex=NoOoluthScenery.ActorDepth(a.Pose);a.Sprite.Modulate=scenery.Tint(a.Pose.Foot);
        }
        foreach(var a in townCast)
        {
            var d=(townSpeaker!.Pose.Foot-a.Pose.Foot).Normalized();
            ExplorationCharsets.Place(a.Sprite,a.Pose.Foot,Cell,NoOoluthResidentArt.Facing(d),0,d.X<0);
            a.Sprite.ZIndex=NoOoluthScenery.ActorDepth(a.Pose);a.Sprite.Modulate=scenery.Tint(a.Pose.Foot);
        }
    }
    TownActor? TownNear()=>TownActive&&Height==NoOoluthTerrain.Ground?townActors.Where(a=>Foot.DistanceTo(a.Pose.Foot)<TownReach).OrderBy(a=>Foot.DistanceSquaredTo(a.Pose.Foot)).FirstOrDefault():null;
    bool TownClick(Vector2 at)
    {
        if(!TownActive)return false;
        townPending=null;
        var target=townActors.Where(a=>new Rect2(a.Pose.Foot-new Vector2(Cell*.48f,Cell*.86f),new(Cell*.96f,Cell*.98f)).HasPoint(at))
            .OrderBy(a=>a.Pose.Foot.DistanceSquaredTo(at)).FirstOrDefault();
        if(target==null&&NoOoluthLabLocation.Hit(at)){Go(NoOoluthLabLocation.DoorFoot);return true;}
        if(target==null&&terrain.CityExitGuardsEnabled&&(!NoOoluthCityGates.InCity(at)||NoOoluthCityGates.Blocks(at)))
        {
            var g=NoOoluthCityGates.All.OrderBy(g=>g.Foot.DistanceSquaredTo(at)).First();
            target=townActors.Single(n=>n.Spec.Key==g.Resident);
        }
        if(target==null)return false;
        StopTownExchange();
        if(Foot.DistanceTo(target.Pose.Foot)<TownReach&&Height==NoOoluthTerrain.Ground){StartTownTalk(target);return true;}
        var anchor=target.Pose.Foot;
        var candidates=Enumerable.Range(0,24).Select(i=>anchor+Vector2.Right.Rotated(i*Mathf.Tau/24)*72).Where(p=>terrain.Can(p)).OrderBy(p=>Foot.DistanceSquaredTo(p));
        foreach(var candidate in candidates)if(Go(candidate)){townPending=target;return true;}
        return true;
    }
    void TickTown(Vector2 direction)
    {
        if(!TownActive||!CanExplore)return;
        if(townPending is {} pending&&Foot.DistanceTo(pending.Pose.Foot)<TownReach){StartTownTalk(pending);townPending=null;return;}
        if(path.Count==0)townPending=null;
        if(townGuardLatch is {} latched&&Foot.DistanceTo(latched.Foot)>215)townGuardLatch=null;
        if(!terrain.CityExitGuardsEnabled||Height!=NoOoluthTerrain.Ground||direction.LengthSquared()<.01f)return;
        foreach(var a in townActors.Where(a=>a.Gate!=null))
        {
            var g=a.Gate!;
            if(townGuardLatch==g||Foot.DistanceTo(a.Pose.Foot)>145||direction.Normalized().Dot(g.Outward)<.45f)continue;
            // Deliberate outward movement triggers the warning before the
            // seam. Closing it while holding the key cannot spam the frame.
            townGuardLatch=g;StartTownTalk(a);return;
        }
    }
    void StartTownTalk(TownActor actor)
    {
        if(!TownActive||TownTalking)return;
        StopTownExchange();
        StopMovement();townPending=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        townSpeaker=actor;townLine=townPage=0;
        var guarded=terrain.CityExitGuardsEnabled&&actor.Gate!=null;
        if(guarded)townGuardLatch=actor.Gate;
        townLines=guarded?NoOoluthTownConversations.Guard(actor.Spec,actor.Gate!):actor.Spec.Lines;
        if(townDialog==null)
        {
            townDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(townDialog);
            townDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceTownTalk();};
        }
        var dir=(actor.Pose.Foot-Foot).Normalized();if(dir==Vector2.Zero)dir=Vector2.Up;
        Face(dir);actor.Facing=-dir;
        foreach(var (speaker,key,sign) in new[]{(Speaker.Satyr,"thomas",1),(Speaker.Mina,"mina",-1)})
        {
            if(!townLines.Any(l=>l.Who==speaker))continue;
            var desired=Foot+dir.Rotated(sign*Mathf.Pi/2)*105;
            var candidate=Enumerable.Range(0,24).SelectMany(i=>new[]{92f,115f,138f,170f}.Select(dist=>Foot+Vector2.Right.Rotated(i*Mathf.Tau/24)*dist))
                .Where(p=>terrain.Can(p)&&!terrain.Ramp(p)&&p.DistanceTo(actor.Pose.Foot)>85&&townActors.All(a=>a.Pose.Foot.DistanceTo(p)>75)&&townCast.All(a=>a.Pose.Foot.DistanceTo(p)>85)&&terrain.Segment(pose,p,out _,1.3f))
                .OrderBy(p=>p.DistanceSquaredTo(desired)).Select(p=>(Vector2?)p).FirstOrDefault();
            if(candidate==null)continue;
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};ExplorationCharsets.Configure(sprite);scenery.AddActor(sprite);
            townCast.Add((sprite,new(candidate.Value,NoOoluthTerrain.Ground)));
        }
        PresentTownLine();townDialog.Show();RenderTownActors(0);hud.QueueRedraw();
    }
    void PresentTownLine()
    {
        townPages=NativeUi.Paginate(NativeProfile.Dialogue(townLines[townLine].Text)).ToArray();townPage=0;PresentTownPage();
    }
    void PresentTownPage()
    {
        var local=townSpeaker!.Spec;var line=townLines[townLine];
        string name=line.Who==Speaker.Resident?local.Name:NoOoluthHotelConversations.Name(0,line.Who);
        var key=NoOoluthHotelConversations.Portrait(line.Who);
        var portrait=key!=null?GD.Load<Texture2D>($"res://assets/{key}-neutral.webp"):NoOoluthResidentArt.Portrait(local.Key);
        townDialog!.Present(name,townPages[townPage],"E / Entrée · Continuer",portrait,false);
    }
    void AdvanceTownTalk()
    {
        if(!TownTalking)return;
        if(++townPage<townPages.Length){PresentTownPage();return;}
        if(++townLine<townLines.Length){PresentTownLine();return;}
        townDialog!.Hide();
        foreach(var a in townCast){a.Sprite.GetParent()?.RemoveChild(a.Sprite);a.Sprite.QueueFree();}townCast.Clear();
        if(townSpeaker?.Spec.Key is {} key)
        {
            var note=key switch{"corven"=>NativeCompanionNotes.EtherSource,"mael"=>NativeCompanionNotes.SerpentsSource,"nerine"=>NativeCompanionNotes.DreamLibrarySource,_=>null};
            if(note!=null)inventory.RecordCompanionConversation(note);
        }
        townSpeaker=null;townLines=[];townPages=[];Checkpoint();hud.QueueRedraw();
    }
    void TownInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.E or Key.Enter or Key.Space or Key.Escape)AdvanceTownTalk();
        GetViewport().SetInputAsHandled();
    }

    async void VerifyTown()
    {
        SetProcess(false);
        try
        {
            NoOoluthCityGates.Verify(regionalRegistry);
            NativeProfile.NoOoluth.FinishOpening();NativeProfile.NoOoluth.RememberCityArrival(2);
            NativeProfile.NoOoluth.RememberHotelNight(true);NativeProfile.NoOoluth.RememberMinaDreamDuel();NativeProfile.NoOoluth.RememberMinaDreamWake();SyncStoryBarriers(terrain);
            pose=CityStand(NoOoluthHotelLayout.CityDoor+new Vector2(0,42),terrain.Arrival);focus=Foot;UpdateProgress(false);Layout(0,0);
            if(townActors.Count!=12||townActors.Select(a=>a.Spec.Key).Distinct().Count()!=12||townActors.Count(a=>a.Spec.Merchant)!=2)
                throw new Exception("Population de la cité incomplète.");
            string? output=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-town-capture="))?.Split('=',2)[1];
            async Task Capture(string key)
            {
                if(output==null||DisplayServer.GetName()=="headless")return;
                for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,key+".png"));
            }
            var home=pose;
            if(!terrain.Can(NoOoluthLabLocation.DoorFoot)||terrain.Path(home,NoOoluthLabLocation.DoorFoot).Length==0)throw new Exception("Le laboratoire désigné n’est pas accessible.");
            foreach(var local in townActors.ToArray())
            {
                var stands=Enumerable.Range(0,16).Select(i=>local.Pose.Foot+Vector2.Right.Rotated(i*Mathf.Tau/16)*72).Where(p=>terrain.Can(p)).ToArray();
                var stand=stands.FirstOrDefault(p=>terrain.Path(home,p).Length>0);
                if(stand==Vector2.Zero)throw new Exception("Habitant inaccessible "+local.Spec.Key);
                pose=new(stand,NoOoluthTerrain.Ground);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
                if(!TownClick(local.Pose.Foot-new Vector2(0,33))||!TownTalking||townSpeaker!=local)throw new Exception($"Interaction réelle invalide {local.Spec.Key} ; pied {Foot} zone {regionId} cible {townSpeaker?.Spec.Key} parlant {TownTalking}");
                if(townLines.Length==0)throw new Exception("Dialogue absent");
                if(local.Spec.Key is "aveline" or "corven" or "mael" or "nerine" or "vera" or "jorvan")await Capture(local.Spec.Key);
                for(int i=0;i<100&&TownTalking;i++)AdvanceTownTalk();
                if(TownTalking||townCast.Count!=0||!CanExplore)throw new Exception("Exploration non rendue "+local.Spec.Key);
            }
            var bagAfter=NativePrologueInventory.Restore(inventory.Export());
            if(!bagAfter.KnowsConversation(NativeCompanionNotes.EtherSource)||!bagAfter.KnowsConversation(NativeCompanionNotes.SerpentsSource)||!bagAfter.KnowsConversation(NativeCompanionNotes.DreamLibrarySource))throw new Exception("Notes des compagnons non persistées.");
            Layout(0,0);await notebook.VerifyTownNotes(Capture);
            foreach(var g in NoOoluthCityGates.All)
            {
                pose=new(g.Approach,NoOoluthTerrain.Ground);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);townGuardLatch=null;
                TickTown(g.Outward);if(!TownTalking||townSpeaker?.Spec.Key!=g.Resident||!townLines.Any(l=>l.Text.Contains("laboratoire",StringComparison.OrdinalIgnoreCase)))throw new Exception("Sentinelle silencieuse "+g.Route);
                await Capture("sortie-"+g.Resident);while(TownTalking)AdvanceTownTalk();
                TickTown(g.Outward);if(TownTalking)throw new Exception("La sentinelle interrompt en boucle.");
            }
            pose=new(NoOoluthLabLocation.DoorFoot,NoOoluthTerrain.Ground);focus=Foot;UpdateProgress(false);Layout(0,0);await Capture("laboratoire-exterieur");
            pose=home;focus=Foot;UpdateProgress(false);Layout(0,0);
            var expected=townActors.ToDictionary(a=>a.Spec.Key,a=>a.Pose.Foot);
            foreach(var state in Enum.GetValues<NoOoluthWeather.Climate>())
            {
                if(state!=currentClimate&&!ApplyClimate(state))throw new Exception("Changement de climat bloqué en ville.");
                if(!terrain.CityExitGuardsEnabled||townActors.Count!=12||townActors.Any(a=>a.Pose.Foot.DistanceTo(expected[a.Spec.Key])>1))throw new Exception("Habitants ou gardes perdus "+state);
                RefreshClimateMap();if(cartography.EventAccess(NoOoluthLabLocation.MarkerId)!=NoOoluthCartography.Access.Open)throw new Exception("Repère laboratoire perdu avec la météo.");foreach(var gate in NoOoluthCityGates.All)if(cartography.RouteAccess(gate.Route)!=NoOoluthCartography.Access.Closed)throw new Exception("Sortie ouverte sur carte "+gate.Route);
            }
            await VerifyTownAmbient(Capture);
            EnterHotel(0,NoOoluthHotelLayout.Entry);if(hotel!.ResidentCount!=1)throw new Exception("Rez-de-chaussée non vidé.");
            hotel.Mount(1,NoOoluthHotelLayout.UpperStairs+new Vector2(0,42));if(hotel.ResidentCount!=1)throw new Exception("Étage non vidé.");
            var saved=NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export());if(!saved.MinaDreamWakeFinished||saved.CityLabBriefed)throw new Exception("Garde à la reprise invalide.");
            LeaveHotel();if(townActors.Count!=12)throw new Exception("Retour cité sans habitants.");
            GD.Print("NOOOLUTH_TOWN_OK : 12 citoyens extérieurs, deux à l’hôtel, conversations, trois gardes, six climats, carte et reprise.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
