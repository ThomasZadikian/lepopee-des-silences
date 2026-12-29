using Godot;

// Natural barriers in the first narrative section, independent of the
// astronomical state. The terrain remains reusable for free-world diagnostics.
internal static class NoOoluthStoryBarriers
{
    internal static readonly Rect2 SleepingBody=new(1000,7350,800,195);
    internal static readonly Rect2 IvyBody=new(3120,7470,650,110);
    internal static readonly Vector2 SleeperFoot=new(1400,7540), SleeperApproach=new(1400,7650);
    internal static readonly Vector2 IvyFoot=new(3450,7600);
    internal const string SleeperAtlas="res://assets/noooluth-ecology/species/cuirasses-tuf.webp";
    internal const string IvyPlant="res://assets/noooluth/props/forest-red-organism.webp";
    internal const string IvyRoots="res://assets/noooluth/props/forest-roots.webp";
    internal const string Message="Il ne semble pas vouloir se réveiller, ni bouger.";
    internal static bool Blocks(Vector2 at,NoOoluthTerrain terrain)=>
        (terrain.SleepingAnimalEnabled&&SleepingBody.HasPoint(at))||(terrain.StoryBarriersEnabled&&IvyBody.HasPoint(at));
    internal static bool IsClosedRoute(string id,NoOoluthTerrain terrain)=>id switch
    {"joint-t1-canopy-3"=>terrain.SleepingAnimalEnabled,"traversee-calm-1"=>terrain.StoryBarriersEnabled,_=>false};
    internal static bool SleeperHit(Vector2 at)=>new Rect2(SleeperFoot-new Vector2(414,400),new Vector2(828,410)).HasPoint(at);
    internal static bool IvyHit(Vector2 at)=>new Rect2(IvyFoot-new Vector2(250,280),new Vector2(500,290)).HasPoint(at);
    internal static void Apply(NoOoluthTerrain terrain,bool enabled,bool labBriefed=false)
    {
        terrain.StoryBarriersEnabled=enabled;
        terrain.SleepingAnimalEnabled=enabled&&!labBriefed;
    }

    internal static void Verify(NoOoluthRegionalClimate registry)
    {
        foreach(var state in NoOoluthRegionalClimate.States)
        {
            var t=registry.Load(state);
            bool original=t.StoryBarriersEnabled,originalSleeper=t.SleepingAnimalEnabled;
            try
            {
                Apply(t,false);
                var northern=new Vector2(1400,7315);
                var southern=new Vector2(1400,7650);
                if(!t.Can(southern)||!t.Can(northern)||!t.Segment(new(southern,NoOoluthTerrain.Ground),northern,out _,1))
                    throw new InvalidOperationException("La jonction G3/T1 de référence doit exister : "+state);
                if(state=="calm"&&!t.Can(new Vector2(3472.85f,7508.4f)))
                    throw new InvalidOperationException("Le gué G4/bassin doit exister avant verrou narratif.");
                Apply(t,true);
                if(t.Can(SleeperFoot)||t.Segment(new(southern,NoOoluthTerrain.Ground),northern,out _,1)||
                    t.Segment(new(northern,NoOoluthTerrain.Ground),southern,out _,1)||t.Can(new Vector2(3472.85f,7508.4f)))
                    throw new InvalidOperationException("Un verrou narratif reste traversable : "+state);
                // Sweep the two entire seams, including the technical overlay
                // of the calm-only ford; no collision hole around either asset.
                for(int x=0;x<2600;x++)
                    if(t.Can(new Vector2(x,7400),NoOoluthTerrain.Ground)||t.Can(new Vector2(x,7400),NoOoluthTerrain.Upper))
                        throw new InvalidOperationException("Contournement nord G3 : "+state+" / "+x);
                for(int x=2800;x<5200;x++)
                    if(t.Can(new Vector2(x,7510),NoOoluthTerrain.Ground)||t.Can(new Vector2(x,7510),NoOoluthTerrain.Upper))
                        throw new InvalidOperationException("Contournement nord G4 : "+state+" / "+x);
                Apply(t,true,true);
                NoOoluth.CheckCalfGround(t,state);
                NoOoluth.VerifySurveyGround(t,state);
                NoOoluth.VerifyGroveGround(t,state);
                NoOoluth.VerifyWaysideGround(t,state);
                NoOoluth.VerifyBellGround(t,state);
                NoOoluth.VerifyStationGround(t,state);
                NoOoluth.VerifySeaGround(t,state);
                NoOoluth.VerifyGalleryGround(t,state);
                NoOoluth.VerifyConvoyGround(t,state);
                if(!t.Segment(new(southern,NoOoluthTerrain.Ground),northern,out _,1)||
                    !t.Segment(new(northern,NoOoluthTerrain.Ground),southern,out _,1)||
                    IsClosedRoute("joint-t1-canopy-3",t)||!IsClosedRoute("traversee-calm-1",t))
                    throw new InvalidOperationException("G3 doit être ouvert dans les deux sens après le laboratoire : "+state);
                for(int x=2800;x<5200;x++)
                    if(t.Can(new Vector2(x,7510),NoOoluthTerrain.Ground)||t.Can(new Vector2(x,7510),NoOoluthTerrain.Upper))
                        throw new InvalidOperationException("Contournement des ronces après le laboratoire : "+state+" / "+x);
                Apply(t,true);
                foreach(var c in t.Connections.Where(c=>c.From is "canopy" or "canopy-2" or "canopy-3" or "canopy-4" or "t2"||
                    c.To is "canopy" or "canopy-2" or "canopy-3" or "canopy-4" or "t2"))
                {
                    if(c.From=="t1"&&c.To=="canopy-3")continue;
                    if(!t.Segment(new(c.Start,NoOoluthTerrain.Ground),c.End,out _,1))
                        throw new InvalidOperationException("Le trajet vers la capitale doit rester ouvert : "+state+" / "+c.From+" → "+c.To);
                }
            }
            finally{t.StoryBarriersEnabled=original;t.SleepingAnimalEnabled=originalSleeper;}
        }
        GD.Print("NOOOLUTH_STORY_BARRIERS_OK : G3 et G4 fermés avant Moteno, G3 libre et G4 fermé après, dans les six climats.");
    }
}

