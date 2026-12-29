using Godot;
using Study=NoOoluthProgress.FieldStudy;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal static void VerifyWaysideGround(NoOoluthTerrain map,string state)
    {
        foreach(var (site,at,_) in Waysides)
        {
            var sector=map.Region(at);
            CheckClimate(map.Can(at)&&map.Segment(GroundAt(at),at+Vector2.Right*55,out _,2)&&
                map.Segment(GroundAt(at),at+Vector2.Left*55,out _,2),"Bord inaccessible "+site+" / "+state);
            foreach(var c in map.Connections.Where(c=>c.From==sector.Id||c.To==sector.Id))
                CheckClimate(map.Path(GroundAt(c.From==sector.Id?c.Start:c.End),at).Length>0,
                    "Approche inaccessible "+site+" / "+state);
        }
    }
    async Task VerifyWaysides()
    {
        foreach(var piece in Enum.GetValues<FieldPiece>())
        {
            var texture=FieldArt.Texture(piece);
            CheckClimate(texture.GetWidth()>32&&texture.GetHeight()>32,"Découpe invalide "+piece);
        }
        CheckClimate(shoreArt.Count==ShoreSites.Length&&shoreArt.Values.All(n=>n.GetParent()==world)&&
            nestArt.GetParent()==world&&snoutArt.GetParent()==world,"Indices du rivage hors du monde");
        GD.Print("NOOOLUTH_FIELD_ART_OK "+Enum.GetValues<FieldPiece>().Length);
        var before=NativeProfile.NoOoluth.Export();var bag=inventory.Export();var origin=pose;
        var facts=climateDiscoveries.ToArray();var sky=currentClimate;
        int herbs=inventory.Count(ClearingEncounter.HerbKey),mana=inventory.ManaFor("mina");
        var xp=inventory.Experience.Export();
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
            CheckClimate(groveDialog!=null&&groveChoices.Length>option,"Choix absent "+option+" / "+Foot);
            groveDialog!.Choices.GetChild<Button>(option).EmitSignal(Button.SignalName.Pressed);
        }
        void Finish()
        {
            CheckClimate(GroveBusy,"Aucun dialogue à "+Foot);
            for(int i=0;i<8&&groveChoices.Length==1;i++)Pick();
            CheckClimate(!GroveBusy,"Dialogue encore ouvert à "+Foot);
        }
        void Reload()
        {
            var tmp=Directory.CreateTempSubdirectory("iw-field-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),712)
                    ??throw new Exception("Écriture des croquis impossible");
                var save=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot
                    ??throw new Exception("Lecture des croquis impossible");
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(save.NoOoluth);
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
            }
            finally{tmp.Delete(true);}
        }
        CheckClimate(!new NoOoluthProgress().RecordStudy(Study.Chalk)&&!new NoOoluthProgress().RecordStudy(Study.Gauge),
            "Croquis avant Moteno");
        Visit(new(7715,8188));TestWalk(SlabAt);Press();Finish();
        CheckClimate(!CacheEmpty,"Dalle ouverte de face");
        TestWalk(SlabAt+Vector2.Right*75);
        Click(SlabAt);Pick(1);CheckClimate(!CacheEmpty,"Réserve attribuée malgré le refus");
        Press();Pick();Finish();Reload();Press();Finish();
        CheckClimate(CacheEmpty&&inventory.Count(ClearingEncounter.HerbKey)==herbs+1&&
            inventory.Items.Any(i=>i.Origin?.RoomName=="Les Lanternes"),"Réserve absente ou répétée");
        var picked=inventory.Export();
        var used=NativePrologueInventory.Restore(picked with{Pickups=picked.Pickups.Select(
            p=>p.Site==NativePrologueInventory.LamplighterCache?p with{Consumed=true}:p).ToArray()});
        CheckClimate(used.Collected(NativePrologueInventory.LamplighterCache)&&
            used.Count(ClearingEncounter.HerbKey)==herbs&&used.Collect(NativePrologueInventory.LamplighterCache)==null,
            "Niche réalimentée après consommation");
        Visit(new(2885,5228));TestWalk(PumpAt+Vector2.Right*72);Click(PumpAt);Pick();Pick(0);Pick();
        CheckClimate(pumpLeverDown&&!GaugeRead,"Mauvaise encoche récompensée");
        var quest=ReadQuests().Single(q=>q.Id=="pump");
        CheckClimate(quest.Open&&quest.Objective.Contains("encoches"),"La pompe doit être suivie avant sa résolution");
        inventory.Quests.Select(quest.Id,ReadQuests());
        Press(Key.Escape);CheckClimate(!pumpLeverDown&&!GaugeRead&&!GroveBusy,"Levier bloqué");
        Press();Pick();Pick(1);Finish();Reload();
        CheckClimate(GaugeRead&&inventory.ManaFor("mina")==mana,"Jauge à la main");
        CheckClimate(ReadQuests().Single(q=>q.Id=="pump").State==QuestState.Complete&&inventory.Quests.IsFollowed("pump")&&
            inventory.Quests.EffectiveActive(ReadQuests())==QuestTracking.Main,"Suivi persistant et retrait de la quête terminée");
        notebook.VerifyQuestPage("pump");
        GD.Print("QUEST_REGISTER_PUMP_OK");
        CheckClimate(ApplyClimate(Sky.Transition),"Transition des Vannes");Press();Finish();
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Visit(new(10685,788));TestWalk(ChalkAt);Press();Finish();
        CheckClimate(NativeProfile.NoOoluth.Studies==Study.Gauge,"Relevé de face");
        TestWalk(ChalkAt+Vector2.Right*74);Click(ChalkAt+new Vector2(0,-204));Finish();Reload();
        notebook.VerifyStudiesPage(false);
        TestWalk(PollenAt);TestWalk(LeafAt+Vector2.Left*72);Press();Finish();Reload();
        CheckClimate(NativeProfile.NoOoluth.Studies==(Study.Gauge|NoOoluthProgress.LeafPair)&&
            NativeProfile.NoOoluth.Folds==0,"Croquis ou gestes des Membranes");
        notebook.VerifyStudiesPage(true);
        var saved=NativeProfile.NoOoluth.Export();
        CheckClimate(!NoOoluthProgress.Valid(saved with{Events=saved.Events!.Select(e=>e.Id=="keepers-fieldbook"?
            e with{Step=1}:e).ToArray()}),"Croquis incomplet accepté");
        CheckClimate(Leds.GameEngine.Application.Progression.JourneyExperience.Equivalent(xp,inventory.Experience.Export()),"XP de trajet inattendue");
        Reset();
        inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(bag with{Mana=0,
            Companions=bag.Companions!.Select(c=>c with{Mana=0}).ToArray()});
        Visit(PumpAt);Press();Pick();Pick(1);Finish();
        Visit(SlabAt+Vector2.Left*60);Press();Pick();Finish();
        CheckClimate(CacheEmpty&&GaugeRead&&inventory.Mana==0&&inventory.ManaFor("mina")==0,"Détours sans PM");
        Reset();Visit(LeafAt);Click(LeafAt);Finish();Visit(ChalkAt+Vector2.Left*58);Press();Finish();
        CheckClimate(NativeProfile.NoOoluth.Studies==NoOoluthProgress.LeafPair,"Ordre inverse du dessin");
        Visit(PumpAt+Vector2.Right*148);
        CheckClimate(arts.SelectOwner("mina"),"Télékinésie indisponible");
        Press();Finish();Reload();Visit(PumpAt);Press();Finish();
        CheckClimate(GaugeRead&&inventory.ManaFor("mina")==mana-10,"Coût de la jauge");
        Visit(SlabAt+Vector2.Right*152);
        CheckClimate(veil.Toggle(),"Voile indisponible aux Lanternes");
        Press();Pick();Finish();veil.Toggle();
        CheckClimate(CacheEmpty&&inventory.Count(ClearingEncounter.HerbKey)==herbs+1,"Coches à distance");
        climateDiscoveries.Clear();climateDiscoveries.UnionWith(facts);
        Reset();Visit(origin.Foot);CheckClimate(ApplyClimate(sky),"Retour des études");
        GD.Print("NOOOLUTH_WAYSIDES_OK : dalle, flotteur, feuille, carnet et reprise.");
    }
}

internal sealed partial class ExplorerNotebook
{
    internal void VerifyStudiesPage(bool complete)
    {
        Open();((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        void Press(string name)=>journal.GetNode<Button>(name).EmitSignal(Button.SignalName.Pressed);
        Press("Expeditions");
        for(int i=0;i<4&&fieldNote!=FieldNote.Studies;i++)Press("OtherExpedition");
        if(fieldNote!=FieldNote.Studies||journal.GetNodeOrNull<Control>("GaugeDrawing")==null||
            journal.GetNodeOrNull<Control>("LeafDrawing")==null||
            journal.GetNode<Label>("LeafReading").Text.Contains("nervure")!=complete)
            throw new Exception("Croquis de voyage incomplet");
        Press("BackToTrails");motion?.Kill();FinishClose();
    }
}
