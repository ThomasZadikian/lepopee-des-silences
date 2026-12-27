using Godot;

// Arrival in the city takes place on its actual traversable terrain. The
// storm is an authored reveal of the same astral model, not a local overlay.
public partial class NoOoluth
{
    enum CityPhase { None, WalkIn, GuideApproach, Welcome, Escort, ChiefOutside, Storm, Warning, Rush, Blackout }
    CityPhase cityPhase,cityAfterDialogue;
    bool CityActive=>cityPhase!=CityPhase.None;
    sealed class CityActor
    {
        internal required Sprite2D Sprite;
        internal required NoOoluthTerrain.Pose Pose;
        internal readonly Queue<NoOoluthTerrain.Pose> Route=[];
        internal int Row;internal bool Flip;internal float Stride;
        internal float Speed=145;
    }
    readonly List<CityActor> cityActors=[];
    NativeConversationOverlay? cityDialog;
    ColorRect? cityBlack;
    int cityLine,cityPage;
    string[] cityPages=[];
    (int Speaker,string Text)[] cityLines=[];
    float cityTime;
    Vector2 cityFocus;
    bool CityFilm=>OS.GetCmdlineUserArgs().Contains("--noooluth-city-film");
    static readonly Vector2 ChiefStand=new(8550,8298);
    static readonly (int Speaker,string Text)[] CityWelcome=[
        (3,"Vous venez… de la forêt ?"),
        (0,"Oui. Nous cherchons un abri. Une de nos compagnes a été enlevée."),
        (3,"Attendez. Vous n’êtes pas de cette ville ?"),
        (2,"C’est justement ce que nous essayons de vous expliquer."),
        (3,"Pardonnez-moi. Nous n’avons pas reçu de visiteurs depuis plus de deux cents ans. Je ne sais même pas à qui je devrais vous adresser."),
        (1,"Deux cents ans ? Vous voulez dire que personne n’est venu d’une autre contrée durant tout ce temps ? Existe-t-il seulement d’autres régions au-delà de cette forêt ?"),
        (0,"Et cette chose qui a emporté notre amie… Cet œil. Savez-vous ce que c’est ?"),
        (3,"Venez, vous devriez rencontrer le chef de notre ville. Il saura mieux vous répondre que moi.")
    ];
    static readonly (int Speaker,string Text)[] CityQuestions=[
        (4,"On m’informe que vous venez de l’extérieur. De quelle contrée êtes-vous originaires ?"),
        (0,"Nous faisions partie d’une expédition archéologique. Nous sommes entrés dans un temple et, après avoir traversé plusieurs galeries, nous sommes arrivés dans cette forêt."),
        (4,"Un temple ? Vous avez donc trouvé un passage vers No’Ooluth ?"),
        (1,"Un passage que nous ne sommes plus en mesure d’emprunter. Nous ignorons même dans quel monde nous nous trouvons."),
        (2,"Et une chose ressemblant à un œil a emporté notre amie.")
    ];
    string CurrentCityObjective=>NativeProfile.NoOoluth.CityLabBriefed?"Chercher Hizumi en découvrant la Jungle":NativeProfile.NoOoluth.MinaDreamWakeFinished?"Rejoindre le laboratoire de Moteno":NativeProfile.NoOoluth.CityArrivalStep switch
    {0=>CityActive?"Rencontrer le chef de la ville":"Trouver un abri",1=>"Parler au chef de la ville",_=>"Se reposer à l’hôtel"};

