using Godot;

public partial class NoOoluth
{
    // Step 3 is a resumable narrative checkpoint. The unheard part of the
    // dream is intentionally never serialized as dialogue, audio or captions.
    int dreamClosingPhase,wakePhase,wakeLine,wakePage;
    float dreamClosingTime,wakeTime;
    ColorRect? dreamClosingFade;
    NativeConversationOverlay? dreamClosingDialog,wakeDialog;
    string[] wakePages=[],dreamClosingPages=[];
    int dreamClosingPage;
    bool DreamClosing=>dreamClosingPhase!=0;
    bool WakeActive=>wakePhase!=0;
    static readonly (NoOoluthHotelConversations.Speaker Who,string Text)[] WakeLines=[
        (NoOoluthHotelConversations.Speaker.Mina,"Satyr !"),
        (NoOoluthHotelConversations.Speaker.Satyr,"Mina ? Qu’est-ce qu’il y a ?"),
        (NoOoluthHotelConversations.Speaker.Mina,"Je l’ai vu… L’Œil. Il connaissait mon prénom."),
        (NoOoluthHotelConversations.Speaker.Satyr,"Qu’est-ce qu’il t’a dit ?"),
        (NoOoluthHotelConversations.Speaker.Mina,"Qu’Hizumi allait bien. Mais il n’a pas voulu me la rendre."),
        (NoOoluthHotelConversations.Speaker.Mina,"Je suis certaine que le rêve a duré bien plus longtemps… mais je n’arrive pas à m’en souvenir."),
        (NoOoluthHotelConversations.Speaker.Porteur,"Alors elle est peut-être encore en vie. Nous devons retourner dans la forêt."),
        (NoOoluthHotelConversations.Speaker.Satyr,"Pas à l’aveugle. Allons trouver Moteno. Si les habitants savent anticiper les changements climatiques, nous devons apprendre à nous déplacer dans cette forêt.")
    ];
    void BeginDreamClosing()
    {
        if(DreamClosing)return;
        dreamClosingPhase=1;dreamClosingTime=0;
        dreamClosingDialog=new NativeConversationOverlay(GetViewportRect().Size){ZIndex=2000};dreamCanvas!.AddChild(dreamClosingDialog);
        dreamClosingDialog.Hide();dreamClosingDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceDreamClosingDialogue();};
        dreamClosingFade=new ColorRect{Color=Colors.Transparent,Size=GetViewportRect().Size,MouseFilter=Control.MouseFilterEnum.Ignore,ZIndex=3100};dreamCanvas.AddChild(dreamClosingFade);
    }
    void TickDreamClosing(float dt)
    {
        dreamClosingTime+=dt;dreamMap!.Tick(dt,false);
        if(dreamClosingPhase==1)
        {
            dreamMap.ApproachMinaAfterDuel(Mathf.SmoothStep(0,1,Mathf.Clamp((dreamClosingTime-1)/1.8f,0,1)));
            if(dreamClosingTime>=3.1f){dreamClosingPhase=2;dreamClosingTime=0;dreamClosingPages=NativeUi.Paginate("Je ne t’ai pas amenée ici pour me battre avec toi. J’aurais simplement aimé que tu m’écoutes.").ToArray();dreamClosingPage=0;PresentDreamClosingPage();dreamClosingDialog!.Show();}
        }
        else if(dreamClosingPhase==3)
        {
            dreamClosingFade!.Color=new Color(0,0,0,Mathf.Clamp(dreamClosingTime/1.1f,0,1));
            if(dreamClosingTime>=2.25f)BeginHotelWake();
        }
    }
    void PresentDreamClosingPage()=>dreamClosingDialog!.Present("L’Œil",dreamClosingPages[dreamClosingPage],"E / Entrée · Continuer",GD.Load<Texture2D>("res://assets/mina-dream/eye.png"),false);
    void AdvanceDreamClosingDialogue()
    {
        if(dreamClosingPhase!=2)return;
        if(++dreamClosingPage<dreamClosingPages.Length){PresentDreamClosingPage();return;}
        dreamClosingDialog!.Hide();dreamClosingPhase=3;dreamClosingTime=0;
    }
    void DreamClosingInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))AdvanceDreamClosingDialogue();
    }
    void BeginHotelWake()
    {
        // The chief asked everyone to stay sheltered through the storm. The
        // night ends at the next actual calm period, not at a painted/faked
        // weather state. A resumed Step 3 checkpoint already in calm does
        // not advance the clock a second time.
        if(currentClimate!=NoOoluthWeather.Climate.Calm||astronomy.Current!=NoOoluthWeather.Climate.Calm)
        {
            var next=astronomy.Forecast().First(p=>p.Climate==NoOoluthWeather.Climate.Calm);
            astronomy=new NoOoluthAstronomy(next.StartHour,0);NativeProfile.NoOoluth.RememberAstronomy(astronomy.Hour,astronomy.Seconds);BeginScriptedSeasonDay();
            if(currentClimate!=NoOoluthWeather.Climate.Calm&&!ApplyClimate(NoOoluthWeather.Climate.Calm))throw new InvalidOperationException("La cité ne peut pas retrouver son accalmie.");
        }
        inventory.RestoreAtInn(RestingParty);Checkpoint();
        dreamCanvas!.QueueFree();dreamCanvas=null;dreamMap=null;dreamClosingDialog=null;dreamClosingFade=null;dreamClosingPhase=0;
        hotelCanvas!.Show();hud.Show();notebookButton.Hide();menuButton.Hide();artsButton.Hide();mapButton.Hide();hotel!.BeginWake();
        wakePhase=1;wakeTime=0;wakeLine=0;wakePage=0;
        wakeDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(wakeDialog);
        wakeDialog.Hide();wakeDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceWakeDialogue();};
    }
    void TickWake(float dt)
    {
        wakeTime+=dt;hotel!.Tick(dt,currentClimate,false,NightAmount,DawnAmount,DuskAmount);
        if((wakePhase==1&&hotel.WakeMinaReady)||(wakePhase==4&&hotel.WakeSatyrReady)){wakePhase=2;wakeTime=0;PresentWakeLine();}
        else if(wakePhase==3&&hotel.WakePorteurReady){wakePhase=2;wakeTime=0;PresentWakeLine();}
        hud.QueueRedraw();
    }
    void PresentWakeLine()
    {
        var line=WakeLines[wakeLine];wakePages=NativeUi.Paginate(NativeProfile.Dialogue(line.Text)).ToArray();wakePage=0;PresentWakePage();wakeDialog!.Show();
    }
    void PresentWakePage()
    {
        var line=WakeLines[wakeLine];var key=NoOoluthHotelConversations.Portrait(line.Who)!;
        wakeDialog!.Present(NoOoluthHotelConversations.Name(0,line.Who),wakePages[wakePage],"E / Entrée · Continuer",GD.Load<Texture2D>($"res://assets/{key}-neutral.webp"),false);
    }
    void AdvanceWakeDialogue()
    {
        if(wakePhase!=2)return;
        if(++wakePage<wakePages.Length){PresentWakePage();return;}
        if(++wakeLine==WakeLines.Length){FinishHotelWake();return;}
        if(wakeLine==1){wakeDialog!.Hide();wakePhase=4;hotel!.WakeSatyr();return;}
        if(wakeLine==6){wakeDialog!.Hide();wakePhase=3;hotel!.WakePorteur();return;}
        PresentWakeLine();
    }
    void WakeInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))AdvanceWakeDialogue();
        GetViewport().SetInputAsHandled();
    }
    void FinishHotelWake()
    {
        wakeDialog!.Hide();wakeDialog.QueueFree();wakeDialog=null;
        hotel!.FinishWake();wakePhase=0;NativeProfile.NoOoluth.RememberMinaDreamWake();SyncStoryBarriers(terrain);RefreshClimateMap();NativeProfile.QuestNotices.Inform("Mise à jour du suivi de quête principal");Checkpoint();hud.QueueRedraw();cityFilmWait=0;
    }
    async Task VerifyWakeFlow(Func<string,Task>? capture=null)
    {
        // Also verify resumption of the older Step 3 save, which was the
        // previous release's end-of-content state.
        var prior=NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export());
        if(!prior.MinaDreamDuelFinished||prior.MinaDreamWakeFinished||!prior.HotelDreamPending)throw new Exception("Reprise avant le réveil incorrecte.");
        for(int i=0;i<200&&dreamClosingPhase!=2;i++)TickDreamClosing(.06f);
        if(dreamClosingPhase!=2)throw new Exception("Dernière réplique de l’Œil inaccessible.");
        if(capture!=null)await capture("oeil-apres-duel");
        while(dreamClosingPhase==2)AdvanceDreamClosingDialogue();
        for(int i=0;i<120&&!WakeActive;i++)TickDreamClosing(.06f);
        if(!WakeActive||DreamActive||BaseFree)throw new Exception("Fondu du réveil incorrect.");
        for(int i=0;i<300&&wakePhase!=2;i++)TickWake(.06f);
        if(wakePhase!=2)throw new Exception("Mina ne se réveille pas.");
        bool memory=false;
        for(int i=0;i<300&&WakeActive;i++)
        {
            if(wakePhase==2){if(wakeLine==5&&!memory){memory=true;if(capture!=null)await capture("souvenir-manquant");}AdvanceWakeDialogue();}
            else TickWake(.06f);
        }
        var restored=NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export());
        if(!memory||WakeActive||DreamActive||HotelSleeping||!restored.MinaDreamWakeFinished||restored.HotelDreamPending||restored.HotelFloor!=1||
           CurrentCityObjective!="Rejoindre le laboratoire de Moteno"||!NoOoluthHotelLayout.Can(1,hotel!.Foot))throw new Exception("Exploration, souvenir ou quête non raccordés.");
        if(capture!=null)await capture("objectif-moteno");
        // Reopening the hotel from a completed checkpoint must not restart sleep.
        var foot=hotel.Foot;LeaveHotel();EnterHotel(1,foot);
        if(DreamActive||WakeActive||HotelSleeping)throw new Exception("Le rêve achevé se rejoue.");
        GD.Print("MINA_DREAM_WAKE_OK : secret hors champ, trois héros, reprise et objectif Moteno.");
    }
    void VerifyRepeatHotelRest()
    {
        // A subsequent ordinary inn night always reaches the next 06:00,
        // even if the group starts early in the morning or late at night.
        foreach(float bedtime in new[]{24f-1f/60f,1f/60f,1f,16f})
        {
            var bag=inventory.Export();inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(bag with{Vitality=1,Mana=0,Companions=bag.Companions!.Select(c=>c with{Vitality=c.Key=="mina"?0:1,Mana=0}).ToArray()});
            var previousDay=NativeProfile.NoOoluth.SeasonDay;NativeProfile.NoOoluth.RememberSeason(previousDay,bedtime*NoOoluthSeasonClock.HourSeconds);
            var expected=astronomy.ForecastSeasons()[0];
            hotel!.Mount(0,new Vector2(438,339));hotel.VerifyTalkAt(0,currentClimate,()=>HotelTalking);
            while(HotelTalking&&!hotelSleepChoice)AdvanceHotelSpeech();if(!hotelSleepChoice)throw new Exception("Aubergiste sans repos rejouable.");
            AcceptHotelSleep();for(int i=0;i<1400&&HotelSleeping;i++)hotel.Tick(.06f,currentClimate,false,NightAmount,DawnAmount,DuskAmount);
            if(HotelSleeping||DreamActive||WakeActive||NativeProfile.NoOoluth.SeasonDay!=previousDay+1||NativeProfile.NoOoluth.SeasonElapsed!=0||NoOoluthSeasonClock.Clock(NativeProfile.NoOoluth.SeasonElapsed)!="06:00"||currentClimate!=expected.Climate||astronomy.Hour!=expected.StartHour)throw new Exception("Une nuit doit passer exactement une saison et finir à 6 h.");
            if(RestingParty.Any(key=>inventory.VitalityFor(key)!=inventory.MaxVitalityFor(key)||inventory.ManaFor(key)!=inventory.MaxManaFor(key)))throw new Exception("Repos incomplet du groupe.");
            if(NativeProfile.NoOoluth.HizumiMissing&&(inventory.VitalityFor("mane")!=1||inventory.ManaFor("mane")!=0))throw new Exception("Le repos ne doit pas soigner Hizumi absente.");
            var checkpoint=NativeProfile.NoOoluth.Export();if(!NoOoluthProgress.Equivalent(checkpoint,NoOoluthProgress.Restore(checkpoint).Export()))throw new Exception("Jour et heure perdus après repos.");
        }
        GD.Print("NOOOLUTH_HOTEL_REPEAT_REST_OK : coucher 05 h 59 / 06 h 01 / 07 h / 22 h, 06 h le lendemain, une saison, PV/PM et K.O. restaurés, absente inchangée.");
    }
}
