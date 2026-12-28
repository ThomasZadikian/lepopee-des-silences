using Godot;
using Track=NoOoluthProgress.Track;

internal sealed partial class ExplorerNotebook
{
    internal void VerifyCalfPage(bool resolved)
    {
        Open();((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        journal.GetNode<Button>("CalfNotes").EmitSignal(Button.SignalName.Pressed);
        var sketch=journal.GetNode<TextureRect>("CalfSketch");
        if(!readingCalf||sketch.Texture==null||(sketch.Texture is AtlasTexture)==resolved||
            (journal.GetNodeOrNull<TextureRect>("CalfEdge")!=null)==resolved)
            throw new Exception("Le dessin ne suit pas le retour au Premier toit.");
        journal.GetNode<Button>("CalfNotes").EmitSignal(Button.SignalName.Pressed);
        motion?.Kill();FinishClose();
    }
}

public partial class NoOoluth
{
    internal static void CheckCalfGround(NoOoluthTerrain map,string state)
    {
        foreach(var site in CalfSites)
            CheckClimate(map.Can(site.At),$"Piste inaccessible {site.Mark} · {state}");
        CheckClimate(map.Segment(GroundAt(PoolTracks),PoolTracks+Vector2.Right*52,out _,2),"Bord de flaque fermé "+state);
    }

    void VerifyCalf()
    {
        var before=NativeProfile.NoOoluth.Export();var bag=inventory.Export();var origin=pose;
        int herbs=inventory.Count(ClearingEncounter.HerbKey),mana=inventory.Mana;
        void Read(Vector2 at,bool mouse=false)
        {
            pose=GroundAt(at);focus=at;Layout(0,0);
            CheckClimate(terrain.Can(at),"Piste hors sol "+at);
            if(mouse)_UnhandledInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=world.GetGlobalTransformWithCanvas()*at});
            else _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
            CheckClimate(StoryBarrierMessageVisible,"Lecture impossible "+at);
            storyBarrierMessage!.Hide();
        }
        CheckClimate(!new NoOoluthProgress().TraceCalf(Track.Roof),"Piste ouverte avant Moteno");
        Read(RoofTracks,true);
        notebook.VerifyCalfPage(false);
        TestWalk(BriarTracks);Read(BriarTracks);
        CheckClimate(NativeProfile.NoOoluth.Tracks.HasFlag(Track.Thorns)&&!terrain.Can(NoOoluthStoryBarriers.IvyBody.GetCenter()),"Gué ouvert");
        TestWalk(PoolTracks);Read(PoolTracks);
        CheckClimate(!NativeProfile.NoOoluth.Tracks.HasFlag(Track.Pool),"Flaque lue sans indice");
        TestWalk(PoolTracks+Vector2.Right*52);Read(Foot);
        var partial=NativeProfile.NoOoluth.Export();
        NativeProfile.NoOoluth=NoOoluthProgress.Restore(partial);
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Reprise saisonnière près de la flaque");
        TestWalk(ForkTracks);Read(ForkTracks);TestWalk(BankTracks);Read(BankTracks);
        CheckClimate(!NativeProfile.NoOoluth.DrawingRead&&inventory.Mana==mana,"Dessin anticipé ou PM dépensés");
        TestWalk(ForkTracks);TestWalk(PoolTracks);TestWalk(RoofTracks);
        int known=cartography.RevealRevision;
        Read(RoofTracks);
        CheckClimate(NativeProfile.NoOoluth.DrawingRead,"Retour non reconnu");
        CheckClimate(cartography.RevealRevision==known&&trails.Any(t=>t.Id=="traversee-calm-2"&&
            t.Note.Contains("même sens")),"Coulée des grands cous ou brouillard incorrect.");
        notebook.VerifyCalfPage(true);
        var tmp=Directory.CreateTempSubdirectory("iw-calf-");
        try
        {
            var archive=new NativeSaveArchive(tmp.FullName);
            var entry=archive.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),73)
                ??throw new Exception("Écriture du sentier impossible.");
            var saved=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot
                ??throw new Exception("Lecture du sentier impossible.");
            NativeProfile.NoOoluth=NoOoluthProgress.Restore(saved.NoOoluth);
            inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(saved.Bag);
            CheckClimate(NativeProfile.NoOoluth.DrawingRead&&NativeProfile.NoOoluth.Tracks.HasFlag(Track.Thorns)&&
                inventory.Items.Any(i=>i.Origin?.RoomName=="Le Premier toit"&&i.DefinitionKey==ClearingEncounter.HerbKey),
                "Piste ou provenance de la réserve perdue.");
        }
        finally{tmp.Delete(true);}
        Read(RoofTracks);
        CheckClimate(inventory.Count(ClearingEncounter.HerbKey)==herbs+1,"Réserve créditée deux fois");
        NativeProfile.NoOoluth=NoOoluthProgress.Restore(before);
        inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(bag);
        Read(BankTracks);Read(ForkTracks);
        CheckClimate(veil.Toggle(),"Voile indisponible");
        Read(PoolTracks);veil.Toggle();Read(RoofTracks);
        CheckClimate(NativeProfile.NoOoluth.DrawingRead&&inventory.Mana==mana-1&&
            inventory.Count(ClearingEncounter.HerbKey)==herbs+1,"Chemin inverse au Voile");
        pose=origin;focus=Foot;NativeProfile.NoOoluth=NoOoluthProgress.Restore(before);
        inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(bag);
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought),"Retour au laboratoire");
        GD.Print("NOOOLUTH_CALF_OK");
    }
}
