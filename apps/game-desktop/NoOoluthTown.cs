using Godot;
using Leds.GameEngine.Domain.Runs;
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
        internal readonly ExplorationCharsets.Attention Look=new();
        internal int PatrolStop=-1,LastPatrolStop=-1;
        internal readonly Queue<NoOoluthTerrain.Pose> PatrolRoute=[];
        internal float NoteRemaining,NoteElapsed;
        internal Texture2D? WalkAtlas,NoteAtlas;

        internal NoOoluthCityGates.Gate? Gate;
    }
    readonly List<TownActor> townActors=[];
    Dictionary<string,(Vector2 Foot,Vector2 Home,Vector2 Facing,float Stride)>? townWeatherPositions;
    readonly List<(Sprite2D Sprite,NoOoluthTerrain.Pose Pose)> townCast=[];
    TownActor? townPending,townSpeaker;
    NoOoluthCityGates.Gate? townGuardLatch;
    NativeConversationOverlay? townDialog;
    readonly DialogueCursor<Line> townSpeech=new(l=>NativeProfile.Dialogue(l.Text),NativeUi.Paginate);
    Line[] townLines=>townSpeech.Lines;
    bool TownTalking=>townDialog?.Visible==true;
    bool TownActive=>NativeProfile.NoOoluth.MinaDreamWakeFinished&&!CityActive&&!HotelActive&&!LabActive&&!WakeActive&&!DreamActive&&regionId=="city";
    const float TownReach=InteractionApproach.Radius;
    void ClearTownActors()
    {
        StopTownExchange(0);CloseTownShop();
        foreach(var a in townActors){a.Sprite.GetParent()?.RemoveChild(a.Sprite);a.Sprite.QueueFree();}
        foreach(var a in townCast){a.Sprite.GetParent()?.RemoveChild(a.Sprite);a.Sprite.QueueFree();}
        townActors.Clear();townCast.Clear();townPending=null;townSpeaker=null;townGuardLatch=null;townSpeech.Clear();townDialog?.Hide();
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
               townActors.Any(n=>n.Pose.Foot.DistanceTo(p)<92)||(!spec.Merchant&&NoOoluthTownShops.All.Any(s=>s.Foot.DistanceTo(p)<125))||(!spec.Key.Equals("arthur")&&!spec.Key.Equals("selane")&&!spec.Key.Equals("chef")&&NoOoluthCityGates.All.Any(g=>p.DistanceTo(g.Approach)<120)))continue;
            if(gate==null&&!spec.Merchant&&!new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down}.All(d=>terrain.Can(p+d*22)))continue;
            return p;
        }
        throw new InvalidOperationException("Appui habitant introuvable "+spec.Key);
    }
    void RefreshTownActors()
    {
        // Buildings exist even during the first arrival cinematic; only the
        // merchants are absent until the morning.
        if(townShopSprites.Count==0)MountTownShops();
        if(!TownActive){if(townActors.Count>0)ClearTownActors();return;}
        if(townActors.Count!=0)return;
        foreach(var spec in NoOoluthTownConversations.All.Where(s=>s.Key!="moteno"))
        {
            var gate=NoOoluthCityGates.All.FirstOrDefault(g=>g.Resident==spec.Key);
            var p=TownStand(spec,gate);
            var home=p;var facing=gate!=null?-gate.Outward:Vector2.Down;float travelled=0;
            if(townWeatherPositions?.TryGetValue(spec.Key,out var old)==true&&terrain.Can(old.Foot)&&!terrain.Ramp(old.Foot)&&
                terrain.Region(old.Foot).RegionId=="city"&&townActors.All(a=>a.Pose.Foot.DistanceTo(old.Foot)>60))
            {p=old.Foot;home=old.Home;facing=old.Facing;travelled=old.Stride;}
            var sprite=NoOoluthResidentArt.Sprite(spec.Key);
            sprite.Name="Town-"+spec.Key;scenery.AddActor(sprite);
            townActors.Add(new(){Spec=spec,Sprite=sprite,Pose=new(p,NoOoluthTerrain.Ground),Home=home,Stride=travelled,Wait=1.4f+(float)townRandom.NextDouble()*5,Speed=34+(float)townRandom.NextDouble()*12,Facing=facing,Gate=gate,
                WalkAtlas=spec.NotesPatrol?((AtlasTexture)sprite.Texture).Atlas:null,
                NoteAtlas=spec.NotesPatrol?GD.Load<Texture2D>("res://assets/noooluth-hotel/residents/unknown-traveler-notes.png")??throw new InvalidOperationException("Atlas de prise de notes introuvable."):null});
        }
        townWeatherPositions=null;
        UpdateTownFootprints();
        // A resumed save may have occupied a previously unused footpoint.
        // Recover only the tiny overlap caused by the new resident.
        if(!terrain.Can(Foot,Height))pose=terrain.RecoverPose(pose,NoOoluthHotelLayout.CityDoor+new Vector2(0,42));
    }
    void RenderTownActors(float dt)
    {
        LightTownShops();
        foreach(var a in townActors)
        {
            bool available=!reduced&&!a.Moving&&CanExplore&&Height==a.Pose.Height&&
                townExchange?.Includes(a)!=true&&townSpeaker!=a;
            var facing=a.Look.Face(a.Facing,Foot-a.Pose.Foot,TownReach,dt,available);
            var notePose=a.Spec.NotesPatrol&&a.NoteRemaining>0&&townSpeaker!=a;
            int frame=ExplorationCharsets.Frame(a.Stride,a.Moving);
            if(a.Spec.NotesPatrol)
            {
                var atlas=(AtlasTexture)a.Sprite.Texture;
                var sheet=notePose?a.NoteAtlas!:a.WalkAtlas!;
                if(atlas.Atlas!=sheet)atlas.Atlas=sheet;
                if(notePose)
                {
                    facing=a.Facing;
                    frame=NoteFrame(a.NoteElapsed,a.NoteRemaining,reduced);
                }
            }
            ExplorationCharsets.Place(a.Sprite,a.Pose.Foot,Cell,NoOoluthResidentArt.Facing(facing),frame,facing.X<0);
            a.Sprite.ZIndex=NoOoluthScenery.ActorDepth(a.Pose);a.Sprite.Modulate=scenery.Tint(a.Pose.Foot);
        }
        foreach(var a in townCast)
        {
            var d=(townSpeaker!.Pose.Foot-a.Pose.Foot).Normalized();
            ExplorationCharsets.Place(a.Sprite,a.Pose.Foot,Cell,NoOoluthResidentArt.Facing(d),0,d.X<0);
            a.Sprite.ZIndex=NoOoluthScenery.ActorDepth(a.Pose);a.Sprite.Modulate=scenery.Tint(a.Pose.Foot);
        }
    }
    TownActor? chosenContact;
    bool TownContact(TownActor actor,Vector2 from)=>Height==NoOoluthTerrain.Ground&&
        InteractionApproach.Reaches(from,actor.Pose.Foot,p=>terrain.CanResidentContact(p,actor.Pose.Foot,actor.Spec.Merchant?actor.Spec.Key:null));
    IEnumerable<TownActor> Contacts()=>TownActive&&Height==NoOoluthTerrain.Ground
        ?townActors.Where(a=>TownContact(a,Foot))
            .OrderBy(a=>Foot.DistanceSquaredTo(a.Pose.Foot)):Enumerable.Empty<TownActor>();
    TownActor? TownNear()
    {
        if(chosenContact!=null&&!Contacts().Contains(chosenContact))chosenContact=null;
        return chosenContact??Contacts().FirstOrDefault();
    }
    bool CycleTownContact()
    {
        var contacts=Contacts().ToList();
        if(contacts.Count<2)return false;
        chosenContact=contacts[(contacts.IndexOf(TownNear()!)+1)%contacts.Count];
        hud.QueueRedraw();
        return true;
    }
    bool TownClick(Vector2 at)
    {
        if(!TownActive)return false;
        townPending=null;
        var target=townActors.Where(a=>new Rect2(a.Pose.Foot-new Vector2(Cell*.48f,Cell*.86f),new(Cell*.96f,Cell*.98f)).HasPoint(at))
            .OrderBy(a=>a.Pose.Foot.DistanceSquaredTo(at)).FirstOrDefault();
        if(target==null&&NoOoluthTownShops.All.FirstOrDefault(s=>s.Hit.HasPoint(at)) is {} stall)target=townActors.FirstOrDefault(a=>a.Spec.Key==stall.Key);
        if(target==null&&NoOoluthLabLocation.Hit(at)){ApproachLab();return true;}
        if(target==null&&terrain.CityExitGuardsEnabled&&(!NoOoluthCityGates.InCity(at)||NoOoluthCityGates.Blocks(at)))
        {
            var g=NoOoluthCityGates.All.OrderBy(g=>g.Foot.DistanceSquaredTo(at)).First();
            target=townActors.Single(n=>n.Spec.Key==g.Resident);
        }
        if(target==null)return false;
        StopTownExchange();
        if(TownContact(target,Foot)){StartTownTalk(target);return true;}
        var anchor=target.Pose.Foot;
        var candidates=InteractionApproach.NearestRing(anchor,72,24,Foot,p=>terrain.Can(p)&&TownContact(target,p));
        foreach(var candidate in candidates)if(Go(candidate)){townPending=target;return true;}
        return true;
    }
    void TickTown(Vector2 direction)
    {
        if(!TownActive||!CanExplore)return;
        if(townPending is {} pending&&TownContact(pending,Foot)){StartTownTalk(pending);townPending=null;return;}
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
        townSpeaker=actor;
        if(actor.Spec.NotesPatrol){actor.Moving=false;actor.NoteRemaining=actor.NoteElapsed=0;actor.Wait=Math.Max(actor.Wait,1.2f);}
        var guarded=terrain.CityExitGuardsEnabled&&actor.Gate!=null;
        if(!guarded&&SeasonGuidanceUnlocked&&actor.Spec.Key=="arthur"&&inventory.HasHusk)
        {
            townSpeaker=null;actor.Facing=(Foot-actor.Pose.Foot).Normalized();Face(-actor.Facing);
            OfferHusk();return;
        }
        if(guarded)townGuardLatch=actor.Gate;
        if(!townSpeech.Start(guarded?NoOoluthTownConversations.Guard(actor.Spec,actor.Gate!):actor.Spec.Lines)){townSpeaker=null;return;}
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
        PresentTownPage();townDialog.Show();RenderTownActors(0);hud.QueueRedraw();
    }
    void PresentTownPage()
    {
        var local=townSpeaker!.Spec;var line=townSpeech.Current;
        string name=line.Who==Speaker.Resident?local.Name:NoOoluthHotelConversations.Name(0,line.Who);
        var key=NoOoluthHotelConversations.Portrait(line.Who);
        var portrait=key!=null?GD.Load<Texture2D>($"res://assets/{key}-neutral.webp"):NoOoluthResidentArt.Portrait(local.Key);
        townDialog!.Present(name,townSpeech.Page,"E / Entrée · Continuer",portrait,false);
    }
    void AdvanceTownTalk()
    {
        if(!TownTalking)return;
        var move=townSpeech.Advance();
        if(move is DialogueCursor<Line>.Move.Page or DialogueCursor<Line>.Move.Line){PresentTownPage();return;}
        if(move!=DialogueCursor<Line>.Move.Completed)return;
        townDialog!.Hide();
        foreach(var a in townCast){a.Sprite.GetParent()?.RemoveChild(a.Sprite);a.Sprite.QueueFree();}townCast.Clear();
        if(townSpeaker?.Spec.Key is {} key)
        {
            var note=key switch{"corven"=>NativeCompanionNotes.EtherSource,"mael"=>NativeCompanionNotes.SerpentsSource,"nerine"=>NativeCompanionNotes.DreamLibrarySource,_=>null};
            if(note!=null)inventory.RecordCompanionConversation(note);
        }
        var shop=NoOoluthTownShops.For(townSpeaker?.Spec.Key);
        townSpeaker=null;townSpeech.Clear();Checkpoint();hud.QueueRedraw();
        if(shop!=null)OpenTownShop(shop);
    }
    void TownInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))AdvanceTownTalk();
        GetViewport().SetInputAsHandled();
    }

    async void VerifyTown()
    {
        SetProcess(false);
        try
        {
            NativeForestEquipmentProof.Verify();NativeForestCommerceProof.Verify();
            NoOoluthCityGates.Verify(regionalRegistry);
            NativeProfile.NoOoluth.FinishOpening();NativeProfile.NoOoluth.RememberCityArrival(2);
            NativeProfile.NoOoluth.RememberHotelNight(true);NativeProfile.NoOoluth.RememberMinaDreamDuel();NativeProfile.NoOoluth.RememberMinaDreamWake();SyncStoryBarriers(terrain);
            pose=CityStand(NoOoluthHotelLayout.CityDoor+new Vector2(0,42),terrain.Arrival);focus=Foot;UpdateProgress(false);Layout(0,0);
            var unknown=townActors.SingleOrDefault(a=>a.Spec.Key=="unknown-traveler");
            if(unknown==null)throw new Exception("L’Inconnue doit être présente dans la cité.");
            if(unknown.Spec.Name!="Inconnue"||unknown.Spec.Lines is not [{Who:Speaker.Resident,Text:"C’est donc vous qui venez d’un autre pays. Je serai curieuse de voir d’autres contrées. Parfois, je m’amuse à en écrire certaines, donner la vie est une sensation particulière, même sur du papier"}]||
               !TownMobile(unknown)||TownCanChatter(unknown)||unknown.Gate!=null||unknown.Spec.Merchant||!unknown.Spec.NotesPatrol)
                throw new Exception("L’Inconnue doit être un PNJ mobile avec sa seule réplique, sans parole ambiante, boutique ni garde.");
            if(townActors.Count!=14||townActors.Select(a=>a.Spec.Key).Distinct().Count()!=14||townActors.Count(a=>a.Spec.Merchant)!=4)
                throw new Exception("Population de la cité incomplète.");
            foreach(var stall in NoOoluthTownShops.All)
            {
                var vendor=townActors.Single(a=>a.Spec.Key==stall.Key);
                if(vendor.Pose.Foot!=stall.Foot||terrain.Can(stall.FrontCollision.GetCenter())||terrain.Can(stall.BackLeft.GetCenter())||terrain.Can(stall.BackRight.GetCenter()))throw new Exception($"Le comptoir ou son vendeur ne sont pas correctement ancrés : {stall.Key}, {vendor.Pose.Foot} attendu {stall.Foot}, obstacle avant {terrain.Can(stall.FrontCollision.GetCenter())}, gauche {terrain.Can(stall.BackLeft.GetCenter())}, droite {terrain.Can(stall.BackRight.GetCenter())}.");
                var back=townShopSprites.Single(p=>p.Sprite.Name=="Shop-"+stall.Key+"-back").Sprite;
                var front=townShopSprites.Single(p=>p.Sprite.Name=="Shop-"+stall.Key+"-front").Sprite;
                if(back.ZIndex>=vendor.Sprite.ZIndex||front.ZIndex<=vendor.Sprite.ZIndex||front.ZIndex>=NoOoluthScenery.ActorDepth(new(stall.Foot+Vector2.Down*72,NoOoluthTerrain.Ground)))throw new Exception($"Profondeur d’étal incohérente : {stall.Key}, {back.ZIndex}/{vendor.Sprite.ZIndex}/{front.ZIndex}/{NoOoluthScenery.ActorDepth(new(stall.Foot+Vector2.Down*72,NoOoluthTerrain.Ground))}");
            }
            string? output=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-town-capture="))?.Split('=',2)[1];
            async Task Capture(string key)
            {
                if(output==null||DisplayServer.GetName()=="headless")return;
                for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,key+".png"));
            }
            // The ring remains accessible with the actual colliders and citizens.
            void VerifyMarketLoop()
            {
                var loop=NoOoluthTownShops.MarketLoop;
                for(int i=0;i<loop.Length;i++)
                {
                    var a=loop[i];var b=loop[(i+1)%loop.Length];
                    if(!terrain.Can(a)||terrain.Region(a).Id!="city-annex"||!terrain.Can(b)||terrain.Region(b).Id!="city-annex"||
                       terrain.Path(new(a,NoOoluthTerrain.Ground),b).Length==0)
                       throw new Exception($"Circulation du marché interrompue : {a} vers {b}.");
                }
                // Verify both painted stair approaches and their walkable centre lines.
                // Checking only the fountain loop misses a booth placed across the stairs.
                Vector2[][] stairs=[
                    [new(8300,9700),new(8275,9595),new(8215,9455),new(8310,9360),new(8415,9270)],
                    [new(9725,9740),new(9720,9640),new(9755,9560),new(9815,9480),new(9910,9370),new(10050,9310)]
                ];
                foreach(var route in stairs)
                {
                    var p=new NoOoluthTerrain.Pose(route[0],NoOoluthTerrain.Ground);
                    if(!terrain.Can(p.Foot,p.Height))throw new Exception("Pied d’escalier bloqué : "+p.Foot);
                    foreach(var next in route.Skip(1))
                    {
                        // Test authored painted booth footprint as well as collision:
                        // a transparent collision gap alone does not make a stair visible.
                        var lineStart=p.Foot;
                        for(int i=0;i<=Mathf.CeilToInt(lineStart.DistanceTo(next)/4);i++)
                        {
                            var q=lineStart.Lerp(next,i/(float)Math.Max(1,Mathf.CeilToInt(lineStart.DistanceTo(next)/4)));
                            if(NoOoluthTownShops.All.Any(stall=>stall.Hit.Grow(18).HasPoint(q)))
                                throw new Exception("Échoppe sur la voie d’escalier : "+q);
                        }
                        var path=terrain.Path(p,next);
                        if(path.Length==0)throw new Exception($"Escalier impraticable : {p.Foot} vers {next}.");
                        p=path[^1];
                    }
                    if(route==stairs[1]&&p.Height!=NoOoluthTerrain.Upper)
                        throw new Exception("Le grand escalier ne rejoint pas la terrasse haute.");
                    foreach(var next in route.Reverse().Skip(1))
                    {
                        var path=terrain.Path(p,next);
                        if(path.Length==0)throw new Exception($"Descente d’escalier impraticable : {p.Foot} vers {next}.");
                        p=path[^1];
                    }
                    if(p.Height!=NoOoluthTerrain.Ground)throw new Exception("Retour au sol de la place impossible.");
                }
                foreach(var stall in NoOoluthTownShops.All)
                    if(terrain.Region(stall.Foot).Id!="city-annex"||cartography.EventAccess("shop-"+stall.Key)!=NoOoluthCartography.Access.Open)
                        throw new Exception("Échoppe ou repère hors de la place basse : "+stall.Key);
            }
            var home=pose;
            RefreshClimateMap();VerifyMarketLoop();
            pose=new(NoOoluthTownShops.MarketLoop[2],NoOoluthTerrain.Ground);focus=Foot;UpdateProgress(false);Layout(0,0);
            await Capture("marche-fontaine");
            pose=home;focus=Foot;UpdateProgress(false);Layout(0,0);
            if(!inventory.CollectHotelCrystal()||inventory.PalaceShards!=15)throw new Exception("Solde initial du test marchand invalide.");NativeProfile.NoOoluth.RememberHotelCurrencyLesson();
            if(!terrain.Can(NoOoluthLabLocation.DoorFoot)||terrain.Path(home,NoOoluthLabLocation.DoorFoot).Length==0)throw new Exception("Le laboratoire désigné n’est pas accessible.");
            foreach(var local in townActors.ToArray())
            {
                var stands=Enumerable.Range(0,16).Select(i=>local.Pose.Foot+Vector2.Right.Rotated(i*Mathf.Tau/16)*72).Where(p=>terrain.Can(p)&&TownContact(local,p)).ToArray();
                var stand=stands.FirstOrDefault(p=>terrain.Path(home,p).Length>0);
                if(stand==Vector2.Zero)throw new Exception("Habitant inaccessible "+local.Spec.Key);
                pose=new(stand,NoOoluthTerrain.Ground);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
                if(local.Spec.Merchant)await Capture("echoppe-ville-"+local.Spec.Key);
                if(!TownClick(local.Pose.Foot-new Vector2(0,33))||!TownTalking||townSpeaker!=local)throw new Exception($"Interaction réelle invalide {local.Spec.Key} ; pied {Foot} zone {regionId} cible {townSpeaker?.Spec.Key} parlant {TownTalking}");
                if(townLines.Length==0)throw new Exception("Dialogue absent");
                if(local.Spec.Merchant||local.Spec.Key is "aveline" or "corven" or "mael" or "nerine" or "unknown-traveler")await Capture(local.Spec.Key);
                for(int i=0;i<100&&TownTalking;i++)AdvanceTownTalk();
                if(local.Spec.Merchant){if(!ShopOpen||CanExplore)throw new Exception("Échoppe inaccessible : "+local.Spec.Key);Layout(0,0);await Capture("echoppe-stock-"+local.Spec.Key);(townShop!.FindChild("CloseShop",true,false) as Button)!.EmitSignal(Button.SignalName.Pressed);Layout(0,0);}
                if(TownTalking||townCast.Count!=0||!CanExplore)throw new Exception("Exploration non rendue "+local.Spec.Key);
            }
            // Enter the real shop via the counter and buy one existing item using its UI.
            var vera=townActors.Single(a=>a.Spec.Key=="vera");
            var buyStand=vera.Pose.Foot+Vector2.Down*72;
            if(!terrain.Can(buyStand)||!TownContact(vera,buyStand))buyStand=Enumerable.Range(0,16).Select(i=>vera.Pose.Foot+Vector2.Right.Rotated(i*Mathf.Tau/16)*72).First(p=>terrain.Can(p)&&TownContact(vera,p));
            pose=new(buyStand,NoOoluthTerrain.Ground);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
            if(!TownClick(vera.Pose.Foot+new Vector2(0,14)))throw new Exception("Le comptoir de Véra n’est pas interactif.");
            while(TownTalking)AdvanceTownTalk();
            if(!ShopOpen)throw new Exception("La boutique de Véra ne s’ouvre pas.");
            int herbs=inventory.Count(ClearingEncounter.HerbKey),before=inventory.PalaceShards;
            var herb=Leds.Catalog.Domain.Items.ForestShop.Consumables;
            var price=NoOoluthShopCatalog.Find(herb,ClearingEncounter.HerbKey)!.Price;
            (townShop!.PurchaseButton(ClearingEncounter.HerbKey)??throw new Exception("Bouton d’achat d’herbe absent.")).EmitSignal(Button.SignalName.Pressed);
            if(inventory.Count(ClearingEncounter.HerbKey)!=herbs+1||inventory.PalaceShards!=before-price)throw new Exception("Achat réel non appliqué.");
            await Capture("achat-reussi");CloseTownShop();Layout(0,0);
            GD.Print("NOOOLUTH_TOWN_SHOPS_UI_OK : quatre comptoirs, stocks séparés, achat réel, retour à l’exploration.");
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
                if(!terrain.CityExitGuardsEnabled||townActors.Count!=14||townActors.Any(a=>a.Pose.Foot.DistanceTo(expected[a.Spec.Key])>1))throw new Exception("Habitants ou gardes perdus "+state);
                RefreshClimateMap();VerifyMarketLoop();if(cartography.EventAccess(NoOoluthLabLocation.MarkerId)!=NoOoluthCartography.Access.Open)throw new Exception("Repère laboratoire perdu avec la météo.");foreach(var gate in NoOoluthCityGates.All)if(cartography.RouteAccess(gate.Route)!=NoOoluthCartography.Access.Closed)throw new Exception("Sortie ouverte sur carte "+gate.Route);
            }
            GD.Print("NOOOLUTH_MARKET_RING_OK : quatre échoppes autour de la fontaine, deux escaliers dans les deux sens, passages et repères dans les six climats.");
            await VerifyTownAmbient(Capture);
            EnterHotel(0,NoOoluthHotelLayout.Entry);if(hotel!.ResidentCount!=1)throw new Exception("Rez-de-chaussée non vidé.");
            hotel.Mount(1,NoOoluthHotelLayout.UpperStairs+new Vector2(0,42));if(hotel.ResidentCount!=1)throw new Exception("Étage non vidé.");
            var saved=NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export());if(!saved.MinaDreamWakeFinished||saved.CityLabBriefed)throw new Exception("Garde à la reprise invalide.");
            LeaveHotel();if(townActors.Count!=14)throw new Exception("Retour cité sans habitants.");
            await VerifyUnknownTraveller(Capture);
            NativeProfile.NoOoluth.RememberCityLabBriefing();SyncStoryBarriers(terrain);
            GrantNarrativeExplorerEquipment();
            if(inventory.ForestGearItems.Count!=30||terrain.CityExitGuardsEnabled)throw new Exception("Grant scénario ou gardes incorrects.");
            Layout(0,0);await notebook.VerifyForestEquipmentUi(async key=>{Layout(0,0);await Capture(key);});
            GD.Print("NOOOLUTH_TOWN_OK : 14 citoyens extérieurs et Moteno au laboratoire, deux à l’hôtel, conversations, trois gardes, six climats, carte et reprise.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
