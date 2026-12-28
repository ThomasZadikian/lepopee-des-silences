using Godot;

public partial class NoOoluth
{
    // Fossil masks sample the untouched painted plate, with one silhouette
    // per bone; projected dorsal mass is not its walking collision footprint.
    static Vector2 FossilAt(float x,float y)=>BasinAt(610+x/2,400+y/2);
    void VerifyDryFossilDepth()
    {
        var sector=terrain.PlayableSectors.Single(s=>s.Id==BasinId);
        CheckClimate(sector.Cuts.Length==30&&sector.Cuts.All(c=>c.Layer==10&&c.Height==NoOoluthTerrain.Ground),"Squelette : masques osseux indépendants");
        // Real test locations where the hero's chest intersects the same
        // central rib on either side of the projected ground contact.
        var contact=FossilAt(875,406);
        var rib=sector.Cuts.Single(c=>(sector.Origin+c.Anchor).DistanceTo(contact)<1);
        var behind=FossilAt(720,185);var front=FossilAt(880,435);
        int depth=NoOoluthScenery.CutDepth(rib,sector.Origin);
        foreach(var at in new[]{behind,front})
        {
            CheckClimate(terrain.Can(at)&&Geometry2D.IsPointInPolygon(at-sector.Origin+new Vector2(0,-38),rib.Poly),"Squelette : point de pose ou intersection de silhouette manquant");
            TestWalk(at);
        }
        CheckClimate(NoOoluthScenery.ActorDepth(GroundAt(behind))<depth&&depth<NoOoluthScenery.ActorDepth(GroundAt(front)),"Squelette : ordre derrière/devant la même côte");
        CheckClimate(sector.Obstructs(contact,NoOoluthTerrain.Ground),"Squelette : appui physique de la côte absent");
        foreach(var gap in new[]{FossilAt(790,275),FossilAt(915,265),FossilAt(220,401),FossilAt(336,327)})
            CheckClimate(sector.Cuts.All(c=>!Geometry2D.IsPointInPolygon(gap-sector.Origin,c.Poly)),"Squelette : un trou de la silhouette a reçu du fond");
        GD.Print("NOOOLUTH_BASIN_FOSSIL_DEPTH_OK : silhouettes ajourées, contact solide, parcours arrière et avant, ordre de profondeur de la même côte.");
    }
    // Actual viewport samples, developer-only and write-denied by the native archive.
    async void CaptureBasinSamples(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);SetProcess(false);
            Vector2 west=BasinAt(36,720);
            pose=GroundAt(west);Layout(0,0);
            async Task Capture(string name)
            {
                for(int i=0;i<8;i++){Tick(.04f,false);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                using var image=GetViewport().GetTexture().GetImage();
                if(image.IsEmpty()||image.SavePng(Path.Combine(directory,name+".png"))!=Error.Ok)
                    throw new IOException("Capture du bassin impossible "+name);
                GD.Print("NOOOLUTH_BASIN_CAPTURE_OK "+name);
            }
            foreach(var next in Enum.GetValues<NoOoluthWeather.Climate>())
            {
                CheckClimate(ApplyClimate(next),"Capture climat indisponible "+next);
                var d=terrain.PlayableSectors.Single(s=>s.Id==BasinId).Discoveries.First();
                TestWalk(d.At);focus=Foot;Layout(0,0);await Capture(ClimateKey(next));
                if(next==NoOoluthWeather.Climate.Drought)
                {
                    foreach(var (label,at) in new[]{("ossements-derriere",FossilAt(720,185)),("ossements-devant",FossilAt(880,435))})
                    {TestWalk(at);focus=Foot;Layout(0,0);await Capture(label);}
                }
                TestWalk(west);
            }
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Darkness),"Capture de nuit indisponible");
            TestWalk(BasinEnds[0][0]);
            for(int i=0;i<50&&(basinMask&1)==0;i++)Tick(.06f,false,i%5==0);
            TestWalk(BasinAt(648,462));focus=Foot;Layout(0,0);await Capture("feuilles");
            TestWalk(BasinAt(864,408));focus=Foot;Layout(0,0);await Capture("pouponniere");
            cartography.OpenMap();await Capture("carte");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Captures du bassin : "+ex);GetTree().Quit(1);}
    }

    // Campaign scene, its actual pathfinder, actual weather switch and archive
    // reload, not the standalone GDScript playground. Only starting feet are fixtures.
    void BasinProofSave(string stage)
    {
        var source=connected?NativePrologueTravel.DestinationNoOoluth(Foot,campArrival):
            NativePrologueTravel.ContinueCompletedCorridor(NoOoluthSaveProof.CompletedFixture(),Foot)!;
        var progress=NativeProfile.NoOoluth;
        progress.FinishOpening();progress.EnterRegion("marsh",Height);
        var saved=source with{NoOoluth=progress.Export(),X=Foot.X,Y=Foot.Y};
        string root=Path.Combine(Path.GetTempPath(),"iw-basin-"+Guid.NewGuid().ToString("N"));
        try
        {
            var archive=new NativeSaveArchive(root);
            CheckClimate(archive.WriteAutomatic(saved,4500)&&archive.CreateManual(saved,4500)!=null,"Archive du bassin");
            var actual=archive.Manual(1).Entry!.Snapshot;
            CheckClimate(NoOoluthProgress.Equivalent(saved.NoOoluth,actual.NoOoluth)&&actual.X==saved.X&&actual.Y==saved.Y,"Reprise du bassin");
            var resume=NativePrologueTravel.PrepareResume(actual);
            CheckClimate(resume!=null,"Sauvegarde du bassin illisible au titre");
            NativeProfile.Resume=resume;NativePrologueTravel.SetStage(GetTree(),stage);
            if(GetTree().ChangeSceneToFile(NativeProfile.NoOoluthScene)!=Error.Ok)throw new Exception("Reprise scène du bassin impossible");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    void VerifyBasin(string stage="")
    {
        try
        {
            var west=BasinAt(36,720);var north=BasinAt(1028,55);
            if(stage=="noooluth-basin-resume-dry")
            {
                CheckClimate(connected&&NativeProfile.NoOoluth.HizumiMissing&&currentClimate==NoOoluthWeather.Climate.Drought&&pendingClimate==NoOoluthWeather.Climate.Storm&&Foot.DistanceTo(BasinAt(842,652))<2,"Reprise exacte dans la cuvette sèche");
                var before=Foot;
                CheckClimate(pendingClimate==NoOoluthWeather.Climate.Storm&&Foot==before&&basinRetreat.Length>0,"Crue conservée après reprise, repli réel");
                CheckClimate(terrain.PlayableSectors.Single(s=>s.Id=="basin").ClimateKey=="dry"&&terrain.PlayableSectors.Single(s=>s.Id=="crags-2").ClimateKey=="storm","La crue se produit hors du bassin occupé.");
                _UnhandledInput(new InputEventKey{Keycode=Key.E,PhysicalKeycode=Key.E,Pressed=true});
                CheckClimate(path.Count>0,"Repli E indisponible via le clavier natif");
                for(int i=0;i<2000&&pendingClimate!=null;i++)Tick(.06f,false,i%12==0);
                CheckClimate(currentClimate==NoOoluthWeather.Climate.Storm&&pendingClimate==null&&Foot.DistanceTo(before)>30&&terrain.Can(Foot,Height),"La crue doit arriver après la marche");
                GD.Print("NOOOLUTH_BASIN_EVACUATION_RELOAD_OK");
                TestWalk(west);CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Darkness),"Accès obscurité");
                var picked=BasinAt(648,462);
                CheckClimate(!terrain.Can(picked)&&Go(picked),"Le clic sur les feuilles fermées doit rejoindre un seuil");
                for(int i=0;i<2500&&(Foot.DistanceTo(picked)>3||path.Count>0||basinQueued>=0);i++)Tick(.06f,false,i%12==0);
                CheckClimate((basinMask&1)!=0&&Foot.DistanceTo(picked)<4&&terrain.Can(BasinAt(648,462))&&cartography.RouteAccess("basin-night-channel-0")==NoOoluthCartography.Access.Temporary,"Ouverture nocturne et carte synchronisées");
                TestWalk(BasinAt(864,408));CheckClimate(ObserveBasin()&&climateDiscoveries.Contains("basin-night-nursery"),"Observation de la pouponnière");
                CheckClimate(inventory.LastGains.Count==3&&inventory.LastGains.All(g=>g.Owner!="character.mane"&&g.Amount==40),
                    "Les présents seuls reçoivent le secret nocturne.");
                BasinProofSave("noooluth-basin-resume-night");return;
            }
            if(stage=="noooluth-basin-resume-night")
            {
                CheckClimate(connected&&NativeProfile.NoOoluth.HizumiMissing&&currentClimate==NoOoluthWeather.Climate.Darkness&&
                    (basinMask&1)!=0&&Foot.DistanceTo(BasinAt(864,408))<2&&terrain.Can(Foot)&&climateDiscoveries.Contains("basin-night-nursery"),"Nuit restaurée sur un appui temporaire avec son observation");
                CheckClimate(cartography.RouteAccess("basin-night-channel-0")==NoOoluthCartography.Access.Temporary,"Carte nocturne restaurée");
                var xpBeforeReturn=inventory.Experience.Export();
                CheckClimate(xpBeforeReturn!=null&&xpBeforeReturn.Receipts.Contains("find/basin-night-nursery")&&
                    ObserveBasin()&&Leds.GameEngine.Application.Progression.JourneyExperience.Equivalent(
                        xpBeforeReturn,inventory.Experience.Export()),"Secret dupliqué après rechargement.");
                GD.Print("BASIN_XP_RESUME_OK");
                TestWalk(west);TestWalk(north);TestWalk(BasinEnds[1][0]);
                for(int i=0;i<50&&(basinMask&2)==0;i++)Tick(.06f,false,i%5==0);
                CheckClimate((basinMask&2)!=0&&cartography.RouteAccess("basin-night-channel-1")==NoOoluthCartography.Access.Temporary,"Passage des noctuelles et carte");
                TestWalk(BasinAt(1138,316));CheckClimate(ObserveBasin()&&climateDiscoveries.Contains("basin-night-moths"),"Halte des noctuelles");
                TestWalk(BasinEnds[1][1]);TestWalk(BasinEnds[1][0]);TestWalk(west);
                CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm)&&NativeProfile.NoOoluth.BasinNightMask==0&&climateDiscoveries.Contains("basin-night-nursery"),"Fin de nuit : rétraction des appuis, connaissance durable");
                CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Darkness)&&basinMask==0&&!terrain.Can(BasinAt(648,462)),"Nouvelle nuit, nouvelles ouvertures");
                GD.Print("NOOOLUTH_BASIN_NIGHT_RELOAD_OK");GetTree().Quit();return;
            }
            for(int i=0;i<4;i++)
            {
                var t=regionalRegistry.Load("dark",i);
                CheckClimate(t.Can(west)&&t.Can(north)&&t.Path(GroundAt(west),north).Length>0,"Les deux seuils subsistent la nuit "+i);
                for(int gate=0;gate<2;gate++)
                {
                    var r=t.Routes.Single(r=>r.Id=="basin-night-channel-"+gate);
                    bool open=(i&(1<<gate))!=0;
                    CheckClimate((r.State==NoOoluthCartography.Access.Temporary)==open,"Masque et route commune "+i+"/"+gate);
                    if(!open)continue;
                    for(int j=1;j<r.Points.Length;j++)CheckClimate(t.Segment(GroundAt(r.Points[j-1]),r.Points[j],out _,1)&&t.Segment(GroundAt(r.Points[j]),r.Points[j-1],out _,1),"Appui nocturne interrompu");
                    var a=BasinEnds[gate][0];var b=BasinEnds[gate][1];
                    CheckClimate(t.Path(GroundAt(a),b).Length>0&&t.Path(GroundAt(b),a).Length>0,"Les frondes sont traversables dans les deux sens");
                }
            }
            GD.Print("NOOOLUTH_BASIN_FOUR_NIGHT_MASKS_OK");
            // Reproduce the exact route used by the full-world traversal: its
            // default stand position must join the northern throat, not just
            // the two threshold anchors in isolation.
            var calmTerrain=regionalRegistry.Load("calm");
            var basin=calmTerrain.PlayableSectors.Single(s=>s.Id==BasinId);
            pose=GroundAt(Stand(basin));Layout(0,0);
            var exit=new Vector2(4321,6003);
            CheckClimate(basin.Exact(new Vector2(3285.0857f,6813.0864f),Height)&&terrain.Can(new Vector2(3285.0857f,6813.0864f)),"Faux pixel interdit sur la rive ouest");
            TestWalk(exit);TestWalk(Stand(basin));
            TestWalk(west);GD.Print("NOOOLUTH_BASIN_STAND_ROUTE_OK");
            pose=GroundAt(west);Layout(0,0);
            foreach(var next in Enum.GetValues<NoOoluthWeather.Climate>())
            {
                CheckClimate(ApplyClimate(next),"Bassin : climat indisponible sur la rive "+next);
                foreach(var site in ShoreSites.Where(s=>!s.Loose||next==NoOoluthWeather.Climate.Drought))
                    CheckClimate(terrain.Can(site.At),$"Relevé inaccessible {site.Label} {next}");
                TestWalk(north);TestWalk(west);
                var anchor=terrain.PlayableSectors.Single(s=>s.Id==BasinId).Discoveries.First();
                TestWalk(anchor.At);CheckClimate(ObserveBasin(),"Observation indisponible "+anchor.Id);
                if(next==NoOoluthWeather.Climate.Drought)VerifyDryFossilDepth();
                else CheckClimate(terrain.PlayableSectors.Single(s=>s.Id==BasinId).Cuts.Length==0,"Squelette visible hors de la sécheresse "+next);
                TestWalk(west);
            }
            GD.Print("NOOOLUTH_BASIN_SIX_STATES_OK");
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought),"Sécheresse");TestWalk(BasinAt(842,652));
            CheckClimate(!ApplyClimate(NoOoluthWeather.Climate.Storm)&&pendingClimate!=null,"Crue différée au fond du bassin");
            CheckClimate(terrain.PlayableSectors.Single(s=>s.Id=="basin").ClimateKey=="dry"&&terrain.PlayableSectors.Single(s=>s.Id=="crags-2").ClimateKey=="storm"&&NativeProfile.NoOoluth.Export().PendingClimate=="storm","État mixte réellement rendu et sauvegardé.");
            BasinProofSave("noooluth-basin-resume-dry");
        }
        catch(Exception ex){GD.PushError("Bassin suspendu : "+ex);GetTree().Quit(1);}
    }
}
