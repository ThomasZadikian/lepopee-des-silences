using Godot;
using Gallery=NoOoluthProgress.Gallery;
using Station=NoOoluthProgress.Station;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal static void VerifyGalleryGround(NoOoluthTerrain map,string state)
    {
        CheckClimate(TemporaryCrossingOpen(map,"traversee-storm-1")== (state=="storm"),"Bois pris au piège / "+state);
        foreach(var (mark,at,_) in GallerySites)
        {
            if(mark==Gallery.Drift&&state!="storm")continue;
            CheckClimate(map.Can(at)&&map.Segment(GroundAt(at),at+Vector2.Right*16,out _,2),
                "Fil inaccessible "+mark+" / "+state);
        }
        var plate=WindSites.Single(s=>s.Mark==Station.Plate).At;
        var shelter=NoOoluthShelters.At(NoOoluthShelters.All.Single(s=>s.Id=="abri-massif-3"),map);
        CheckClimate(map.Path(GroundAt(OutlookAt),shelter).Length>0&&map.Path(GroundAt(OutlookAt),plate).Length>0&&
            map.Path(GroundAt(plate),StepsAt).Length>0,"Retour du Flanc est ou abri inaccessible / "+state);
    }
    async Task VerifyGalleries()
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
            CheckClimate(groveDialog!=null&&groveChoices.Length>option,"Choix des relevés absent "+option+" / "+Foot);
            groveDialog!.Choices.GetChild<Button>(option).EmitSignal(Button.SignalName.Pressed);
        }
        void Reload()
        {
            var tmp=Directory.CreateTempSubdirectory("iw-gallery-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),79)
                    ??throw new Exception("Écriture des relevés impossible");
                var save=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot
                    ??throw new Exception("Lecture des relevés impossible");
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(save.NoOoluth);
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
            }
            finally{tmp.Delete(true);}
        }
        void FinishReading()
        {
            for(int i=0;i<8&&groveChoices.Length==1;i++)Pick();
            CheckClimate(!GroveBusy,"Lecture du fil bloquée");
        }
        void Office(string expected)
        {
            Visit(NoOoluthLabLocation.DoorFoot);EnterLab(0,NoOoluthLabLayout.Entry);
            lab!.VerifyInteract("office",currentClimate,()=>LabTalking);
            CheckClimate(comparingGalleries&&!stationReport&&labSpeaker=="Moteno"&&galleryPlan!.Visible&&
                string.Join(" ",labPages).Contains(expected)&&!CityNotes.HasFlag(Gallery.Compared),"Réponse au bureau "+expected);
            while(LabTalking)AdvanceLabDialog();
            CheckClimate(CityNotes.HasFlag(Gallery.Compared)&&galleryPlan==null,"Plan non remis");
            LeaveLab();
        }
        CheckClimate(!new NoOoluthProgress().ReadGallery(Gallery.Mooring)&&
            !NativeProfile.NoOoluth.ReadGallery(Gallery.Compared),"Dessin prématuré");
        Visit(MooringAt);Press();FinishReading();
        CheckClimate(CityNotes==Gallery.Mooring&&!GalleryExposed(Gallery.Drift),"Amarre ou saison invalide");
        notebook.VerifyGalleryPage(false,false);
        CheckClimate(ApplyClimate(Sky.Storm),"Crue aux Pilotis");
        TestWalk(WinchAt);TestWalk(new(12080,6175.5f));TestWalk(DriftAt);Click(Foot);FinishReading();
        CheckClimate(CityNotes.HasFlag(Gallery.Drift)&&galleryInk[Gallery.Drift].Visible,"Bois oubliés");
        TestWalk(new(11775.5f,5724.5f));TestWalk(OutlookAt);
        Press();Pick(2);Pick(0);Press(Key.Escape);
        CheckClimate(!CityNotes.HasFlag(Gallery.Outlook)&&CanExplore,"Mauvaise ligne validée");
        Click(Foot);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var view=groveDialog!.GetNode<Control>("VuePlongeante");
        CheckClimate(view.GetRect().End.Y<NativeUi.ConversationFrame.Position.Y&&groveChoices.Length==4&&
            groveDialog.Choices.GetCombinedMinimumSize().X<=NativeUi.ConversationChoices(NativeUi.ConversationFrame).Size.X,
            "Vue ou choix hors cadre");
        Press(Key.Right);Press(Key.Enter);FinishReading();
        CheckClimate(CityNotes.HasFlag(Gallery.Outlook)&&!NativeProfile.NoOoluth.CanTraceGalleries,"Relevé de hauteur manquant");
        Reload();
        CheckClimate(ApplyClimate(Sky.Calm)&&!GalleryExposed(Gallery.Drift)&&CityNotes.HasFlag(Gallery.Drift),"Dessin perdu au reflux");
        TestWalk(WindSites.Single(s=>s.Mark==Station.Plate).At);TestWalk(StepsAt);Press();FinishReading();
        Click(galleryInk[Gallery.Steps].Position);CheckClimate(GroveBusy,"Marche visible non cliquable");FinishReading();
        CheckClimate(NativeProfile.NoOoluth.CanTraceGalleries&&!StationFixed,"Retour par les Cent Marches");
        notebook.VerifyGalleryPage(true,false);
        Office("se tait");Reload();
        var p=NativeProfile.NoOoluth;
        CheckClimate(p.GalleryNotes.HasFlag(Gallery.Compared)&&!p.ReadGallery(Gallery.Compared)&&!StationReported,"Doublon des galeries");
        var save=p.Export();
        CheckClimate(!NoOoluthProgress.Valid(save with{Events=save.Events!.Select(e=>e.Id=="low-galleries"?
            e with{Step=e.Step&~(int)Gallery.Drift}:e).ToArray()}),"Dessin validé sans bois");
        p.SurveySite(NoOoluthProgress.Survey.Fossil);
        notebook.VerifyGalleryPage(true,true);
        Reset();p=NativeProfile.NoOoluth;
        p.ReadStation(Station.EastFirst);p.ReadStation(Station.Plate);p.ReadStation(Station.Lift);p.ReadStation(Station.Repaired);
        p.ReadGallery(Gallery.Outlook);p.ReadGallery(Gallery.Drift);p.ReadGallery(Gallery.Mooring);
        CheckClimate(StationFixed&&p.CanTraceGalleries&&!CityNotes.HasFlag(Gallery.Steps),"Retour par la plaque");
        Office("chante");Reload();
        CheckClimate(!StationReported&&CityNotes.HasFlag(Gallery.Compared),"Relevé du poste consommé au bureau");
        Reset();pose=origin;focus=Foot;
        CheckClimate(ApplyClimate(Sky.Drought),"Retour de la crue");
        GD.Print("NOOOLUTH_GALLERIES_OK");
    }
}
internal sealed partial class ExplorerNotebook
{
    internal void VerifyGalleryPage(bool sketch,bool compared)
    {
        Open();((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        void Press(string name)=>journal.GetNode<Button>(name).EmitSignal(Button.SignalName.Pressed);
        Press("Expeditions");
        if(fieldNote==FieldNote.Sea)Press("OtherExpedition");
        var drawing=journal.GetNodeOrNull<TextureRect>("TownSketch");
        if(fieldNote!=FieldNote.Galleries||sketch!=(drawing?.Texture!=null)||
            compared!=(journal.GetNodeOrNull<Button>("TraceGalleries")!=null))throw new Exception("État du dessin des galeries");
        var labels=journal.GetChildren().OfType<Label>().Where(l=>l.Position.X==114).OrderBy(l=>l.Position.Y).ToArray();
        for(int i=0;i<labels.Length;i++)
            if(labels[i].Position.Y+labels[i].GetMinimumSize().Y>(i+1<labels.Length?labels[i+1].Position.Y:751))
                throw new Exception("Débordement sur le carnet : "+labels[i].Text);
        if(compared)
        {
            Press("TraceGalleries");
            if(drawing!.GetChild<Control>(0).Visible)throw new Exception("Tracé impossible à masquer");
            Press("TraceGalleries");Press("OtherExpedition");
            if(fieldNote!=FieldNote.Sea)throw new Exception("Première expédition perdue");
            Press("OtherExpedition");
        }
        Press("BackToTrails");motion?.Kill();FinishClose();
    }
}