public partial class NoOoluth
{
    NativeConversationOverlay? storyBarrierMessage;
    bool sleeperApproachPending;
    bool StoryBarrierMessageVisible=>storyBarrierMessage?.Visible==true;
    bool SleeperNear=>terrain.SleepingAnimalEnabled&&Height==NoOoluthTerrain.Ground&&
        Foot.DistanceTo(NoOoluthStoryBarriers.SleeperFoot)<210&&Foot.Y>=NoOoluthStoryBarriers.SleepingBody.End.Y-8;
    void SyncStoryBarriers(NoOoluthTerrain target)
    {
        var progress=NativeProfile.NoOoluth;
        NoOoluthStoryBarriers.Apply(target,progress.OpeningComplete,progress.CityLabBriefed);
        target.CityExitGuardsEnabled=progress.MinaDreamWakeFinished&&!progress.CityLabBriefed;
        if(!target.SleepingAnimalEnabled)sleeperApproachPending=false;
    }
    void BuildStoryBarrierUi()
    {
        storyBarrierMessage=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(storyBarrierMessage);storyBarrierMessage.Hide();
        storyBarrierMessage.AddChoice("Continuer",()=>storyBarrierMessage.Hide());
    }
    void ShowSleepingAnimal()
    {
        if(!CanExplore||!SleeperNear)return;
        sleeperApproachPending=false;StopMovement();arts.CancelContext();
        storyBarrierMessage!.Present("",NoOoluthStoryBarriers.Message,"",null,true);
        storyBarrierMessage.Show();
    }
    bool StoryBarrierClick(Vector2 at)
    {
        sleeperApproachPending=false;
        if(terrain.StoryBarriersEnabled&&NoOoluthStoryBarriers.IvyHit(at))return true; // deliberately no interaction
        if(!terrain.SleepingAnimalEnabled||!NoOoluthStoryBarriers.SleeperHit(at))return false;
        if(SleeperNear)ShowSleepingAnimal();
        else if(Go(NoOoluthStoryBarriers.SleeperApproach))sleeperApproachPending=true;
        return true;
    }
    void CheckSleepingApproach()
    {
        if(!sleeperApproachPending)return;
        if(SleeperNear){ShowSleepingAnimal();return;}
        if(path.Count==0)sleeperApproachPending=false;
    }
    async void VerifyStoryBarrierScene()
    {
        try
        {
            if(connected)throw new InvalidOperationException("Vérification isolée obligatoire.");
            NoOoluthStoryBarriers.Verify(regionalRegistry);
            NativeProfile.NoOoluth.FinishOpening();SyncStoryBarriers(terrain);
            var capture=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-story-gates-capture=",StringComparison.Ordinal))?.Split('=',2)[1];
            async Task Screenshot(string name)
            {
                if(capture==null)return;
                Directory.CreateDirectory(capture);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                using var image=GetViewport().GetTexture().GetImage();
                if(image.IsEmpty()||image.SavePng(Path.Combine(capture,name+".png"))!=Error.Ok)
                    throw new IOException("Capture de verrou impossible.");
            }
            pose=GroundAt(NoOoluthStoryBarriers.SleeperApproach);focus=Foot;StopMovement();UpdateProgress(false);RefreshClimateMap();Layout(0,0);
            CheckClimate(SleeperNear&&!terrain.Can(NoOoluthStoryBarriers.SleeperFoot),"Animal et collision à l'approche.");
            await Screenshot("animal-endormi");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            CheckClimate(StoryBarrierMessageVisible&&!CanExplore,"Observer au clavier doit ouvrir un message et bloquer la marche.");
            await Screenshot("animal-message");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape});
            CheckClimate(!StoryBarrierMessageVisible&&CanExplore,"Retour à l'exploration.");
            CheckClimate(StoryBarrierClick(NoOoluthStoryBarriers.SleeperFoot)&&StoryBarrierMessageVisible,"Clic sur l'animal.");
            storyBarrierMessage!.Hide();
            pose=terrain.RecoverPose(new(new Vector2(3483.995f,7708),NoOoluthTerrain.Ground),terrain.Arrival);
            focus=Foot;StopMovement();UpdateProgress(false);RefreshClimateMap();Layout(0,0);
            CheckClimate(StoryBarrierClick(NoOoluthStoryBarriers.IvyFoot)&&!StoryBarrierMessageVisible&&path.Count==0,
                "Le lierre ne doit déclencher aucune interaction.");
            CheckClimate(!terrain.Can(new Vector2(3472.85f,7508.4f))&&cartography.RouteAccess("traversee-calm-1")==NoOoluthCartography.Access.Closed,
                "Le gué reste fermé sur la carte et sur le terrain.");
            await Screenshot("lierre-rougeoyant");
            // Revisit a loaded chunk across the briefing. Both the sprite and
            // its independent shadow must vanish, not just the collider.
            pose=GroundAt(NoOoluthStoryBarriers.SleeperApproach);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
            bool VisibleProp(string name)=>scenery.Groups.SelectMany(g=>g.FindChildren(name,"Sprite2D",true,false)).OfType<Sprite2D>().Any(s=>s.Visible);
            CheckClimate(VisibleProp("CuirasseEndormi")&&VisibleProp("OmbreCuirasseEndormi"),"Animal et ombre avant le briefing.");
            var progress=NativeProfile.NoOoluth;progress.RememberCityArrival(2);progress.RememberHotelNight(true);progress.RememberMinaDreamDuel();progress.RememberMinaDreamWake();progress.RememberCityLabBriefing();
            SyncStoryBarriers(terrain);RefreshClimateMap();Layout(0,0);
            CheckClimate(!VisibleProp("CuirasseEndormi")&&!VisibleProp("OmbreCuirasseEndormi")&&!SleeperNear&&
                !StoryBarrierClick(NoOoluthStoryBarriers.SleeperFoot)&&!StoryBarrierMessageVisible&&
                cartography.RouteAccess("joint-t1-canopy-3")!=NoOoluthCartography.Access.Closed,"Animal retiré, carte et clic libérés après Moteno.");
            CheckClimate(Go(new Vector2(1400,7315)),"Le chemin de l’animal doit être praticable par clic.");
            for(int i=0;i<800&&path.Count>0;i++)Tick(.06f,false,false);
            CheckClimate(Foot.DistanceTo(new Vector2(1400,7315))<2,"Traversée réelle de l’ancienne collision.");
            focus=Foot;Layout(0,0);await Screenshot("passage-libere");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            CheckClimate(!StoryBarrierMessageVisible,"Pas de message sur le passage libéré.");
            Input.ParseInputEvent(new InputEventKey{Pressed=true,Keycode=Key.Down,PhysicalKeycode=Key.Down});Input.FlushBufferedEvents();
            try{for(int i=0;i<800&&Foot.Y<NoOoluthStoryBarriers.SleeperApproach.Y;i++)Tick(.02f,true,false);}
            finally{Input.ParseInputEvent(new InputEventKey{Pressed=false,Keycode=Key.Down,PhysicalKeycode=Key.Down});Input.FlushBufferedEvents();}
            CheckClimate(Foot.Y>=NoOoluthStoryBarriers.SleeperApproach.Y,"Retour au clavier de T1 vers G3.");
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Frost),"Le changement climatique doit conserver le passage ouvert.");
            CheckClimate(!terrain.SleepingAnimalEnabled&&!VisibleProp("CuirasseEndormi")&&!VisibleProp("OmbreCuirasseEndormi")&&terrain.StoryBarriersEnabled,"Animal réapparu après changement climatique.");
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Retour en accalmie impossible.");
            pose=terrain.RecoverPose(new(new Vector2(3483.995f,7708),NoOoluthTerrain.Ground),terrain.Arrival);focus=Foot;UpdateProgress(false);Layout(0,0);
            CheckClimate(VisibleProp("LierreRougeoyant")&&!terrain.Can(new Vector2(3472.85f,7508.4f))&&cartography.RouteAccess("traversee-calm-1")==NoOoluthCartography.Access.Closed,"Les ronces sont maintenues visuellement et physiquement.");
            GD.Print("NOOOLUTH_STORY_BARRIERS_SCENE_OK : retour libre au clavier et à la souris, ronces maintenues, climat et carte.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Vérification des verrous narratifs : "+ex);GetTree().Quit(1);}
    }

}
