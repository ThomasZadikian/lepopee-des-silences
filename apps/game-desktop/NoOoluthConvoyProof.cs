using Godot;
using Convoy=NoOoluthProgress.Convoy;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal static void VerifyConvoyGround(NoOoluthTerrain map,string state)
    {
        foreach(var (mark,at,_) in ConvoySites)
        {
            CheckClimate(ConvoyRoute(map,mark)==(state=="dark"),"Convoi hors saison "+state);
            if(state!="dark")continue;
            CheckClimate(map.Can(at)&&map.Segment(GroundAt(at),at+Vector2.Right*16,out _,2),
                "Observation inaccessible "+mark);
            if(mark==Convoy.Wings)continue;
            for(int i=0;i<=40;i++)
            {
                var point=at+SwimAt(mark,i/40f);
                CheckClimate(map.Can(point),"Sillage hors du passage "+point);
            }
        }
    }
    async Task VerifyConvoy()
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
            var tmp=Directory.CreateTempSubdirectory("iw-convoy-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),710)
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
        var oldFacts=climateDiscoveries.ToArray();
        CheckClimate(!new NoOoluthProgress().ObserveConvoy(Convoy.Wings)&&!ConvoyOutside,"Convoi avant briefing ou hors saison");
        CheckClimate(ApplyClimate(Sky.Darkness),"Obscurité inaccessible");
        Visit(new(14389,8166));TestWalk(WakeAt);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        CheckClimate(convoys[Convoy.Wake].Visible&&convoys[Convoy.Wake].GetChildCount()==3,"Famille absente");
        Press();FinishReading();Reload();
        CheckClimate(NativeProfile.NoOoluth.ConvoyNotes==Convoy.Wake,"Perte des sillages");
        CheckClimate(ReadQuests().Single(q=>q.Id=="convoy").State==QuestState.InProgress,"Le convoi doit être en cours en Obscurité");
        notebook.VerifyConvoyPage(false,false);
        TestWalk(new(14400,7400));TestWalk(new(13738,6736));TestWalk(CleftAt);
        Click(Foot);Pick(0);Press(Key.Escape);
        CheckClimate(NativeProfile.NoOoluth.ConvoyNotes==Convoy.Wake&&!GroveBusy,"Fuite récompensée");
        Press();Pick(0);Pick();FinishReading();
        CheckClimate(NativeProfile.NoOoluth.ConvoyNotes.HasFlag(Convoy.Cleft),"Attente sans effet");
        TestWalk(new(10694,6673));TestWalk(new(10005,6652));TestWalk(WingsAt);Press();FinishReading();
        var p=NativeProfile.NoOoluth;
        CheckClimate(p.ConvoyKnown&&!p.RecognizedYoung&&wingTrail.Any(m=>m.Visible),"Sortie haute absente");
        CheckClimate(!p.ObserveConvoy(Convoy.Wake),"Sillages répétés");
        notebook.VerifyConvoyPage(true,false);
        Visit(origin.Foot);CheckClimate(ApplyClimate(Sky.Calm),"Retour du jour");
        Reload();Layout(0,0);
        CheckClimate(!ConvoyOutside&&convoys.Values.All(n=>!n.Visible)&&NativeProfile.NoOoluth.ConvoyKnown,"Convoi après la nuit");
        CheckClimate(ReadQuests().Single(q=>q.Id=="convoy").State==QuestState.Waiting,"Le convoi doit attendre la prochaine Obscurité.");
        CheckClimate(ApplyClimate(Sky.Darkness),"Deuxième nuit");
        Visit(BasinAt(36,720));TestWalk(BasinEnds[0][0]);
        for(int i=0;i<55&&(basinMask&1)==0;i++)Tick(.06f,false,i%5==0);
        TestWalk(BasinAt(864,408));
        CheckClimate(ObserveBasin()&&NativeProfile.NoOoluth.RecognizedYoung&&basinNotice.Contains("Mina"),"Petits non reconnus");
        CheckClimate(ReadQuests().Single(q=>q.Id=="convoy").State==QuestState.Complete,"Le convoi reconnu doit être terminé.");
        GD.Print("QUEST_REGISTER_CONVOY_OK");
        var xp=inventory.Experience.Export();
        Reload();
        CheckClimate(ObserveBasin()&&Leds.GameEngine.Application.Progression.JourneyExperience.Equivalent(
            xp,inventory.Experience.Export()),"XP de la pouponnière répétée");
        p=NativeProfile.NoOoluth;
        p.SurveySite(NoOoluthProgress.Survey.Fossil);p.ReadGallery(NoOoluthProgress.Gallery.Mooring);
        notebook.VerifyConvoyPage(true,true);
        var saved=p.Export();
        CheckClimate(!NoOoluthProgress.Valid(saved with{Events=saved.Events!.Select(e=>e.Id=="newt-convoy"?
            e with{Step=3}:e).ToArray()}),"Relevé incomplet accepté");
        var reverse=NoOoluthProgress.Restore(before);
        reverse.RememberObservation("basin-night-nursery");
        reverse.ObserveConvoy(Convoy.Wings);reverse.ObserveConvoy(Convoy.Cleft);reverse.ObserveConvoy(Convoy.Wake);
        CheckClimate(NoOoluthProgress.Restore(reverse.Export()).RecognizedYoung,"Ancienne pouponnière oubliée");
        CheckClimate(NoOoluthFlutter.Pulse(.21f)>.9f&&NoOoluthFlutter.Pulse(.91f)>.9f&&
            NoOoluthFlutter.Pulse(2.15f)>.9f&&NoOoluthFlutter.Pulse(3.2f)==0,"Pulsations");
        climateDiscoveries.Clear();climateDiscoveries.UnionWith(oldFacts);
        Reset();pose=origin;focus=Foot;basinNoticeTimer=0;
        CheckClimate(ApplyClimate(Sky.Drought),"Retour du convoi");
        GD.Print("NOOOLUTH_CONVOY_OK");
    }
}
internal sealed partial class ExplorerNotebook
{
    internal void VerifyConvoyPage(bool complete,bool both)
    {
        Open();((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        void Press(string name)=>journal.GetNode<Button>(name).EmitSignal(Button.SignalName.Pressed);
        Press("Expeditions");
        if(fieldNote!=FieldNote.Convoy||complete!=(journal.GetNodeOrNull<TextureRect>("ConvoySketch")?.Texture!=null)||
            both!=journal.GetNode<Label>("ConvoyReading").Text.Contains("Mina"))throw new Exception("Page du convoi incohérente");
        VerifyExpeditionLeftLayout();
        if(both)
            foreach(var next in new[]{FieldNote.Sea,FieldNote.Galleries,FieldNote.Convoy})
            {
                Press("OtherExpedition");
                if(fieldNote!=next)throw new Exception("Expédition perdue "+next);
                VerifyExpeditionLeftLayout();
            }
        Press("BackToTrails");motion?.Kill();FinishClose();
    }
}
