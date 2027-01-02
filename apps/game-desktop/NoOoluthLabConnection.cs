using Godot;
using Leds.Catalog.Domain.Items;

public partial class NoOoluth
{
    NoOoluthLab? lab;
    CanvasLayer? labCanvas;
    NativeConversationOverlay? labDialog;
    bool LabActive=>lab!=null;
    bool LabTalking=>labDialog?.Visible==true||labBriefingWalking;
    bool labBriefing,labBriefingWalking;
    (int Scene,string Speaker,string Text)[] labBriefingPages=[];
    bool LabDoorNear=>TownActive&&ForestContact(NoOoluthLabLocation.DoorFoot);
    string[] labPages=[];
    int labPage;
    string labSpeaker="";
    Texture2D? labPortrait;
    void ApproachLab()
    {
        if(!TownActive)return;
        Go(NoOoluthLabLocation.DoorFoot);
    }
    void EnterLab(int floor,Vector2 at)
    {
        if(LabActive||HotelActive||!NativeProfile.NoOoluth.MinaDreamWakeFinished)return;
        StopTownExchange();StopMovement();arts.CancelContext();if(veil.Active)veil.Toggle();veilTint.Hide();veilGround.Hide();
        world.Hide();cartography.HideForCinematic(true);artsButton.Hide();ClearTownActors();
        labCanvas=new CanvasLayer{Name="MotenoLaboratory",Layer=1};AddChild(labCanvas);
        lab=new NoOoluthLab((f,p)=>{int old=NativeProfile.NoOoluth.LabFloor;NativeProfile.NoOoluth.RememberLab(f,p);if(old>=0&&old!=f)Checkpoint();},LeaveLab,LabInteract,UpcomingSeasons,reduced,()=>connected?inventory:null);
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
        if(key=="moteno"&&!NativeProfile.NoOoluth.CityLabBriefed)
        {
            labBriefing=true;labBriefingWalking=false;
            labBriefingPages=LabBriefingLines.SelectMany(l=>NativeUi.Paginate(l.Text).Select(t=>(l.Scene,l.Speaker,t))).ToArray();
            labPages=labBriefingPages.Select(l=>l.Text).ToArray();labPage=0;
            lab.BeginBriefing();EnsureLabDialog();PresentLabDialog();labDialog!.Show();return;
        }
        if(key=="forecast"&&SeasonGuidanceUnlocked){OpenForecast();return;}
        var resident=NoOoluthLabLayout.Residents.FirstOrDefault(r=>r.Key==key);
        string[] lines=resident?.Lines??key switch{
            "forecast"=>["Sept cadrans indiquent les mouvements des astres. Moteno pourra vous expliquer comment interpréter ces prévisions."],
            "office"=>["Des relevés soigneusement annotés suivent les positions des trois soleils. Des corrections sont encore visibles dans les marges."],
            "telescope"=>["Les lentilles sont fixées à un mécanisme d’orientation très précis. Des filtres teintés permettent d’observer les astres sans regarder leur lumière directement."],
            "bed"=>["Une chambre exiguë mais entretenue. Quelqu’un travaille parfois jusqu’à ce que le temps l’oblige à rester au laboratoire."],
            "stock"=>["Des pièces d’anémomètres, des instruments de mesure et des réserves de verre sont rangés ici."],
            _=>["Rien de particulier."]};
        stationReport=key=="moteno"&&StationFixed&&!StationReported;
        if(stationReport)lines=StationDebrief();
        labSpeaker=resident?.Name??"";
        labPortrait=resident==null?null:NoOoluthResidentArt.Portrait(resident.Key);
        comparingGalleries=key=="office"&&NativeProfile.NoOoluth.CanTraceGalleries;
        if(comparingGalleries)
        {
            labSpeaker="Moteno";labPortrait=NoOoluthResidentArt.Portrait("moteno");
            lines=GalleryDebrief();
        }
        labPages=lines.SelectMany(t=>NativeUi.Paginate(t)).ToArray();labPage=0;
        EnsureLabDialog();PresentLabDialog();labDialog!.Show();
        if(comparingGalleries)galleryPlan=ShowGalleryPlate(labDialog,GalleryLine.Galleries);
    }
    void EnsureLabDialog()
    {
        if(labDialog!=null)return;
        labDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(labDialog);
        labDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceLabDialog();};
    }
    void PresentLabDialog()
    {
        if(labBriefing)
        {
            string key=labBriefingPages[labPage].Speaker;
            labSpeaker=key switch{"porteur"=>NativeProfile.DisplayName,"thomas"=>"Satyr","mina"=>"Mina",_=>"Moteno"};
            labPortrait=key=="moteno"?NoOoluthResidentArt.Portrait(key):GD.Load<Texture2D>("res://assets/"+key+"-neutral.webp");
            lab!.FaceBriefing(key);
        }
        labDialog!.Present(labSpeaker,labPages[labPage],"E / Entrée · Continuer",labPortrait,false);
    }
    void AdvanceLabDialog()
    {
        if(!LabTalking||labBriefingWalking)return;
        int previous=labPage;
        if(++labPage<labPages.Length)
        {
            if(labBriefing&&labBriefingPages[previous].Scene==0&&labBriefingPages[labPage].Scene==1)
            {
                labDialog!.Hide();labBriefingWalking=true;lab!.WalkBriefingToCalendar();return;
            }
            PresentLabDialog();return;
        }
        labDialog!.Hide();labPages=[];
        if(!labBriefing)
        {
            if(comparingGalleries)
            {
                NativeProfile.NoOoluth.ReadGallery(NoOoluthProgress.Gallery.Compared);
                comparingGalleries=false;galleryPlan!.Hide();galleryPlan.QueueFree();galleryPlan=null;
            }
            if(stationReport)NativeProfile.NoOoluth.ReadStation(NoOoluthProgress.Station.Reported);
            stationReport=false;Checkpoint();return;
        }
        labBriefing=false;labBriefingPages=[];lab!.EndBriefing();
        // Keep the already explored mask. This is a new survey sheet, not a reset.
        cartography.OpenTutorial(FinishLabBriefing);
    }
    void PollLabBriefing()
    {
        if(!labBriefingWalking||lab!.BriefingMoving)return;
        if(!lab.BriefingAtCalendar)throw new InvalidOperationException("Marche vers le planétaire interrompue.");
        labBriefingWalking=false;PresentLabDialog();labDialog!.Show();
    }
    void FinishLabBriefing()
    {
        cartography.HideForCinematic(true);
        NativeProfile.NoOoluth.RememberCityLabBriefing();SyncStoryBarriers(terrain);RefreshClimateMap();
        NativeProfile.QuestNotices.Inform("Mise à jour du suivi de quête principal");Checkpoint();hud.QueueRedraw();OpenForecast();
    }
    void LabDialogInput(InputEvent e){if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))AdvanceLabDialog();GetViewport().SetInputAsHandled();}
    async void VerifyLab()
    {
        SetProcess(false);
        try
        {
            NoOoluthLabLayout.Verify();
            inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(NoOoluthSaveProof.CompletedFixture().Bag);
            inventory.CollectHotelCrystal();if(!inventory.TryPurchase(ForestShop.Weapons,"shop-mina",1,out _))throw new Exception("Équipement antérieur non acheté.");
            var owned=inventory.ForestGearItems.Single();if(!inventory.EquipForest(owned.Id,"mina"))throw new Exception("Équipement antérieur non équipé.");
            NativeProfile.NoOoluth.FinishOpening();NativeProfile.NoOoluth.RememberCityArrival(2);NativeProfile.NoOoluth.RememberHotelNight(true);NativeProfile.NoOoluth.RememberMinaDreamDuel();NativeProfile.NoOoluth.RememberMinaDreamWake();SyncStoryBarriers(terrain);
            pose=GroundAt(terrain.Arrival);focus=Foot;UpdateProgress(false);
            pose=GroundAt(NoOoluthLabLocation.DoorFoot+Vector2.Down*55);focus=Foot;UpdateProgress(false);Layout(0,0);
            if(!LabDoorNear||townActors.Any(a=>a.Spec.Key=="moteno"))throw new Exception("Entrée laboratoire ou Moteno dupliqué.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(LabActive)throw new Exception("E ne doit pas entrer dans le laboratoire.");
            if(!Go(NoOoluthLabLocation.DoorFoot))throw new Exception("Le seuil du laboratoire est inaccessible.");
            for(int i=0;i<200&&!LabActive;i++)Tick(.05f,false);
            if(!LabActive||lab!.ResidentCount!=2||CanExplore)throw new Exception("Entrée laboratoire par marche invalide.");
            var folder=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-lab-capture="))?.Split('=',2)[1];
            async Task Capture(string key)
            {
                if(folder==null||DisplayServer.GetName()=="headless")return;
                Directory.CreateDirectory(folder);
                notebookButton.Visible=menuButton.Visible=mapButton.Visible=BaseFree;artsButton.Hide();hud.QueueRedraw();lab?.Tick(0,currentClimate,false);
                for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(folder,key+".png"));
            }
            OpenMenu();if(forecastChoice!.Visible||SeasonGuidanceUnlocked)throw new Exception("Calendrier accessible avant les explications de Moteno.");menu.Hide();
            OpenForecast();if(forecastUi!.Visible)throw new Exception("Le calendrier s’ouvre avant le briefing.");
            notebookButton.Show();notebook.VerifyTrailPage(false);
            var oldCells=cartography.ExploredCells.ToHashSet();
            int oldGear=inventory.ForestGearItems.Count;
            lab.VerifyInteract("forecast",currentClimate,()=>LabTalking);
            if(forecastUi.Visible||labBriefing)throw new Exception("Machine déverrouillée trop tôt.");
            while(LabTalking)AdvanceLabDialog();
            foreach(var key in NoOoluthLabLayout.Residents.Where(r=>r.Key!="moteno").Select(r=>r.Key))
            {
                lab.Mount(NoOoluthLabLayout.Residents.First(r=>r.Key==key).Floor,NoOoluthLabLayout.Passages.First(p=>p.To==NoOoluthLabLayout.Residents.First(r=>r.Key==key).Floor).Arrival);
                lab.VerifyDepth();lab.VerifyInteract(key,currentClimate,()=>LabTalking);if(!LabTalking||labPortrait==null)throw new Exception("Portrait/dialogue manquant "+key);
                await Capture(key);while(LabTalking)AdvanceLabDialog();
            }
            lab.Mount(0,NoOoluthLabLayout.Entry);lab.VerifyDepth();await Capture("rez-de-chaussee");
            lab.VerifyInteract("moteno",currentClimate,()=>LabTalking);
            if(!labBriefing||lab.BriefingActorCount!=4||labPortrait==null||BaseFree)throw new Exception("Briefing de Moteno non lancé.");
            int briefingStart=labPage;
            _UnhandledInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
            if(!LabTalking||labPage!=briefingStart)throw new Exception("Échap a avancé le briefing.");
            await Capture("moteno");
            var speakers=new HashSet<string>();bool walked=false;
            for(int i=0;i<2000&&LabTalking;i++)
            {
                if(labBriefingWalking)
                {
                    lab.Tick(.06f,currentClimate,false);PollLabBriefing();walked=true;continue;
                }
                speakers.Add(labSpeaker);if(labPortrait==null||!GodotObject.IsInstanceValid(labPortrait))throw new Exception("Portrait oublié.");
                if(labBriefingPages[labPage].Scene==1&&labPage>0&&labBriefingPages[labPage-1].Scene==0)await Capture("briefing-planetaire");
                AdvanceLabDialog();
            }
            if(LabTalking||!walked||speakers.Count!=4||!cartography.TutorialActive||!cartography.IsOpen||BaseFree||SeasonGuidanceUnlocked||inventory.ForestGearItems.Count!=oldGear)throw new Exception("Briefing, tutoriel ou verrou incorrect.");
            await Capture("tutoriel-carte");
            // Escape or the map hotkey cannot skip the actual guided lesson.
            cartography.CloseMap();if(!cartography.IsOpen)throw new Exception("Tutoriel interrompu.");
            for(int i=0;i<16&&cartography.TutorialActive;i++)cartography.AdvanceTutorial();
            if(cartography.TutorialActive||cartography.IsOpen||!forecastUi.Visible||!SeasonGuidanceUnlocked||terrain.CityExitGuardsEnabled||CurrentCityObjective!="Chercher Hizumi en découvrant la Jungle")throw new Exception("Déblocage final incomplet.");
            if(!terrain.Segment(new(NoOoluthStoryBarriers.SleeperApproach,NoOoluthTerrain.Ground),new Vector2(1400,7315),out _,1)||
                !terrain.Segment(new(new Vector2(1400,7315),NoOoluthTerrain.Ground),NoOoluthStoryBarriers.SleeperApproach,out _,1)||
                terrain.Can(new Vector2(3472.85f,7508.4f))||cartography.RouteAccess("joint-t1-canopy-3")==NoOoluthCartography.Access.Closed||
                cartography.RouteAccess("traversee-calm-1")!=NoOoluthCartography.Access.Closed)throw new Exception("Après Moteno, l’animal doit avoir libéré la jonction G3 et les ronces doivent rester fermées.");
            if(!oldCells.SetEquals(cartography.ExploredCells)||inventory.ForestGearItems.Count!=oldGear+30||inventory.GrantExplorerKit(Party().Select(e=>e.Key))||inventory.EquippedForest("mina",ForestSlot.MainWeapon)?.Id!=owned.Id)throw new Exception("Carte ou équipement du briefing incorrect.");
            await Capture("previsions");forecastUi.Hide();
            VerifyForestPreferences();
            notebookButton.Show();notebook.VerifyTrailPage(true);
            CheckClimate(cartography.PinnedMarker==NoOoluthLabLocation.MarkerId&&oldCells.SetEquals(cartography.ExploredCells),
                "L’épingle du laboratoire révèle la carte.");
            OpenMenu();if(!forecastChoice.Visible)throw new Exception("Calendrier absent du menu.");menu.Hide();
            lab.VerifyInteract("moteno",currentClimate,()=>LabTalking);if(labBriefing)throw new Exception("Briefing rejoué.");while(LabTalking)AdvanceLabDialog();
            lab.VerifyInteract("forecast",currentClimate,()=>forecastUi.Visible);if(BaseFree)throw new Exception("Plateforme météo muette.");forecastUi.Hide();
            await Capture("horloge");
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
            lab.Mount(0,NoOoluthLabLayout.Entry);
            Input.ParseInputEvent(new InputEventKey{Pressed=true,Keycode=Key.S,PhysicalKeycode=Key.S});
            Input.FlushBufferedEvents();
            try
            {
                for(int frame=0;frame<40&&LabActive;frame++)lab!.Tick(.05f,currentClimate,true);
                if(LabActive)throw new Exception("Impossible de sortir en marchant vers le sud.");
            }
            finally
            {
                Input.ParseInputEvent(new InputEventKey{Pressed=false,Keycode=Key.S,PhysicalKeycode=Key.S});
                Input.FlushBufferedEvents();
            }
            EnterLab(0,NoOoluthLabLayout.Entry);
            var exiting=lab!;
            var clickExit=exiting.GetGlobalTransformWithCanvas()*new Vector2(835,864);
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=clickExit});
            for(int i=0;i<500&&LabActive;i++)exiting.Tick(.05f,currentClimate,true);
            if(LabActive)throw new Exception("Sortie par clic impossible "+exiting.Foot);
            EnterLab(0,new Vector2(835,742));
            if(lab!.NearbyHint=="Sortie vers la cité")throw new Exception("La sortie ne doit plus inviter à appuyer sur E.");
            // At y=742 the forecast station (y=665) is also 77 units away:
            // E must retain its genuine object interaction, not exit through
            // the door. Close the reading normally before walking to the exit.
            var nearby=lab.NearbyHint;
            _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
            if(!LabActive)throw new Exception("E ne doit pas sortir du laboratoire.");
            if(nearby!=null&&!LabTalking&&!RestModal)throw new Exception("E doit conserver l’interaction avec le vrai objet voisin.");
            if(RestModal)_UnhandledInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
            int readingPages=0;while(LabTalking&&readingPages++<50)AdvanceLabDialog();
            if(LabTalking||RestModal||!BaseFree)throw new Exception("La lecture voisine n’a pas rendu l’exploration.");
            var walkOut=lab!;clickExit=walkOut.GetGlobalTransformWithCanvas()*new Vector2(835,864);
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=clickExit});
            for(int i=0;i<500&&LabActive;i++)walkOut.Tick(.05f,currentClimate,true);
            if(LabActive||!terrain.Can(Foot)||terrain.CityExitGuardsEnabled||!NativeProfile.NoOoluth.CityLabBriefed)throw new Exception($"Retour cité / quota scénario incorrect : LabActive={LabActive}, appui={Foot}, valide={terrain.Can(Foot)}, gardes={terrain.CityExitGuardsEnabled}, briefing={NativeProfile.NoOoluth.CityLabBriefed}, intérieur={walkOut.Foot}.");
            GD.Print("LAB_EXIT_OK : marche, clic de destination et aucune transition avec E.");
            // Climate and natural obstacles still apply. Use an actually open exit
            // in the current season rather than demanding every seam be open.
            var exit=terrain.Connections.FirstOrDefault(c=>(c.From=="city"&&c.To!="city-annex"||c.To=="city"&&c.From!="city-annex")&&terrain.Segment(GroundAt(c.Start),c.End,out _,1.3f));
            if(exit==null)throw new Exception("Aucune sortie ouverte après le briefing.");
            var from=exit.From=="city"?exit.Start:exit.End;var to=exit.From=="city"?exit.End:exit.Start;
            pose=GroundAt(from);focus=Foot;UpdateProgress(false);Layout(0,0);
            if(!Go(to))throw new Exception("Sortie inaccessible par clic.");
            for(int i=0;i<2000&&path.Count>0;i++)Tick(.06f,false,false);
            if(Foot.DistanceTo(to)>2||!oldCells.IsSubsetOf(cartography.ExploredCells)||!cartography.IsObserved(to))throw new Exception("La carte ne suit pas la sortie après le briefing.");
            GD.Print("NOOOLUTH_LAB_MAP_OK : carte guidée, marche réelle après déverrouillage, découvertes conservées.");
            VerifyFieldTrails();
            VerifyCalf();
            await VerifySurvey();
            await VerifyGrove();
            await VerifyBell();
            await VerifyStation();
            await VerifySea();
            await VerifyGalleries();
            await VerifyConvoy();
            await VerifyWaysides();
            await VerifyHunter();
            // Reload a genuine manual archive at the saved basement foot through
            // the normal NoOoluth entry point, not just a progress round-trip.
            string tmp=Path.Combine(Path.GetTempPath(),"iw-lab-archive-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new NativeSaveArchive(tmp);
                var fixture=new NativePrologueSave.Snapshot(NativePrologueSave.NoOoluthVersion,"noooluth","Alix",NoOoluthLabLocation.DoorFoot.X,NoOoluthLabLocation.DoorFoot.Y,false,4,CampArrival:2,Bag:inventory.Export(),NoOoluth:snapshot);
                var entry=store.CreateManual(fixture,73)??throw new Exception("Écriture vérification laboratoire impossible.");
                NativeProfile.Resume=NativePrologueTravel.PrepareResume(store.Manual(entry.Id).Entry?.Snapshot);
                var restored=GD.Load<PackedScene>(NativeProfile.NoOoluthScene).Instantiate<NoOoluth>();
                AddChild(restored);restored.SetProcess(false);
                if(restored.terrain.SleepingAnimalEnabled||!restored.terrain.StoryBarriersEnabled||!restored.ConnectedToCampaign||!restored.LabActive||restored.lab!.Floor!=2||restored.lab.Foot.DistanceTo(new Vector2(snapshot.LabX,snapshot.LabY))>.01f||NativeProfile.NoOoluth.SeasonDay!=7||NativeProfile.NoOoluth.SeasonElapsed!=3210||!NativeProfile.NoOoluth.CityLabBriefed||!restored.SeasonGuidanceUnlocked||!oldCells.IsSubsetOf(restored.cartography.ExploredCells)||!NativePrologueInventory.Equivalent(NativeProfile.Inventory.Export(),fixture.Bag))throw new Exception("Reprise réelle du sous-sol incorrecte.");
                CheckClimate(restored.cartography.PinnedMarker==NoOoluthLabLocation.MarkerId&&restored.pinnedTrail?.SeasonChange!=null,
                    "Piste ou changement de saison perdu à la reprise du laboratoire.");
                GD.Print("NOOOLUTH_TRAIL_ARCHIVE_OK");
                RemoveChild(restored);restored.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(store.Manual(entry.Id).Entry?.Snapshot.NoOoluth?.LabFloor!=2)throw new Exception("Archive source modifiée.");
            }
            finally{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}
            GD.Print("NOOOLUTH_LAB_ARCHIVE_OK : reprise native du sous-sol, archives et inventaire conservés.");
            GD.Print("NOOOLUTH_LAB_OK : trois niveaux, habitants, briefing en trois scènes, carte guidée, prévisions verrouillées, équipement, météo et reprise.");
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
