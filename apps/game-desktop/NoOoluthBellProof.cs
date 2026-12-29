using Godot;
using Bell=NoOoluthProgress.Bell;

internal sealed partial class ExplorerNotebook
{
    internal void VerifyBellNotes()
    {
        Open();
        if(!IsOpen)throw new Exception("Le carnet ne s’ouvre pas aux Pilotis.");
        ((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        foreach(string name in new[]{"CalfNotes","ShoreNotes","SurveyNotes","GroveNotes","BellNotes"})
        {
            var button=journal.GetNode<Button>(name);
            if(button.GetCombinedMinimumSize().X>97||button.Position.X+button.Size.X>636)
                throw new Exception($"Cinq pistes trop larges {name} {button.Text} {button.Position} {button.Size} {button.GetCombinedMinimumSize()}");
            button.EmitSignal(Button.SignalName.Pressed);
        }
        if(fieldNote!=FieldNote.Bell||journal.GetNode<TextureRect>("BellSketch").Texture==null)
            throw new Exception("Planche des Pilotis absente");
        journal.GetNode<Button>("BellNotes").EmitSignal(Button.SignalName.Pressed);
        motion?.Kill();FinishClose();
    }
}

public partial class NoOoluth
{
    internal static void VerifyBellGround(NoOoluthTerrain map,string state)
    {
        foreach(var (mark,at,level,_) in BellSites)
            CheckClimate(map.Can(at,level)&&map.Segment(new(at,level),at+Vector2.Right*16,out _,2),
                "Fil inaccessible "+mark+" / "+state);
        foreach(var (a,b) in new[]{(Bell.Striker,Bell.Weaver),(Bell.Below,Bell.Above)})
        {
            void Walk(Bell from,Bell to)
            {
                var start=BellSites.Single(s=>s.Mark==from);
                var end=BellSites.Single(s=>s.Mark==to);
                var path=map.Path(new(start.At,start.Level),end.At);
                CheckClimate(path.Length>0&&path[^1].Height==end.Level&&path[^1].Foot.DistanceTo(end.At)<2,
                    $"Trajet des Pilotis impossible {from} → {to} / {state}");
            }
            Walk(a,b);Walk(b,a);
        }
    }

    async Task VerifyBell()
    {
        var before=NativeProfile.NoOoluth.Export();var bag=inventory.Export();var origin=pose;
        int mp=inventory.ManaFor("mina");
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
            CheckClimate(groveDialog!=null&&groveChoices.Length>option,"Choix des Pilotis absent "+option+" / "+Foot);
            groveDialog!.Choices.GetChild<Button>(option).EmitSignal(Button.SignalName.Pressed);
        }
        void Reload()
        {
            var tmp=Directory.CreateTempSubdirectory("iw-bell-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),76)
                    ??throw new Exception("Écriture des Pilotis impossible");
                var save=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot
                    ??throw new Exception("Lecture des Pilotis impossible");
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(save.NoOoluth);
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
            }
            finally{tmp.Delete(true);}
        }
        static Vector2 Site(Bell mark)=>BellSites.Single(s=>s.Mark==mark).At;
        void Continue()
        {
            for(int i=0;i<6&&groveChoices.Length==1;i++)Pick();
        }
        void WaitForKnocks(Bell site)
        {
            CheckClimate(afterBell!=null&&ringing==site&&!CanExplore,"Appel absent "+site+" à "+Foot+" / "+Height);
            var foot=Foot;int beats=0;
            for(int i=0;i<50&&afterBell!=null;i++)
            {
                beats|=1<<beatIndex;
                Tick(.06f,false,i%4==0);
            }
            CheckClimate(beats==7&&afterBell==null&&groveDialog!=null&&Foot==foot,"Trois coups incomplets");
        }
        void Read(Bell mark)
        {
            TestWalk(Site(mark));Press();WaitForKnocks(mark);Continue();
            CheckClimate(Heard.HasFlag(mark),"Indice manquant "+mark);
        }
        CheckClimate(!new NoOoluthProgress().Hear(Bell.Striker)&&!NativeProfile.NoOoluth.Hear(Bell.Held),"Indices prématurés");
        CheckClimate(!NoOoluthProgress.Valid(before with{Events=[..before.Events!,new("roots-bell",NoOoluthProgress.EventScope.Regional,1,true)]}),
            "Réponse incomplète acceptée");
        Visit(WinchAt);CheckClimate(arts.SelectOwner("mina"),"Télékinésie absente");
        Press();WaitForKnocks(Bell.Weaver);Continue();
        CheckClimate(Heard==(Bell.Held|Bell.Weaver)&&inventory.ManaFor("mina")==mp-10&&!HasPin,"Le battant ou son coût");
        Reload();
        NativeProfile.NoOoluth.Hear(Bell.Striker|Bell.Below|Bell.Above);
        Press();Pick();Continue();
        CheckClimate(HasPin&&inventory.ManaFor("mina")==mp-10,"Contrepoids ou second prélèvement");
        Reset();
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Accalmie impossible aux racines");
        Visit(PostAt);
        bool mute=AudioServer.IsBusMute(0);
        AudioServer.SetBusMute(0,true);
        try
        {
            Tick(.01f,false);
            CheckClimate(ringing==Bell.Striker&&CanExplore&&Heard==0,"Appel ambiant bloquant");
            Click(PostAt);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            WaitForKnocks(Bell.Striker);Continue();Pick(1);Continue();
        }
        finally{AudioServer.SetBusMute(0,mute);}
        TestWalk(WinchAt);Press();Pick(1);WaitForKnocks(Bell.Weaver);Continue();
        CheckClimate(Heard.HasFlag(Bell.Fled)&&!Heard.HasFlag(Bell.Weaver),"Fuite sans trace");
        Reload();Press();WaitForKnocks(Bell.Weaver);Continue();
        TestWalk(PostAt);Read(Bell.Terrace);Read(Bell.Below);
        CheckClimate(Height==NoOoluthTerrain.Ground&&!Heard.HasFlag(Bell.Above)&&!HasPin,"Confusion des étages");
        TestWalk(Site(Bell.Above));
        CheckClimate(Height==NoOoluthTerrain.Upper&&veil.Toggle(),"Voile sur le tablier");
        Press();WaitForKnocks(Bell.Above);Continue();veil.Toggle();
        CheckClimate(Heard.HasFlag(NoOoluthProgress.Answer|Bell.Fibres)&&!HasPin,"Indice du Voile ou panier forcé");
        Reload();Read(Bell.Ravine);
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Darkness),"Nuit au ravin");
        TestWalk(Site(Bell.Above));TestWalk(Site(Bell.Below));TestWalk(Site(Bell.Terrace));TestWalk(PostAt);
        Press();Pick(1);CheckClimate(!HasPin,"Panier pris malgré le refus");
        Press();Pick();Continue();Reload();
        CheckClimate(HasPin&&inventory.Count(NativePrologueInventory.PinKey)==1&&inventory.ManaFor("mina")==mp&&
            inventory.Collect(NativePrologueInventory.MaintenanceSite)==null,"Double récompense ou coût manuel");
        var p=NativeProfile.NoOoluth;
        p.TraceCalf(NoOoluthProgress.Track.Roof);p.SurveySite(NoOoluthProgress.Survey.Fossil);
        p.CopyShore(NoOoluthProgress.Trace.Bark,inventory);p.ObserveGrove(NoOoluthProgress.Grove.Pollen);
        Layout(0,0);notebook.VerifyBellNotes();
        Reset();pose=origin;focus=Foot;
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought),"Retour des Pilotis");
        GD.Print("NOOOLUTH_BELL_OK");
    }
}