    bool TryBeginCityArrival()
    {
        if(!connected||!NativeProfile.NoOoluth.OpeningComplete||NativeProfile.NoOoluth.CityArrivalStep!=0||
           CityActive||HotelActive||OpeningActive||!CanExplore||pendingClimate!=null||regionalPreparing!=null||regionId!="city"||Height!=NoOoluthTerrain.Ground)return false;
        BeginCityArrival();return true;
    }
    NoOoluthTerrain.Pose CityStand(Vector2 target,Vector2 fallback)
    {
        // Choose a legal ground support near the intended mark, without projecting
        // through a facade or into an inaccessible upper terrace.
        var candidates=Enumerable.Range(0,8).SelectMany(r=>Enumerable.Range(0,16).Select(a=>target+Vector2.Right.Rotated(a*Mathf.Tau/16)*(r*18)));
        foreach(var p in candidates)if(terrain.Can(p,NoOoluthTerrain.Ground)&&terrain.Region(p).RegionId=="city")return new(p,NoOoluthTerrain.Ground);
        return terrain.RecoverPose(new(target,NoOoluthTerrain.Ground),fallback);
    }
    CityActor NewCityActor(int id,Vector2 at,string? key=null)
    {
        Sprite2D sprite;
        if(id==0)sprite=hero;
        else if(key!=null)
        {
            sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};ExplorationCharsets.Configure(sprite);scenery.AddActor(sprite);
        }
        else
        {
            int resident=id switch{3=>5,4=>7,5=>1,6=>3,_=>4};
            sprite=NoOoluthResidentArt.Sprite(resident);
            scenery.AddActor(sprite);
        }
        var a=new CityActor{Sprite=sprite,Pose=CityStand(at,Foot)};cityActors.Add(a);return a;
    }
    void BeginCityArrival()
    {
        StopMovement();arts.CancelContext();if(veil.Active)veil.Toggle();cartography.HideForCinematic(true);
        cityActors.Clear();cityFocus=Foot;
        if(currentClimate==NoOoluthWeather.Climate.Storm)
        {
            var next=astronomy.Forecast().First(p=>p.Climate==NoOoluthWeather.Climate.Calm);
            astronomy=new NoOoluthAstronomy(next.StartHour,0);NativeProfile.NoOoluth.RememberAstronomy(astronomy.Hour,astronomy.Seconds);BeginScriptedSeasonDay();
            if(!ApplyClimate(NoOoluthWeather.Climate.Calm))throw new InvalidOperationException("Appui de la cité incompatible avec l’accalmie.");
        }
        var origin=Foot;var toward=(ChiefStand-origin).Normalized();if(toward==Vector2.Zero)toward=Vector2.Right;
        var normal=toward.Orthogonal();
        NewCityActor(0,origin);NewCityActor(1,origin-toward*48+normal*35,"thomas");NewCityActor(2,origin-toward*52-normal*34,"mina");
        NewCityActor(3,origin+toward*155+normal*65);NewCityActor(4,ChiefStand);
        NewCityActor(5,ChiefStand+new Vector2(90,45));NewCityActor(6,ChiefStand+new Vector2(155,-31));NewCityActor(7,ChiefStand+new Vector2(-85,85));
        if(cityDialog==null)
        {
            cityDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(cityDialog);cityDialog.Hide();
            cityDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceCitySpeech();cityDialog.AcceptEvent();}};
            cityBlack=new ColorRect{Color=Colors.Transparent,Size=GetViewportRect().Size,ZIndex=110,MouseFilter=Control.MouseFilterEnum.Ignore};hud.AddChild(cityBlack);cityBlack.Hide();
        }
        SetCityPhase(CityPhase.WalkIn);
        for(int i=0;i<3;i++)CityPlan(i,cityActors[i].Pose.Foot+toward*100);
        foreach(var a in cityActors)RenderCityActor(a,false);
    }
    void SetCityPhase(CityPhase phase){cityPhase=phase;cityTime=0;if(CityFilm)GD.Print("CITY_FILM_PHASE "+phase);}
    void CityPlan(int id,Vector2 target,float speed=145)
    {
        var a=cityActors[id];a.Route.Clear();a.Speed=speed;
        var desired=CityStand(target,a.Pose.Foot);
        var route=terrain.Path(a.Pose,desired.Foot);
        if(route.Length==0&&a.Pose.Foot.DistanceTo(desired.Foot)>3)
        {
            // Search nearby reachable appuis deterministically rather than
            // illegally moving a character through the painted buildings.
            for(int r=1;r<=5&&route.Length==0;r++)for(int j=0;j<12&&route.Length==0;j++)
            {
                var point=desired.Foot+Vector2.Right.Rotated(j*Mathf.Tau/12)*r*20;
                if(terrain.Can(point,NoOoluthTerrain.Ground))route=terrain.Path(a.Pose,point);
            }
        }
        foreach(var mark in route)a.Route.Enqueue(mark);
    }
    bool CityMoved(int id,float dt)
    {
        var a=cityActors[id];var before=a.Pose.Foot;float budget=a.Speed*dt;
        while(budget>0&&a.Route.TryPeek(out var mark))
        {
            float distance=a.Pose.Foot.DistanceTo(mark.Foot);
            if(distance<.01f){a.Route.Dequeue();continue;}
            if(!terrain.Segment(a.Pose,a.Pose.Foot.MoveToward(mark.Foot,budget),out var next,1.3f)){a.Route.Clear();break;}
            a.Pose=next;budget-=Math.Min(distance,budget);
            if(a.Pose.Foot.DistanceTo(mark.Foot)<.02f)a.Route.Dequeue();
        }
        var motion=a.Pose.Foot-before;if(motion.LengthSquared()>.001f){a.Stride+=motion.Length();CityFace(a,motion);}
        return motion.LengthSquared()>.001f;
    }
    void CityFace(CityActor a,Vector2 d){if(d.LengthSquared()>.01f){a.Row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi)];a.Flip=d.X<0;}}
    void RenderCityActor(CityActor a,bool walking)
    {
        ExplorationCharsets.Place(a.Sprite,a.Pose.Foot,Cell,a.Row,ExplorationCharsets.Frame(a.Stride,walking),a.Flip);
        a.Sprite.Modulate=scenery.Tint(a.Pose.Foot);a.Sprite.ZIndex=NoOoluthScenery.ActorDepth(a.Pose);
    }
    string CityName(int speaker)=>speaker switch{0=>NativeProfile.DisplayName,1=>"Satyr",2=>"Mina",3=>"Habitant",_=>"Chef de la ville"};
    void CitySpeak(CityPhase phase,(int Speaker,string Text)[] lines,CityPhase next)
    {SetCityPhase(phase);cityLines=lines;cityLine=cityPage=0;cityAfterDialogue=next;PresentCityLine();}
    void PresentCityLine()
    {
        var line=cityLines[cityLine];cityPages=NativeUi.Paginate(line.Text).ToArray();cityPage=0;
        var from=cityActors[line.Speaker].Pose.Foot;
        foreach(var a in cityActors.Take(5))if(a!=cityActors[line.Speaker])CityFace(a,from-a.Pose.Foot);
        CityShowPage();
    }
    void CityShowPage(){int speaker=cityLines[cityLine].Speaker;var portrait=speaker switch{0=>GD.Load<Texture2D>("res://assets/porteur-neutral.webp"),1=>GD.Load<Texture2D>("res://assets/thomas-neutral.webp"),2=>GD.Load<Texture2D>("res://assets/mina-neutral.webp"),3=>NoOoluthResidentArt.Portrait(5),_=>NoOoluthResidentArt.Portrait(7)};cityDialog!.Present(CityName(speaker),cityPages[cityPage],"E / Entrée · Continuer",portrait,false);cityDialog.Show();cityFilmWait=0;}
    void AdvanceCitySpeech()
    {
        if(cityDialog?.Visible!=true)return;
        if(++cityPage<cityPages.Length){CityShowPage();return;}
        if(++cityLine<cityLines.Length){PresentCityLine();return;}
        cityDialog.Hide();SetCityPhase(cityAfterDialogue);
        if(cityPhase==CityPhase.Escort)
        {
            CityPlan(3,ChiefStand+new Vector2(-110,12),170);
            CityPlan(0,ChiefStand+new Vector2(-50,90),170);
            CityPlan(1,ChiefStand+new Vector2(-112,105),160);
            CityPlan(2,ChiefStand+new Vector2(32,94),160);
        }
        if(cityPhase==CityPhase.Storm)
        {
            var storm=astronomy.Forecast().First(p=>p.Climate==NoOoluthWeather.Climate.Storm);
            astronomy=new NoOoluthAstronomy(storm.StartHour,0);NativeProfile.NoOoluth.RememberAstronomy(astronomy.Hour,astronomy.Seconds);BeginScriptedSeasonDay();
            if(regionalPreparing==null&&currentClimate!=NoOoluthWeather.Climate.Storm)QueueRegionalClimate(NoOoluthWeather.Climate.Storm);
        }
        if(cityPhase==CityPhase.Rush)
        {
            var door=NoOoluthHotelLayout.CityDoor;
            CityPlan(4,door,260);CityPlan(0,door+new Vector2(-25,20),240);
            CityPlan(1,door+new Vector2(-64,45),225);CityPlan(2,door+new Vector2(42,38),225);
            CityPlan(3,door+new Vector2(0,35),250);
        }
    }
    void CityInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.E or Key.Enter or Key.Space)AdvanceCitySpeech();
        else if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}&&cityDialog?.Visible==true)AdvanceCitySpeech();
        GetViewport().SetInputAsHandled();
    }
    void TickCityArrival(float dt)
    {
        cityTime+=dt;clock+=dt;
        if(cityPhase==CityPhase.Storm)PollRegionalPrewarm();
        bool[] moving=cityActors.Select((_,i)=>CityMoved(i,dt)).ToArray();
        pose=cityActors[0].Pose;cityFocus=pose.Foot+new Vector2(60,-55);
        if(cityPhase is CityPhase.Welcome or CityPhase.ChiefOutside or CityPhase.Warning)
            cityFocus=pose.Foot.Lerp(cityActors[cityPhase==CityPhase.Welcome?3:4].Pose.Foot,.40f);
        Layout(0,dt);
        for(int i=0;i<cityActors.Count;i++)RenderCityActor(cityActors[i],moving[i]);
        bool Settled(params int[] ids)=>ids.All(i=>cityActors[i].Route.Count==0);
        switch(cityPhase)
        {
            case CityPhase.WalkIn when Settled(0,1,2)&&cityTime>.9f:
                SetCityPhase(CityPhase.GuideApproach);CityPlan(3,pose.Foot+new Vector2(78,-24));break;
            case CityPhase.GuideApproach when Settled(3)&&cityTime>.65f:
                CitySpeak(CityPhase.Welcome,CityWelcome,CityPhase.Escort);break;
            case CityPhase.Escort when Settled(0,1,2,3)&&cityTime>1.0f:
                CitySpeak(CityPhase.ChiefOutside,CityQuestions,CityPhase.Storm);
                if(regionalPreparing==null&&currentClimate!=NoOoluthWeather.Climate.Storm)QueueRegionalClimate(NoOoluthWeather.Climate.Storm);
                break;
            case CityPhase.Storm when currentClimate==NoOoluthWeather.Climate.Storm&&cityTime>1.3f:
                foreach(int i in new[]{5,6,7})CityPlan(i,NoOoluthHotelLayout.CityDoor+new Vector2((i-6)*48,65),240);
                CitySpeak(CityPhase.Warning,[(4,"Suivez-moi ! Nous continuerons cette conversation à l’intérieur.")],CityPhase.Rush);break;
            case CityPhase.Rush:
                for(int i=3;i<cityActors.Count;i++)if(cityActors[i].Pose.Foot.DistanceTo(NoOoluthHotelLayout.CityDoor)<75&&cityActors[i].Route.Count==0)cityActors[i].Sprite.Hide();
                if(Settled(0,1,2,4)&&cityTime>.8f){SetCityPhase(CityPhase.Blackout);cityBlack!.Show();}
                break;
            case CityPhase.Blackout:
                cityBlack!.Color=new Color(0,0,0,Mathf.Clamp(cityTime/.65f,0,1));
                if(cityTime>.75f)
                {
                    if(Foot.DistanceTo(NoOoluthHotelLayout.CityDoor)>100)throw new InvalidOperationException("Le groupe n’a pas atteint l’hôtel.");
                    foreach(var a in cityActors.Skip(1))a.Sprite.QueueFree();cityActors.Clear();cityPhase=CityPhase.None;
                    NativeProfile.NoOoluth.RememberCityArrival(1);UpdateProgress(false);Checkpoint();
                    cityBlack.Hide();EnterHotel(0,new Vector2(829,432));
                    break;
                }
                break;
        }
    }
    void DetachCityActorsForWeather()
    {if(CityActive)foreach(var a in cityActors.Skip(1))if(a.Sprite.GetParent() is {} parent)parent.RemoveChild(a.Sprite);}
    void ReattachCityActorsForWeather()
    {if(CityActive)foreach(var a in cityActors.Skip(1))if(a.Sprite.GetParent()==null)scenery.AddActor(a.Sprite);}

    // CLI-only guide: same state machine, legal movement and dialogues as player.
    // The smoke uses virtual steps; the film waits in real time for readability.
    float cityFilmWait;
    bool cityFilmHotelWalk,cityFilmDreamWalk;
    void BeginCityFilmPreview()
    {
        NativeProfile.NoOoluth.FinishOpening();SyncStoryBarriers(terrain);
        pose=CityStand(new Vector2(7920,8210),terrain.Arrival);focus=Foot;UpdateProgress(false);Layout(0,0);
        BeginCityArrival();
    }
    void AdvanceCityFilm(float dt)
    {
        if(!CityFilm)return;cityFilmWait+=dt;
        if(CityActive)
        {if(cityDialog?.Visible==true&&cityFilmWait>=1.15f+cityPages[cityPage].Length*.012f){AdvanceCitySpeech();cityFilmWait=0;}return;}
        if(DreamActive)
        {
            if(dreamBattle!=null)
            {
                if(dreamBattle.DreamBattleDialoguing&&cityFilmWait>=2.6f){dreamBattle.RevealDreamProof();dreamBattle.AdvanceDreamProof(0);cityFilmWait=0;}
                if(dreamBattle.DreamBattleEnded){if(cityFilmWait>2.8f){dreamBattle._UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});cityFilmWait=0;}}
                else if(!dreamBattle.DreamBattleDialoguing)cityFilmWait=0;
            }
            else if(dreamClosingDialog?.Visible==true&&cityFilmWait>2.6f){AdvanceDreamClosingDialogue();cityFilmWait=0;}
            else if(!cityFilmDreamWalk&&dreamMap is {DuelFinished:false}&&cityFilmWait>2.4f){cityFilmDreamWalk=true;var click=dreamMap!.GetGlobalTransformWithCanvas()*(MinaDreamMap.EyeFoot-new Vector2(0,110));dreamMap.InputEvent(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=click});cityFilmWait=0;}
            return;
        }
        if(WakeActive){if(wakeDialog?.Visible==true&&cityFilmWait>=2.6f){AdvanceWakeDialogue();cityFilmWait=0;}return;}
        if(NativeProfile.NoOoluth.MinaDreamWakeFinished&&cityFilmWait>3.0f){GD.Print("NOOOLUTH_CITY_FILM_COMPLETE");GetTree().Quit();return;}
        if(!HotelActive)return;
        if(HotelTalking)
        {
            if(hotelSleepChoice){if(cityFilmWait>1.8f){AcceptHotelSleep();cityFilmWait=0;}}
            else if(cityFilmWait>1.15f+hotelPages[hotelPage].Length*.012f){AdvanceHotelSpeech();cityFilmWait=0;}
            return;
        }
        if(!HotelSleeping&&NativeProfile.NoOoluth.CityArrivalStep==2&&!cityFilmHotelWalk&&cityFilmWait>1.2f)
        {
            cityFilmHotelWalk=true;var p=hotel!.GetGlobalTransformWithCanvas()*new Vector2(438,214);
            hotel.InputEvent(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=p});cityFilmWait=0;
        }
    }
    async void VerifyCityArrival()
    {
        try
        {
            BeginCityFilmPreview();
            var framesByResident=new Dictionary<int,HashSet<int>>();
            for(int i=0;i<5000&&CityActive;i++)
            {
                TickCityArrival(.08f);
                for(int actor=3;actor<cityActors.Count;actor++)
                {
                    if(cityActors[actor].Sprite.Texture is AtlasTexture atlas&&atlas.Region.Position.X>0)
                    {
                        if(!framesByResident.TryGetValue(actor,out var steps))framesByResident[actor]=steps=[];
                        steps.Add((int)atlas.Region.Position.X/128);
                    }
                }
                if(cityDialog?.Visible==true)AdvanceCitySpeech();
                if(cityPhase==CityPhase.Storm&&i%20==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            if(CityActive||!HotelActive||!HotelTalking||hotelResident!=7||currentClimate!=NoOoluthWeather.Climate.Storm||
                astronomy.Current!=NoOoluthWeather.Climate.Storm||NativeProfile.NoOoluth.CityArrivalStep!=1)
                throw new Exception("Le chef n’a pas abrité les héros pendant le véritable orage.");
            while(HotelTalking)AdvanceHotelSpeech();
            if(NativeProfile.NoOoluth.CityArrivalStep!=2||NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).CityArrivalStep!=2||Party().Length!=3)
                throw new Exception("Le récit de la cité ne se termine pas correctement.");
            if(!new[]{3,4}.All(id=>framesByResident.TryGetValue(id,out var steps)&&steps.Count>=4))throw new Exception("Le guide ou le chef se déplace sans cycle de marche complet.");
            GD.Print($"NOOOLUTH_CITY_NPC_WALK_OK : guide {framesByResident[3].Count} frames, chef {framesByResident[4].Count} frames.");
            GD.Print("NOOOLUTH_CITY_ARRIVAL_OK : accueil, escorte, orage astronomique, hôtel, dialogue et reprise.");
            // The common actual entry point continues through the innkeeper,
            // not a direct dream shortcut.
            hotel!.VerifyTalkAt(0,currentClimate,()=>HotelTalking);
            for(int i=0;i<80&&HotelTalking&&!hotelSleepChoice;i++)AdvanceHotelSpeech();
            if(!hotelSleepChoice)throw new Exception("Le parcours de la cité ne conduit pas au choix de nuit.");
            AcceptHotelSleep();
            for(int i=0;i<1200&&!DreamActive;i++)hotel.Tick(.06f,currentClimate,false);
            if(!DreamActive||dreamMap==null||!NativeProfile.NoOoluth.HotelDreamPending)throw new Exception("Le parcours de la cité ne conduit pas au rêve.");
            for(int i=0;i<30;i++)dreamMap.Tick(.06f,false);
            var click=dreamMap.GetGlobalTransformWithCanvas()*(MinaDreamMap.EyeFoot-new Vector2(0,110));
            dreamMap.InputEvent(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=click});
            for(int i=0;i<400&&dreamBattle==null;i++)dreamMap.Tick(.06f,false);
            if(dreamBattle==null)throw new Exception("L’Œil n’est pas accessible à Mina.");
            for(int i=0;i<800&&!dreamBattle.DreamBattleEnded;i++)dreamBattle.AdvanceDreamProof(.08f);
            if(!dreamBattle.DreamBattleEnded)throw new Exception("Le duel ne se conclut pas.");
            dreamBattle._UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            for(int i=0;i<4&&dreamBattle!=null;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(!dreamMap!.DuelFinished||!NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).MinaDreamDuelFinished)
                throw new Exception("Le retour du duel n’est pas persistant.");
            await VerifyWakeFlow();
            if(CurrentCityObjective!="Rejoindre le laboratoire de Moteno"||Party().Length!=3||currentClimate!=NoOoluthWeather.Climate.Calm||astronomy.Current!=NoOoluthWeather.Climate.Calm)throw new Exception("La quête principale ne reprend pas.");
            VerifyRepeatHotelRest();
            GD.Print("NOOOLUTH_CITY_DREAM_CONTINUOUS_OK : arrivée, nuit, défaite, réveil et quête dans le même parcours.");GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
