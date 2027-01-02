using Godot;

public partial class NoOoluth
{
    NoOoluthHotel? hotel;
    CanvasLayer? hotelCanvas;
    NativeConversationOverlay? hotelDialog;
    bool HotelTalking=>hotelDialog?.Visible==true;
    bool HotelSleeping=>hotel?.Sleeping==true;
    bool hotelSleepChoice;
    void OfferHotelSleep(){hotelSleepChoice=true;hotelDialog!.Present("Althéa",NativeProfile.NoOoluth.MinaDreamWakeFinished?"Souhaitez-vous dormir ? Vous serez en pleine forme à la prochaine saison.":"Souhaitez-vous vous reposer pour la nuit ?","",NoOoluthResidentArt.Portrait(0),true);}
    void DeclineHotelSleep(){hotelSleepChoice=false;CloseHotelSpeech();Checkpoint();}
    void AcceptHotelSleep()
    {
        if(!hotelSleepChoice||hotel==null)return;
        hotelSleepChoice=false;CloseHotelSpeech();if(veil.Active)veil.Toggle();
        if(NativeProfile.NoOoluth.MinaDreamWakeFinished)
        {
            if(pendingClimate!=null||regionalPreparing!=null)return;
            hotel.BeginSleep(CompleteRepeatHotelSleep);return;
        }
        NativeProfile.NoOoluth.RememberHotelNight(false);Checkpoint();hotel.BeginSleep(EnterMinaDreamFromSleep);
    }
    string[] RestingParty=>NativeProfile.NoOoluth.HizumiMissing?["porteur","thomas","mina"]:["porteur","thomas","mina","mane"];
    void CompleteRepeatHotelSleep()
    {
        if(!HotelSleeping||!NativeProfile.NoOoluth.MinaDreamWakeFinished)return;
        inventory.RestoreAtInn(RestingParty);AdvanceOneSeason(true);
        hotel!.FinishRepeatSleep();Checkpoint();
        GD.Print("NOOOLUTH_HOTEL_SEASON_REST_OK : saison suivante, PV/PM restaurés, rêve non rejoué.");
    }
    int hotelResident=-1;bool hotelCurrencyLine;
    readonly DialogueCursor<NoOoluthHotelConversations.Line> hotelSpeech=new(l=>NativeProfile.Dialogue(l.Text),NativeUi.Paginate);
    NoOoluthHotelConversations.Line[] hotelLines=>hotelSpeech.Lines;
    string[] hotelPages=>hotelSpeech.Pages;
    int hotelLine=>hotelSpeech.LineIndex;
    int hotelPage=>hotelSpeech.PageIndex;
    readonly Dictionary<string,Texture2D> hotelPortraits=[];
    void HotelSpeak(int id)=>BeginHotelSpeech(id,false);
    void HotelCurrencySpeech(int id){if(veil.Active)veil.Toggle();hotel?.SetVeil(false);BeginHotelSpeech(id,true);}
    void BeginHotelSpeech(int id,bool currency)
    {
        if(hotel==null||HotelTalking)return;
        hotelDialog??=new NativeConversationOverlay(GetViewportRect().Size);
        if(hotelDialog.GetParent()==null){hud.AddChild(hotelDialog);hotelDialog.GuiInput+=e=>{if(!hotelSleepChoice&&e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceHotelSpeech();};hotelDialog.AddChoice("Dormir",AcceptHotelSleep);hotelDialog.AddChoice("Pas maintenant",DeclineHotelSleep);}
        hotelResident=id;hotelCurrencyLine=currency;
        NoOoluthHotelConversations.Line[] lines=currency?[new(NoOoluthHotelConversations.Speaker.Resident,"Oh, vous avez trouvé des éclats du Palais ? Chanceux. C’est la monnaie de notre ville. Avec ça, vous pourrez commercer avec les habitants et acheter des objets. Profitez, et ne le dites pas trop fort, les propriétaires pourraient encore être ici.")]:NativeProfile.NoOoluth.MinaDreamWakeFinished&&id is 0 or 6?NoOoluthTownConversations.HotelMorning(id):NoOoluthHotelConversations.Start(id,NativeProfile.NoOoluth.HotelDialogueSeen(id)&&!(id==7&&NativeProfile.NoOoluth.CityArrivalStep==1));
        if(!hotelSpeech.Start(lines)){CloseHotelSpeech();return;}
        hotel.StageConversation(id,hotelLines);BeginHotelLine();hotelDialog.Show();
    }
    void BeginHotelLine()
    {
        var line=hotelSpeech.Current;
        hotel?.SetGesture(line.Motion);PresentHotelPage();
    }
    void PresentHotelPage()
    {
        var line=hotelSpeech.Current;Texture2D? portrait=null;
        if(NoOoluthHotelConversations.Portrait(line.Who) is {} key)
        {
            if(!hotelPortraits.TryGetValue(key,out portrait)){portrait=GD.Load<Texture2D>($"res://assets/{key}-neutral.webp");hotelPortraits[key]=portrait;}
        }
        else if(line.Who==NoOoluthHotelConversations.Speaker.Resident)portrait=NoOoluthResidentArt.Portrait(hotelResident);
        hotelDialog!.Present(NoOoluthHotelConversations.Name(hotelResident,line.Who),hotelPages[hotelPage],"E / Entrée · Continuer",portrait,false);
    }
    void AdvanceHotelSpeech()
    {
        if(!HotelTalking||hotelSleepChoice)return;
        var move=hotelSpeech.Advance();
        if(move==DialogueCursor<NoOoluthHotelConversations.Line>.Move.Page){PresentHotelPage();return;}
        if(move==DialogueCursor<NoOoluthHotelConversations.Line>.Move.Line){BeginHotelLine();return;}
        if(move!=DialogueCursor<NoOoluthHotelConversations.Line>.Move.Completed)return;
        if(hotelCurrencyLine){NativeProfile.NoOoluth.RememberHotelCurrencyLesson();hotel!.ReturnCurrencyResident();}else {NativeProfile.NoOoluth.RememberHotelDialogue(hotelResident);if(hotelResident==7&&NativeProfile.NoOoluth.CityArrivalStep==1)NativeProfile.NoOoluth.RememberCityArrival(2);if(hotelResident==0&&(!NativeProfile.NoOoluth.HotelNightAccepted||NativeProfile.NoOoluth.MinaDreamWakeFinished)){OfferHotelSleep();return;}}CloseHotelSpeech();Checkpoint();
    }
    void CloseHotelSpeech(){hotelSleepChoice=false;hotelDialog?.Hide();hotel?.EndConversation();hotelResident=-1;hotelCurrencyLine=false;hotelSpeech.Clear();}
    bool HotelActive=>hotel!=null;
    bool HotelDoorNear=>!HotelActive&&regionId=="city"&&ForestContact(NoOoluthHotelLayout.CityDoor);
    bool HotelDoorClick(Vector2 at)
    {
        if(HotelActive||regionId!="city"||at.DistanceTo(NoOoluthHotelLayout.CityDoor+new Vector2(0,-95))>140)return false;
        Go(NoOoluthHotelLayout.CityDoor);
        return true;
    }
    void EnterHotel(int floor,Vector2 interior)
    {
        StopTownExchange();
        if(HotelActive)return;
        StopMovement();arts.CancelContext();if(veil.Active)veil.Toggle();veilTint.Hide();veilGround.Hide();
        world.Hide();cartography.HideForCinematic(true);artsButton.Hide();
        hotelCanvas=new CanvasLayer{Name="HotelInterior",Layer=1};AddChild(hotelCanvas);
        hotel=new NoOoluthHotel((f,p)=>{int old=NativeProfile.NoOoluth.HotelFloor;NativeProfile.NoOoluth.RememberHotel(f,p);if(old>=0&&old!=f)Checkpoint();},LeaveHotel,HotelSpeak,reduced,()=>inventory,Checkpoint,HotelCurrencySpeech,()=>connected?inventory:null);hotelCanvas.AddChild(hotel);
        hotel.Mount(floor,interior);hotel.Tick(0,currentClimate,false,NightAmount,DawnAmount,DuskAmount);UpdateNightFilter();hud.QueueRedraw();Checkpoint();
        if(floor==0&&inventory.HotelCrystalCollected&&!NativeProfile.NoOoluth.HotelCurrencyExplained)hotel.BeginCurrencyApproach();
        else if(NativeProfile.NoOoluth.HotelDreamPending)BeginMinaDream();
        else if(NativeProfile.NoOoluth.HotelNightAccepted&&!NativeProfile.NoOoluth.MinaDreamWakeFinished)hotel.BeginSleep(EnterMinaDreamFromSleep);
        else if(floor==0&&NativeProfile.NoOoluth.CityArrivalStep==1)BeginHotelSpeech(7,false);
    }
    void LeaveHotel()
    {
        if(hotel==null)return;CloseHotelSpeech();if(veil.Active)veil.Toggle();NativeProfile.NoOoluth.RememberHotel(-1,Vector2.Zero);
        hotelCanvas!.QueueFree();hotelCanvas=null;hotel=null;world.Show();cartography.HideForCinematic(false);StopMovement();
        pose=terrain.RecoverPose(new(NoOoluthHotelLayout.CityDoor+new Vector2(0,40),NoOoluthTerrain.Ground),terrain.Arrival);focus=pose.Foot;
        UpdateProgress(false);Layout(0,0);Checkpoint();
    }
    async Task VerifyHotelDialogueReplay(string? output)
    {
        foreach(int id in new[]{2,3,4,5,0,1,6})
        {
            hotel!.Mount(id==6?1:0,id==6?new Vector2(1020,411):new Vector2(815,534));
            hotel.VerifyTalkAt(id,currentClimate,()=>HotelTalking);
            if(!HotelTalking||hotelLines.Length!=NoOoluthHotelConversations.Start(id,false).Length)throw new Exception("Dialogue initial invalide "+id);
            if(id==4&&hotel.CastCount!=2)throw new Exception("Mina et Satyr ne sont pas présents.");
            int pages=0;while(HotelTalking&&pages++<200){
                if(output!=null&&DisplayServer.GetName()!="headless"&&hotelPage==0&&((id==4&&hotelLines[hotelLine].Motion==NoOoluthHotelConversations.Gesture.ShowOurson)||(id==2&&hotelLine==4)||(id==5&&hotelLine==4)))
                {
                    hotel.Tick(.36f,currentClimate,false);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,$"dialogue-{NoOoluthHotelConversations.Get(id).Id}.png"));
                }
                if(hotelSleepChoice)DeclineHotelSleep();else AdvanceHotelSpeech();
            }
            if(HotelTalking||!NativeProfile.NoOoluth.HotelDialogueSeen(id))throw new Exception("Dialogue non terminé "+id);
            var snapshot=NativeProfile.NoOoluth.Export();if(!NoOoluthProgress.Restore(snapshot).HotelDialogueSeen(id))throw new Exception("Rejeu perdu à la reprise.");
            hotel.InputEvent(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(!HotelTalking||!hotelLines.SequenceEqual(NoOoluthHotelConversations.Start(id,true)))throw new Exception("Rejeu incorrect "+id);
            while(HotelTalking&&pages++<400){if(hotelSleepChoice)DeclineHotelSleep();else AdvanceHotelSpeech();}
            if(HotelTalking||hotel.CastCount!=0)throw new Exception("Exploration non rendue.");
        }
        GD.Print("NOOOLUTH_HOTEL_DIALOGUE_REPLAY_OK : sept habitants, pagination, groupes et mémoire des dialogues vérifiés.");
    }
    static Vector2 NoOoluthHotelLootTestFoot()=>NoOoluthHotel.CrystalFoot+new Vector2(30,0);
    async void VerifyHotel()
    {
        try
        {
            NoOoluthHotelLayout.Verify();NoOoluthHotelConversations.Verify();NoOoluthHotelLootProof.VerifyApple();
            pose=GroundAt(NoOoluthHotelLayout.CityDoor+Vector2.Down*55);focus=Foot;UpdateProgress(false);
            string? output=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-hotel-capture="))?.Split('=',2)[1];
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(HotelActive)throw new Exception("E ne doit pas entrer dans l’hôtel.");
            if(!Go(NoOoluthHotelLayout.CityDoor))throw new Exception("Seuil hôtel inaccessible.");
            for(int i=0;i<200&&!HotelActive;i++)Tick(.05f,false);
            if(!HotelActive)throw new Exception("L’hôtel doit s’ouvrir par marche sur la flèche.");
            QueueRegionalClimate(NoOoluthWeather.Climate.Storm);
            for(int i=0;i<1200&&currentClimate!=NoOoluthWeather.Climate.Storm;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(currentClimate!=NoOoluthWeather.Climate.Storm||!HotelActive)throw new Exception("Le climat ne change pas réellement depuis l'hôtel.");
            await VerifyHotelDialogueReplay(output);CloseHotelSpeech();
            // Capture both sides of the very same independent sofa. The foot
            // must remain legal and the depth order must reverse with the actor.
            foreach(var (label,at) in new[]{("canape-derriere",new Vector2(350,445)),("canape-devant",new Vector2(350,507))})
            {
                hotel!.Mount(0,at);hotel.CaptureClimatePhase(currentClimate);hotel.VerifyDepth();
                if(hotel.Foot.DistanceTo(at)>1)throw new Exception("Appui de test profondeur inaccessible : "+label);
                if(output!=null&&DisplayServer.GetName()!="headless")
                {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,label+".png"));}
            }
            // Actual hidden pickup, exact wallet credit, moving resident and unique tutorial.
            hotel!.Mount(0,NoOoluthHotelLootTestFoot());hotel.SetVeil(false);
            if(hotel.CanRevealCrystal||inventory.PalaceShards!=0)throw new Exception("Cristal visible sans voile.");
            if(!veil.Toggle())throw new Exception("Voile hôtel inaccessible.");hotel.SetVeil(true);
            if(!hotel.CanRevealCrystal)throw new Exception("Cristal hors portée.");
            if(output!=null&&DisplayServer.GetName()!="headless")
            {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,"cristal-voile.png"));}
            hotel.VerifyLootApproach(true,currentClimate);
            if(inventory.LastGains is not [{Owner:"character.player.self",Amount:10}]||inventory.PalaceShards!=15||!inventory.HotelCrystalCollected||!HotelTalking||inventory.CollectHotelCrystal())throw new Exception("Crédit cristal ou dialogue invalide.");
            if(output!=null&&DisplayServer.GetName()!="headless")
            {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,"monnaie-palais.png"));}
            while(HotelTalking){if(hotelSleepChoice)DeclineHotelSleep();else AdvanceHotelSpeech();}
            if(!NativeProfile.NoOoluth.HotelCurrencyExplained||NativePrologueInventory.Restore(inventory.Export()).PalaceShards!=15)throw new Exception("Reprise monnaie invalide.");
            hotel.Mount(0,NoOoluthHotel.AppleReach);hotel.VerifyLootApproach(false,currentClimate);
            if(inventory.Count(Leds.GameEngine.Domain.Runs.HotelFinds.AppleKey)!=1||inventory.Collect(NativePrologueInventory.HotelAppleSite)!=null)throw new Exception("Pomme non unique.");
            // Le Voile est désormais gratuit : créer un déficit de PM explicite
            // dans cette preuve de soin, indépendamment de la collecte du cristal.
            var appleBag=inventory.Export();inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(appleBag with{Mana=Math.Max(0,inventory.MaxMana-5)});
            for(int frame=0;frame<3;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!BaseFree||!notebookButton.Visible)throw new Exception($"Carnet verrouillé : {BaseFree} {HotelTalking} {HotelSleeping} {hotel.CurrencyBusy} {notebookButton.Visible}");notebook.OpenHotelLootProof();
            if(output!=null&&DisplayServer.GetName()!="headless")
            {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,"pomme-inventaire.png"));}
            notebook.VerifyHotelLootMenu();
            GD.Print("NOOOLUTH_HOTEL_LOOT_OK : cristal sous voile, 15 éclats, intervention unique, pomme table et reprise.");LeaveHotel();
            foreach(var state in Enum.GetValues<NoOoluthWeather.Climate>())
            {
                if(currentClimate!=state&&!ApplyClimate(state))throw new Exception("Climat bloqué à l'hôtel.");
                EnterHotel(0,NoOoluthHotelLayout.Entry);
                if(!HotelActive||hotel!.LayerCount!=16)throw new Exception("Hôtel non monté.");
                hotel.VerifyTravel(NoOoluthHotelLayout.GroundStairs,1,state);
                if(hotel.NearStair||hotel.Floor!=1)throw new Exception("Descente automatique déclenchée sur le tapis.");
                hotel.VerifyTravel(NoOoluthHotelLayout.UpperStairs,0,state);
                hotel.Mount(0,new Vector2(438,339));if(hotel.NearbyHint?.StartsWith("Parler à ")!=true)throw new Exception("Invite absente à l’hôtel.");hotel.InputEvent(new InputEventKey{Pressed=true,Keycode=Key.E});
                if(!HotelTalking||hotelPages.Length==0||hotelPages.SelectMany(p=>p.Split('\n')).Any(l=>ThemeDB.FallbackFont.GetStringSize(l,HorizontalAlignment.Left,-1,NativeUi.DialogueFontSize).X>NativeUi.DialogueWidth))throw new Exception("Dialogue aubergiste invalide.");
                if(output!=null&&state==NoOoluthWeather.Climate.Storm&&DisplayServer.GetName()!="headless")
                {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,"aubergiste.png"));}
                CloseHotelSpeech();
                for(int f=0;f<2;f++)
                {
                    hotel!.Mount(f,f==0?new Vector2(815,534):new Vector2(820,405));hotel.CaptureClimatePhase(state);hotel.VerifyResidents();hotel.VerifyDepth();if(hotel.LayerCount!=16)throw new Exception("Couche hôtel vide.");
                    var snapshot=NativeProfile.NoOoluth.Export();if(!NoOoluthProgress.Valid(snapshot)||!NoOoluthProgress.Equivalent(snapshot,NoOoluthProgress.Restore(snapshot).Export()))throw new Exception("Reprise hôtel invalide.");
                    if(output!=null&&DisplayServer.GetName()!="headless")
                    {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,$"{ClimateKey(state)}-{f}.png"));}
                }
                LeaveHotel();if(HotelActive||!terrain.Can(Foot))throw new Exception("Sortie hôtel invalide.");
            }
            EnterHotel(0,NoOoluthHotelLayout.Entry);hotel!.Mount(0,new Vector2(438,339));hotel.InputEvent(new InputEventKey{Pressed=true,Keycode=Key.E});
            for(int i=0;i<80&&HotelTalking&&!hotelSleepChoice;i++)AdvanceHotelSpeech();
            if(!hotelSleepChoice)throw new Exception("Choix chambre absent.");AcceptHotelSleep();
            bool allSleeping=false;for(int i=0;i<1200&&HotelSleeping&&!DreamActive;i++)
            {
                hotel!.Tick(.06f,currentClimate,false);
                if(!allSleeping&&hotel.SleepHeadsVisible==3){allSleeping=true;if(output!=null&&DisplayServer.GetName()!="headless")
                    {await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(output,"sommeil.png"));}}
            }
            if(!allSleeping||(!DreamActive&&HotelSleeping)||!NativeProfile.NoOoluth.HotelDreamPending||!NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).HotelDreamPending)throw new Exception("Scène sommeil ou raccord rêve invalide.");
            GD.Print("NOOOLUTH_HOTEL_SLEEP_OK : acceptation, déplacement, trois lits, fondu et état rêve.");
            GD.Print("NOOOLUTH_HOTEL_OK : douze états, reprises et accès permanents.");GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
