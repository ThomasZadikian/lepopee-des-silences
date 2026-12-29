using Godot;
using Sea=NoOoluthProgress.Sea;
using Trace=NoOoluthProgress.Trace;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal static void VerifySeaGround(NoOoluthTerrain map,string state)
    {
        foreach(var (mark,at,route,_) in SeaSites)
        {
            CheckClimate(TemporaryCrossingOpen(map,route)==(state=="dry"),"Passage de la mer "+mark+" / "+state);
            if(state=="dry")CheckClimate(map.Can(at)&&map.Segment(GroundAt(at),at+Vector2.Right*16,out _,2),
                "Craie inaccessible "+mark);
        }
    }
    async Task VerifySea()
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
            var tmp=Directory.CreateTempSubdirectory("iw-sea-");
            try
            {
                var store=new NativeSaveArchive(tmp.FullName);
                var entry=store.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),78)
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
            for(int i=0;i<6&&GroveBusy;i++)Pick();
            CheckClimate(!GroveBusy,"Fin de relevé bloquée");
        }
        int items=inventory.ForestGearItems.Count;
        Visit(new(6580,4844));TestWalk(RiftAt);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        CheckClimate(seaInk[Sea.Rift].Visible,"Faille invisible");
        Press();FinishReading();Reload();
        CheckClimate(NativeProfile.NoOoluth.Rubbings==Sea.Rift&&!NativeProfile.NoOoluth.ReadSea(Sea.Matched),"Frottage perdu ou résolu trop tôt");
        notebook.VerifySeaPage(false);
        TestWalk(new(6600,2772));TestWalk(FossilMark);Press();storyBarrierMessage!.Hide();
        TestWalk(new(3970,2240));TestWalk(StairAt);Click(Foot);FinishReading();
        TestWalk(new(3426,3744));TestWalk(ShoreSites[4].At);Press();storyBarrierMessage.Hide();
        Visit(ShoreSites[0].At);Press();storyBarrierMessage.Hide();
        CheckClimate(NativeProfile.NoOoluth.CanCompareSea&&!NativeProfile.NoOoluth.ShoreKnown,"Relevés du Bassin incomplets");
        Visit(origin.Foot);
        CheckClimate(ApplyClimate(Sky.Calm),"Retour des eaux");
        Reload();Layout(0,0);
        CheckClimate(!SeaOutside&&seaInk.Values.All(c=>!c.Visible),"Craie visible après la crue");
        notebook.VerifySeaPage(true);
        Reload();
        var p=NativeProfile.NoOoluth;
        CheckClimate(p.SeaMatched&&!p.ShoreKnown&&!p.ReadSea(Sea.Matched)&&inventory.ForestGearItems.Count==items,"Doublon de l’expédition");
        var save=p.Export();
        CheckClimate(!NoOoluthProgress.Valid(save with{Events=save.Events!.Where(e=>e.Id!="crags-survey").ToArray()}),"Dessin validé sans fossile");
        cartography.HideForCinematic(false);cartography.OpenMap();
        int cells=cartography.ExploredCells.Length;
        if(!cartography.ShoreLayer)cartography._Input(new InputEventKey{Keycode=Key.E,Pressed=true});
        var first=SurveyedShore(cartography).ToArray();
        CheckClimate(cartography.ShoreLayer&&first.Length>0&&first.All(s=>cartography.SameObservedCell(s.Item1,s.Item2))&&
            cartography.ExploredCells.Length==cells,"Calque absent ou brouillard révélé");
        cartography.CloseMap();
        CheckClimate(p.CopyShore(Trace.Reed,inventory)&&!p.CopyShore(Trace.Bark,inventory)&&
            inventory.ForestGearItems.Count==items+1&&SurveyedShore(cartography).Count()>first.Length,"Rivage à compléter");
        Reset();
        p=NativeProfile.NoOoluth;
        p.CopyShore(Trace.Scale,inventory);p.CopyShore(Trace.Bark,inventory);p.CopyShore(Trace.Spiral,inventory);
        p.SurveySite(NoOoluthProgress.Survey.Fossil);
        CheckClimate(p.ShoreKnown&&p.ReadSea(Sea.Stair)&&p.ReadSea(Sea.Rift)&&p.ReadSea(Sea.Matched)&&
            inventory.ForestGearItems.Count==items+1&&NoOoluthProgress.Restore(p.Export()).SeaMatched,"Reprise des anciennes pistes");
        Reset();pose=origin;focus=Foot;
        CheckClimate(ApplyClimate(Sky.Drought),"Retour de l’expédition");
        GD.Print("NOOOLUTH_SEA_OK");
    }
}
internal sealed partial class ExplorerNotebook
{
    internal void VerifySeaPage(bool ready)
    {
        Open();((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        void Press(string name)=>journal.GetNode<Button>(name).EmitSignal(Button.SignalName.Pressed);
        void CheckLayout()
        {
            foreach(var label in journal.GetChildren().OfType<Label>().Where(l=>l.Position.X==114))
            {
                float bottom=journal.GetChildren().OfType<Label>().Where(l=>l.Position.X==114&&l.Position.Y>label.Position.Y)
                    .Select(l=>l.Position.Y).DefaultIfEmpty(751).Min();
                // Entry titles must leave at least four pixels of breathing room on every platform.
                float margin=label.Position.Y>=304 && ((int)label.Position.Y-304)%88==0 ? 4 : 0;
                if(label.Position.Y+label.GetMinimumSize().Y+margin>bottom)
                    throw new Exception($"Texte de l’expédition trop haut : {label.Text} / {label.GetMinimumSize()}");
            }
            foreach(var b in journal.GetChildren().OfType<Button>().Where(b=>b.Position.X>=838))
                if(b.GetCombinedMinimumSize().X>166)throw new Exception("Commande trop large "+b.Text);
        }
        Press("Expeditions");
        CheckLayout();
        if(fieldNote!=FieldNote.Sea||ready!=(journal.GetNodeOrNull<Control>("SeaSheets")!=null))
            throw new Exception("Feuillets prématurés ou manquants");
        if(ready)
        {
            Press("MatchSheets");
            if(!seaMismatch||NativeProfile.NoOoluth.SeaMatched)throw new Exception("Mauvais raccord accepté");
            Press("LowerSheet");Press("RaiseSheet");Press("RaiseSheet");Press("MatchSheets");
            CheckLayout();
            if(journal.GetNode<TextureRect>("SeaSketch").Texture==null)throw new Exception("Planche de la mer perdue");
        }
        Press("BackToTrails");motion?.Kill();FinishClose();
    }
}
