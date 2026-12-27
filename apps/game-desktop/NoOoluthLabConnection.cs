using Godot;

public partial class NoOoluth
{
    NoOoluthLab? lab;
    CanvasLayer? labCanvas;
    NativeConversationOverlay? labDialog;
    bool labApproach;
    bool LabActive=>lab!=null;
    bool LabTalking=>labDialog?.Visible==true;
    bool LabDoorNear=>TownActive&&Height==NoOoluthTerrain.Ground&&Foot.DistanceTo(NoOoluthLabLocation.DoorFoot)<68;
    string[] labPages=[];
    int labPage;
    string labSpeaker="";
    Texture2D? labPortrait;
    void ApproachLab()
    {
        if(!TownActive)return;
        if(LabDoorNear){EnterLab(0,NoOoluthLabLayout.Entry);return;}
        if(Go(NoOoluthLabLocation.DoorFoot))labApproach=true;
    }
    void EnterLab(int floor,Vector2 at)
    {
        if(LabActive||HotelActive||!NativeProfile.NoOoluth.MinaDreamWakeFinished)return;
        StopTownExchange();StopMovement();arts.CancelContext();if(veil.Active)veil.Toggle();veilTint.Hide();veilGround.Hide();
        world.Hide();cartography.HideForCinematic(true);artsButton.Hide();ClearTownActors();
        labCanvas=new CanvasLayer{Name="MotenoLaboratory",Layer=1};AddChild(labCanvas);
        lab=new NoOoluthLab((f,p)=>{int old=NativeProfile.NoOoluth.LabFloor;NativeProfile.NoOoluth.RememberLab(f,p);if(old>=0&&old!=f)Checkpoint();},LeaveLab,LabInteract,UpcomingSeasons,reduced);
        labCanvas.AddChild(lab);lab.Mount(floor,at);lab.Tick(0,currentClimate,false,NightAmount,DawnAmount,DuskAmount);UpdateNightFilter();hud.QueueRedraw();Checkpoint();
    }
    void LeaveLab()
    {
        if(!LabActive)return;labDialog?.Hide();NativeProfile.NoOoluth.RememberLab(-1,Vector2.Zero);
        labCanvas!.QueueFree();labCanvas=null;lab=null;
        world.Show();cartography.HideForCinematic(false);StopMovement();
        pose=terrain.RecoverPose(new(NoOoluthLabLocation.DoorFoot+new Vector2(0,37),NoOoluthTerrain.Ground),NoOoluthLabLocation.DoorFoot);
        focus=Foot;UpdateProgress(false);Layout(0,0);Checkpoint();
    }
    void LabInteract(string key)
    {
        if(!LabActive||LabTalking)return;
        lab!.StopPath();
        if(key=="forecast"){OpenForecast();return;}
        var resident=NoOoluthLabLayout.Residents.FirstOrDefault(r=>r.Key==key);
        string[] lines=resident?.Lines??key switch{
            "office"=>["Des relevés soigneusement annotés suivent les positions des trois soleils. Des corrections sont encore visibles dans les marges."],
            "telescope"=>["Les lentilles sont fixées à un mécanisme d’orientation très précis. Des filtres teintés permettent d’observer les astres sans regarder leur lumière directement."],
            "bed"=>["Une chambre exiguë mais entretenue. Quelqu’un travaille parfois jusqu’à ce que le temps l’oblige à rester au laboratoire."],
            "stock"=>["Des pièces d’anémomètres, des instruments de mesure et des réserves de verre sont rangés ici."],
            _=>["Rien de particulier."]};
        labSpeaker=resident?.Name??"";
        labPortrait=resident==null?null:NoOoluthResidentArt.Portrait(resident.Key);
        labPages=lines.SelectMany(t=>NativeUi.Paginate(t)).ToArray();labPage=0;
        labDialog??=new NativeConversationOverlay(GetViewportRect().Size);if(labDialog.GetParent()==null){hud.AddChild(labDialog);labDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceLabDialog();};}
        PresentLabDialog();labDialog.Show();
    }
    void PresentLabDialog()=>labDialog!.Present(labSpeaker,labPages[labPage],"E / Entrée · Continuer",labPortrait,false);
    void AdvanceLabDialog(){if(!LabTalking)return;if(++labPage<labPages.Length)PresentLabDialog();else{labDialog!.Hide();labPages=[];Checkpoint();}}
    void LabDialogInput(InputEvent e){if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.E or Key.Enter or Key.Space or Key.Escape)AdvanceLabDialog();GetViewport().SetInputAsHandled();}
    async void VerifyLab()
    {
        SetProcess(false);
        try
        {
            NoOoluthLabLayout.Verify();
            NativeProfile.NoOoluth.FinishOpening();NativeProfile.NoOoluth.RememberCityArrival(2);NativeProfile.NoOoluth.RememberHotelNight(true);NativeProfile.NoOoluth.RememberMinaDreamDuel();NativeProfile.NoOoluth.RememberMinaDreamWake();SyncStoryBarriers(terrain);
            pose=new(NoOoluthLabLocation.DoorFoot,NoOoluthTerrain.Ground);focus=Foot;UpdateProgress(false);Layout(0,0);
            if(!LabDoorNear||townActors.Any(a=>a.Spec.Key=="moteno"))throw new Exception("Entrée laboratoire ou Moteno dupliqué.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(!LabActive||lab!.ResidentCount!=2||CanExplore)throw new Exception("Entrée laboratoire invalide.");
            var folder=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-lab-capture="))?.Split('=',2)[1];
            async Task Capture(string key)
            {
                if(folder==null||DisplayServer.GetName()=="headless")return;
                Directory.CreateDirectory(folder);
                hud.QueueRedraw();lab?.Tick(0,currentClimate,false);
                for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(folder,key+".png"));
            }
            foreach(var key in NoOoluthLabLayout.Residents.Select(r=>r.Key))
            {
                lab.Mount(NoOoluthLabLayout.Residents.First(r=>r.Key==key).Floor,NoOoluthLabLayout.Passages.First(p=>p.To==NoOoluthLabLayout.Residents.First(r=>r.Key==key).Floor).Arrival);
                lab.VerifyDepth();lab.VerifyInteract(key,currentClimate,()=>LabTalking);if(!LabTalking||labPortrait==null)throw new Exception("Portrait/dialogue manquant "+key);
                await Capture(key);while(LabTalking)AdvanceLabDialog();
            }
            lab.Mount(0,NoOoluthLabLayout.Entry);lab.VerifyDepth();await Capture("rez-de-chaussee");
            lab.VerifyInteract("forecast",currentClimate,()=>forecastUi!.Visible);if(!forecastUi!.Visible||BaseFree)throw new Exception("Plateforme météo muette.");
            await Capture("previsions");forecastUi.Hide();
            lab.VerifyTravel(NoOoluthLabLayout.Passages.First(p=>p.From==0&&p.To==1).At,1,currentClimate);
            lab.VerifyDepth();lab.VerifyInteract("telescope",currentClimate,()=>LabTalking);if(!LabTalking)throw new Exception("Télescope non interactif.");while(LabTalking)AdvanceLabDialog();await Capture("etage-terrasse");
            foreach(var climate in Enum.GetValues<NoOoluthWeather.Climate>())
            {
                if(climate!=currentClimate&&!ApplyClimate(climate))throw new Exception("Climat intérieur bloqué");
                lab.Tick(.2f,climate,false);await Capture("terrasse-"+climate);
                if(!LabActive||lab.Floor!=1)throw new Exception("Terrasse perdue après changement météo.");
            }
            lab.VerifyTravel(NoOoluthLabLayout.Passages.First(p=>p.From==1).At,0,currentClimate);
            lab.VerifyTravel(NoOoluthLabLayout.Passages.First(p=>p.From==0&&p.To==2).At,2,currentClimate);
            lab.VerifyDepth();await Capture("sous-sol");
            NativeProfile.NoOoluth.RememberSeason(7,3210);
            var snapshot=NativeProfile.NoOoluth.Export();if(!NoOoluthProgress.Valid(snapshot)||NoOoluthProgress.Restore(snapshot).LabFoot!=lab.Foot||snapshot.LabFloor!=2)throw new Exception("Reprise laboratoire perdue.");
            lab.VerifyTravel(NoOoluthLabLayout.Passages.First(p=>p.From==2).At,0,currentClimate);
            LeaveLab();if(LabActive||!terrain.Can(Foot)||!terrain.CityExitGuardsEnabled||NativeProfile.NoOoluth.CityLabBriefed)throw new Exception("Retour cité / quota scénario incorrect.");
            // Reload a genuine manual archive at the saved basement foot through
            // the normal NoOoluth entry point, not just a progress round-trip.
            string tmp=Path.Combine(Path.GetTempPath(),"iw-lab-archive-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new NativeSaveArchive(tmp);
                var fixture=new NativePrologueSave.Snapshot(NativePrologueSave.NoOoluthVersion,"noooluth","Alix",NoOoluthLabLocation.DoorFoot.X,NoOoluthLabLocation.DoorFoot.Y,false,4,CampArrival:2,Bag:NoOoluthSaveProof.CompletedFixture().Bag,NoOoluth:snapshot);
                var entry=store.CreateManual(fixture,73)??throw new Exception("Écriture vérification laboratoire impossible.");
                NativeProfile.Resume=NativePrologueTravel.PrepareResume(store.Manual(entry.Id).Entry?.Snapshot);
                var restored=GD.Load<PackedScene>(NativeProfile.NoOoluthScene).Instantiate<NoOoluth>();
                AddChild(restored);restored.SetProcess(false);
                if(!restored.ConnectedToCampaign||!restored.LabActive||restored.lab!.Floor!=2||restored.lab.Foot.DistanceTo(new Vector2(snapshot.LabX,snapshot.LabY))>.01f||NativeProfile.NoOoluth.SeasonDay!=7||NativeProfile.NoOoluth.SeasonElapsed!=3210||!NativePrologueInventory.Equivalent(NativeProfile.Inventory.Export(),fixture.Bag))throw new Exception("Reprise réelle du sous-sol incorrecte.");
                RemoveChild(restored);restored.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(store.Manual(entry.Id).Entry?.Snapshot.NoOoluth?.LabFloor!=2)throw new Exception("Archive source modifiée.");
            }
            finally{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}
            GD.Print("NOOOLUTH_LAB_ARCHIVE_OK : reprise native du sous-sol, archives et inventaire conservés.");
            GD.Print("NOOOLUTH_LAB_OK : trois niveaux, 4 habitants distincts, dialogues, prévisions, télescope, profondeur, météo et reprise.");
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
