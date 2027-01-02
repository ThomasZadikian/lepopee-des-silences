using Godot;
using Grove=NoOoluthProgress.Grove;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

internal sealed partial class ExplorerNotebook
{
    internal void VerifyGroveNotes()
    {
        Open();
        if(!IsOpen)throw new Exception("Le carnet ne s’ouvre pas après la parade.");
        ((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        foreach(string name in new[]{"CalfNotes","ShoreNotes","SurveyNotes","GroveNotes"})
        {
            var button=journal.GetNode<Button>(name);
            if(button.GetCombinedMinimumSize().X>124||button.Position.X+button.Size.X>636)
                throw new Exception($"Quatre pistes trop larges {name} {button.Text} {button.Position} {button.Size} {button.GetCombinedMinimumSize()}");
            button.EmitSignal(Button.SignalName.Pressed);
        }
        if(fieldNote!=FieldNote.Grove||journal.GetNode<TextureRect>("GroveSketch").Texture==null)
            throw new Exception("Planche des voiliers absente");
        journal.GetNode<Button>("GroveNotes").EmitSignal(Button.SignalName.Pressed);
        motion?.Kill();FinishClose();
    }
}

public partial class NoOoluth
{
    internal static void VerifyGroveGround(NoOoluthTerrain map,string state)
    {
        foreach(var site in GroveSites)
            CheckClimate(map.Can(site.At)&&map.Segment(GroundAt(site.At),site.At+Vector2.Right*28,out _,2),
                "Bosquet inaccessible "+site.Mark+" / "+state);
    }

    async Task VerifyGrove()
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
            CheckClimate(groveDialog!=null&&groveChoices.Length>option,"Choix du Bosquet absent "+option+" / "+Foot);
            groveDialog!.Choices.GetChild<Button>(option).EmitSignal(Button.SignalName.Pressed);
        }
        void WaitForWave()
        {
            CheckClimate(Performing&&!CanExplore,"Vague absente");
            var foot=Foot;
            for(int i=0;i<100&&Performing;i++)Tick(.06f,false,i%5==0);
            CheckClimate(!Performing&&groveDialog!=null&&Foot==foot,"Vague sans fin ou marche forcée");
        }
        void Reload()
        {
            var tmp=Directory.CreateTempSubdirectory("iw-grove-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),75)
                    ??throw new Exception("Écriture du Bosquet impossible");
                var save=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot
                    ??throw new Exception("Lecture du Bosquet impossible");
                NativeProfile.NoOoluth=NoOoluthProgress.Restore(save.NoOoluth);
                inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
            }
            finally{tmp.Delete(true);}
        }
        CheckClimate(!new NoOoluthProgress().ObserveGrove(Grove.Wave),"Bosquet avant le laboratoire");
        Visit(BranchAt);Layout(0,0);
        var branchMarker=fieldArtMarkers.Single(m=>m.At==BranchAt).Marker;
        CheckClimate(branchMarker.Visible&&branchMarker.Text=="!"&&branchMarker.TooltipText=="Interagir",
            "Repère de quête disponible à la branche, avant sélection de l’Art et sans indice de solution");
        CheckClimate(arts.SelectOwner("mina"),"Télékinésie indisponible");
        Press();WaitForWave();Pick();
        CheckClimate(NativeProfile.NoOoluth.Folds==Grove.Wave&&inventory.ManaFor("mina")==mp-10,"Coût de la branche");
        Press();Press(Key.Escape);
        CheckClimate(!GroveBusy&&inventory.ManaFor("mina")==mp-10,"Relecture payante");
        Layout(0,0);CheckClimate(!fieldArtMarkers.Single(m=>m.At==BranchAt).Marker.Visible,"Art de branche déjà résolu");
        GD.Print("FIELD_ART_MARKERS_OK : mécanisme de branche visible avant sélection, masqué après résolution.");
        Reset();
        Visit(PollenAt);Click(PollenAt);Pick();
        TestWalk(BranchAt);Layout(0,0);
        CheckClimate(branchMarker.Visible&&branchMarker.Text=="?"&&branchMarker.TooltipText=="Interagir",
            "Repère identique à la quête suivie, sans numéro ni nom de l’Art");
        Press();Pick(1);Pick(0);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        WaitForWave();
        CheckClimate(NativeProfile.NoOoluth.Folds==Grove.Pollen,"Erreur de rythme récompensée");
        Pick();Pick(1);Pick(2);Pick(0);WaitForWave();Pick();
        CheckClimate(inventory.ManaFor("mina")==mp,"Le chemin naturel coûte des PM");
        Reload();
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Darkness),"Reprise en obscurité");
        TestWalk(ThicketAt);Press();Press();WaitForWave();Pick();
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Retour en accalmie");
        TestWalk(HuskAt);Press();Pick(1);WaitForWave();Pick();
        CheckClimate(ReadyHusk,"Enveloppe perdue après l’approche");
        Click(HuskAt);Pick();Reload();
        var material=inventory.Items.Single(i=>i.DefinitionKey==NoOoluthEquipment.HuskKey);
        CheckClimate(material.Rarity==RunItemRarity.Rare&&!material.IsUsableInCombat&&!material.IsUsableOutsideCombat&&
            inventory.HasHusk&&!ReadyHusk,"Matériau perdu ou utilisable");
        Press();Pick();WaitForWave();Pick();
        CheckClimate(inventory.Count(NoOoluthEquipment.HuskKey)==1,"Récolte répétée");
        var p=NativeProfile.NoOoluth;
        p.TraceCalf(NoOoluthProgress.Track.Roof);p.SurveySite(NoOoluthProgress.Survey.Fossil);
        p.CopyShore(NoOoluthProgress.Trace.Bark,inventory);
        Layout(0,0);notebook.VerifyGroveNotes();
        Visit(NoOoluthLabLocation.DoorFoot);
        var arthur=townActors.Single(a=>a.Spec.Key=="arthur");
        Visit(Enumerable.Range(0,24).Select(i=>arthur.Pose.Foot+Vector2.FromAngle(i*Mathf.Tau/24)*69).First(at=>terrain.Can(at)&&TownContact(arthur,at)));
        Click(arthur.Pose.Foot-Vector2.Down*33);Pick();
        CheckClimate(inventory.HasHusk,"Refus ignoré");
        Click(arthur.Pose.Foot-Vector2.Down*33);Pick(1);Pick();Reload();
        var boots=inventory.ForestGearItems.Single(g=>g.DefinitionKey==NoOoluthEquipment.LinedBoots);
        CheckClimate(!inventory.HasHusk&&!inventory.LineBoots()&&inventory.EquipForest(boots.Id,"mina")&&
            inventory.EquippedForest("mina",ForestSlot.Feet)?.Id==boots.Id,"Remise à Arthur ou équipement");
        Visit(HuskAt);
        CheckClimate(!ReadyHusk&&inventory.Collect(NativePrologueInventory.HuskSite)==null,"Enveloppe renouvelée");
        Reset();pose=origin;focus=Foot;
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought),"Retour du Bosquet");
        GD.Print("NOOOLUTH_GROVE_OK");
    }
}
