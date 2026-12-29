using Godot;
using Station=NoOoluthProgress.Station;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal static void VerifyStationGround(NoOoluthTerrain map,string state)
    {
        foreach(var (mark,at,_) in WindSites)
            CheckClimate(map.Can(at)&&map.Segment(GroundAt(at),at+Vector2.Right*16,out _,2),
                "Appui du massif inaccessible "+mark+" / "+state);
        var post=WindSites.Single(s=>s.Mark==Station.Repaired).At;
        var shelter=NoOoluthShelters.At(NoOoluthShelters.All.Single(s=>s.Id=="abri-massif-3"),map);
        CheckClimate(map.Path(GroundAt(post),shelter).Length>0&&map.Path(GroundAt(shelter),post).Length>0,
            "Retour du poste impossible / "+state);
    }
    async Task VerifyStation()
    {
        var before=NativeProfile.NoOoluth.Export();var bag=inventory.Export();var origin=pose;
        void Reset()
        {
            NativeProfile.NoOoluth=NoOoluthProgress.Restore(before);
            inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(bag);
        }
        void Visit(Vector2 at){pose=GroundAt(at);focus=at;UpdateProgress(false);Layout(0,0);}
        void Press(Key key=Key.E)=>_UnhandledInput(new InputEventKey{Keycode=key,Pressed=true});
        void Click(Vector2 at)=>_UnhandledInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=world.GetGlobalTransformWithCanvas()*at});
        void Pick(int option=0)
        {
            CheckClimate(groveDialog!=null&&groveChoices.Length>option,"Choix du poste absent "+option+" / "+Foot);
            groveDialog!.Choices.GetChild<Button>(option).EmitSignal(Button.SignalName.Pressed);
        }
        void Reload()
        {
            var tmp=Directory.CreateTempSubdirectory("iw-station-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),77)
                    ??throw new Exception("Écriture du poste impossible");
                var save=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot
                    ??throw new Exception("Lecture du poste impossible");
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(save.NoOoluth);
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
            }
            finally{tmp.Delete(true);}
        }
        static Vector2 Site(Station mark)=>WindSites.Single(s=>s.Mark==mark).At;
        void Continue()
        {
            for(int i=0;i<8&&groveChoices.Length==1;i++)Pick();
        }
        void Report(string expected)
        {
            Visit(NoOoluthLabLocation.DoorFoot);
            EnterLab(0,NoOoluthLabLayout.Entry);
            lab!.VerifyInteract("moteno",currentClimate,()=>LabTalking);
            CheckClimate(stationReport&&!labBriefing&&!StationReported&&string.Join(" ",labPages).Contains(expected),
                "Moteno a perdu le premier versant "+expected+" / "+WindNotes);
            while(LabTalking)AdvanceLabDialog();
            CheckClimate(StationReported,"Relevé non remis");
            LabInteract("moteno");
            CheckClimate(!stationReport&&!labBriefing&&LabTalking,"Relevé présenté deux fois");
            while(LabTalking)AdvanceLabDialog();
            LeaveLab();
        }

        CheckClimate(!new NoOoluthProgress().ReadStation(Station.Plate)&&!StationFixed&&
            !NativeProfile.NoOoluth.ReadStation(Station.Repaired)&&!NativeProfile.NoOoluth.ReadStation(Station.Reported),
            "Poste actif avant le briefing ou sans observation");
        CheckClimate(!NoOoluthProgress.Valid(before with{Events=[..before.Events!,new("massif-station",NoOoluthProgress.EventScope.Regional,3,false)]}),
            "Deux premiers versants acceptés");
        var plate=Site(Station.Plate);var post=Site(Station.Repaired);
        var shelter=NoOoluthShelters.At(NoOoluthShelters.All.Single(h=>h.Id=="abri-massif-3"),terrain);
        Visit(shelter);Press();
        CheckClimate(restUi!.Visible&&!GroveBusy,"L’abri a perdu son usage initial");Press(Key.Escape);
        TestWalk(post);Press();Continue();
        CheckClimate(!StationFixed,"Réparation sans indice");
        TestWalk(Site(Station.Lift));Click(Foot);Continue();
        TestWalk(plate);Press();Pick(1);
        CheckClimate(stationFacing==1&&!CanExplore,"Cadrage du flanc est");Pick();
        TestWalk(post);Press();Pick(0);
        CheckClimate(!StationFixed&&!clearNote,"Mauvaise fente récompensée");
        Pick();Pick(1);Continue();
        CheckClimate(StationFixed&&clearNote&&WindNotes.HasFlag(Station.EastFirst)&&!WindNotes.HasFlag(Station.Fissure),
            "Impossible de réparer depuis l’est");
        Reload();Report("par l’est");
        Reset();
        Visit(plate);Click(plate);Pick(0);Press(Key.Escape);
        CheckClimate(stationFacing==0&&CanExplore,"Cadrage encore actif après Échap");
        TestWalk(Site(Station.Fissure));CheckClimate(veil.Toggle(),"Voile indisponible");
        Press();Continue();veil.Toggle();
        CheckClimate(WindNotes.HasFlag(Station.WestFirst|Station.Veil|Station.Fissure),"Tirage d’air ou versant perdu");
        Reload();
        var rift=regionalRegistry.Traversals.Passages.Single(p=>p.Id=="dry-2");
        TestWalk(rift.Points[^1]);RefreshClimateMap();
        CheckClimate(LocalReadings().Any(t=>t.Contains(rift.Name)&&t.Contains("Ouvert")),"Faille ouverte absente du relevé");
        TestWalk(plate);TestWalk(post);Press();Pick(1);Continue();
        CheckClimate(StationFixed&&!WindNotes.HasFlag(Station.Lift),"Impossible de réparer depuis l’ouest");
        TestWalk(Site(Station.Breath));Press();Continue();Layout(0,0);
        CheckClimate(scenery.Ecology.QuietAtTuff,"Souffle des Cuirassés oublié");
        TestWalk(shelter);
        CheckClimate(ApplyClimate(Sky.Darkness),"Changement de saison au Flanc est");
        RefreshClimateMap();
        var report=LocalReadings();
        CheckClimate(report.Any(t=>t.Contains(rift.Name)&&t.Contains("Fermé"))&&
            regionalRegistry.Traversals.Passages.Where(p=>!knownClimateRoutes.Contains(p.RouteId)).All(p=>!report.Any(t=>t.Contains(p.Name))),
            "Relevé périmé ou passage inconnu révélé");
        var forecast=UpcomingSeasons();var snapshot=NativeProfile.NoOoluth.Export();int count=knownClimateRoutes.Count;
        Press();Pick();
        for(int i=0;i<report.Length;i++)
        {
            CheckClimate(groveChoices.Length==(i+1==report.Length?1:2),"Pagination du relevé "+i+" / "+report.Length);
            Pick();
        }
        CheckClimate(!GroveBusy,"Fin de lecture non rendue");
        CheckClimate(forecast.SequenceEqual(UpcomingSeasons())&&forecast.Length==7,"Calendrier modifié");
        CheckClimate(NoOoluthProgress.Equivalent(snapshot,NativeProfile.NoOoluth.Export())&&knownClimateRoutes.Count==count,
            "Une simple lecture a modifié la carte ou la progression");
        GD.Print($"NOOOLUTH_LOCAL_READING_OK {report.Length} passages, calendrier intact");
        Press();Pick(1);CheckClimate(restUi.Visible,"Repos inaccessible après réparation");Press(Key.Escape);
        Reload();Report("par l’ouest");Reload();
        CheckClimate(StationReported&&StationFixed,"Relevé perdu après sauvegarde");
        Visit(WingStart);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        CheckClimate(wingTrail.Count==5&&wingTrail.All(m=>m.Visible),"Piste des ailes absente");
        var p=NativeProfile.NoOoluth;
        p.TraceCalf(NoOoluthProgress.Track.Roof);p.SurveySite(NoOoluthProgress.Survey.Fossil);
        p.CopyShore(NoOoluthProgress.Trace.Bark,inventory);p.ObserveGrove(NoOoluthProgress.Grove.Pollen);p.Hear(NoOoluthProgress.Bell.Striker);
        Layout(0,0);notebook.VerifyStationNotes();
        Reset();pose=origin;focus=Foot;
        CheckClimate(ApplyClimate(Sky.Drought),"Retour du poste");
        Layout(0,0);CheckClimate(wingTrail.All(m=>!m.Visible),"Papillons visibles hors saison");
        GD.Print("NOOOLUTH_STATION_OK");
    }
}

internal sealed partial class ExplorerNotebook
{
    internal void VerifyStationNotes()
    {
        Open();
        if(!IsOpen)throw new Exception("Le carnet ne s’ouvre pas au poste.");
        ((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        foreach(string name in new[]{"CalfNotes","ShoreNotes","SurveyNotes","GroveNotes","BellNotes","StationNotes"})
        {
            var button=journal.GetNode<Button>(name);
            if(button.GetCombinedMinimumSize().X>80||button.Position.X+button.Size.X>636)
                throw new Exception($"Six pistes trop larges {name} {button.Text} {button.Position} {button.Size} {button.GetCombinedMinimumSize()}");
            button.EmitSignal(Button.SignalName.Pressed);
        }
        if(fieldNote!=FieldNote.Station||journal.GetNode<TextureRect>("StationSketch").Texture==null)
            throw new Exception("Planche du massif absente");
        journal.GetNode<Button>("StationNotes").EmitSignal(Button.SignalName.Pressed);
        motion?.Kill();FinishClose();
    }
}
