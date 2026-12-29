using Godot;

public partial class NoOoluth
{
    CanvasLayer? dreamCanvas;
    MinaDreamMap? dreamMap;
    SideBattle? dreamBattle;
    bool DreamActive=>dreamCanvas!=null;
    void EnterMinaDreamFromSleep()
    {
        NativeProfile.NoOoluth.RememberHotelNight(true);Checkpoint();BeginMinaDream();
    }
    void BeginMinaDream()
    {
        if(DreamActive)return;
        // The real party and room stay in place, frozen, behind the dream.
        hotelCanvas!.Hide();hud.Hide();dreamCanvas=new CanvasLayer{Name="MinaDream",Layer=3};AddChild(dreamCanvas);
        dreamMap=new MinaDreamMap(reduced,NativeProfile.NoOoluth.MinaDreamDuelFinished,StartMinaDreamDuel);
        dreamCanvas.AddChild(dreamMap);cityFilmWait=0;
        if(NativeProfile.NoOoluth.MinaDreamDuelFinished)BeginDreamClosing();
    }
    void StartMinaDreamDuel()
    {
        if(dreamBattle!=null||NativeProfile.NoOoluth.MinaDreamDuelFinished)return;
        dreamMap!.Hide();cityFilmWait=0;dreamBattle=BattleScreen.CreateMinaDream(inventory);
        dreamBattle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        dreamBattle.Finished+=status=>{if(status!="ScriptedDefeat")throw new InvalidOperationException("Issue inattendue du rêve.");CallDeferred(nameof(FinishMinaDreamDuel));};
        dreamCanvas!.AddChild(dreamBattle);dreamBattle.GrowHorizontal=Control.GrowDirection.End;dreamBattle.GrowVertical=Control.GrowDirection.End;dreamBattle.Size=MinaDreamMap.Extent;dreamBattle.Position=Vector2.Zero;
    }
    void FinishMinaDreamDuel()
    {
        if(dreamBattle==null)return;
        dreamBattle.QueueFree();dreamBattle=null;NativeProfile.NoOoluth.RememberMinaDreamDuel();Checkpoint();
        dreamMap!.ReturnFromDuel();BeginDreamClosing();
    }

    async void VerifyMinaDream()
    {
        try
        {
            MinaDreamProof.Verify();
            NativeProfile.NoOoluth.FinishOpening();NativeProfile.NoOoluth.RememberCityArrival(2);SyncStoryBarriers(terrain);
            var before=System.Text.Json.JsonSerializer.Serialize(inventory.Export());
            pose=new(NoOoluthHotelLayout.CityDoor,NoOoluthTerrain.Ground);focus=Foot;UpdateProgress(false);
            EnterHotel(0,NoOoluthHotelLayout.Entry);
            hotel!.Mount(0,new Vector2(438,339));hotel.InputEvent(new InputEventKey{Pressed=true,Keycode=Key.E});
            for(int i=0;i<80&&HotelTalking&&!hotelSleepChoice;i++)AdvanceHotelSpeech();
            if(!hotelSleepChoice)throw new Exception("Le rêve doit débuter par l’aubergiste.");
            AcceptHotelSleep();
            for(int i=0;i<1200&&!DreamActive;i++)hotel.Tick(.06f,currentClimate,false);
            if(!DreamActive||dreamMap==null||dreamMap.LayerCount!=16||!NativeProfile.NoOoluth.HotelDreamPending||NativeProfile.NoOoluth.HotelFloor!=1)
                throw new Exception("Le fondu du coucher ne conduit pas au rêve.");
            if(!MinaDreamMap.Walkable(MinaDreamMap.Spawn)||MinaDreamMap.Walkable(new Vector2(0,0)))
                throw new Exception("Collision de plateforme invalide.");
            var folder=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--mina-dream-capture="))?.Split('=',2)[1];
            async Task Capture(string name)
            {
                if(folder==null||DisplayServer.GetName()=="headless")return;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(folder,name+".png"));
            }
            for(int i=0;i<30;i++)dreamMap.Tick(.06f,false);await Capture("plateforme");
            var click=dreamMap.GetGlobalTransformWithCanvas()*(MinaDreamMap.EyeFoot-new Vector2(0,110));
            dreamMap.InputEvent(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=click});
            for(int i=0;i<400&&dreamBattle==null;i++)dreamMap.Tick(.06f,false);
            if(dreamBattle==null)throw new Exception("Interaction avec l’Œil inaccessible.");
            GD.Print($"MINA_DREAM_VIEWPORT {dreamBattle.Position} {dreamBattle.Size} {dreamBattle.GetGlobalTransformWithCanvas()}");
            dreamBattle.VerifyMonsterLiveAtlases();
            dreamBattle.RevealDreamProof();await Capture("dialogue");
            bool captured=false,closingCaptured=false,bearCaptured=false;
            for(int i=0;i<800&&!dreamBattle.DreamBattleEnded;i++)
            {
                dreamBattle.AdvanceDreamProof(.08f);
                if(!bearCaptured&&dreamBattle.DreamBattleBearContact){bearCaptured=true;await Capture("ourson-contact");}
                if(!captured&&dreamBattle.DreamBattleGazeVisible){captured=true;await Capture("regard-infini");}
                if(!closingCaptured&&dreamBattle.DreamBattleClosingLine){closingCaptured=true;dreamBattle.RevealDreamProof();await Capture("monologue");}
            }
            if(!dreamBattle.DreamBattleEnded||!bearCaptured||!captured||!closingCaptured)throw new Exception("Le combat narratif est bloqué.");
            await Capture("defaite");dreamBattle._UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            for(int i=0;i<4&&dreamBattle!=null;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(dreamBattle!=null)throw new Exception("Le bouton Continuer n’a pas rendu la plateforme.");
            for(int i=0;i<30;i++)dreamMap.Tick(.06f,false);await Capture("retour");
            if(!dreamMap.DuelFinished||!NativeProfile.NoOoluth.MinaDreamDuelFinished||
                !NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).MinaDreamDuelFinished||
                before!=System.Text.Json.JsonSerializer.Serialize(inventory.Export()))
                throw new Exception("Retour au rêve ou conservation de l’inventaire et des PV invalide.");
            await VerifyWakeFlow(Capture);
            if(before!=System.Text.Json.JsonSerializer.Serialize(inventory.Export()))throw new Exception("Le réveil a altéré l’inventaire réel.");
            VerifyRepeatHotelRest();
            GD.Print("MINA_DREAM_FLOW_OK : coucher, carte, interaction, vrai SideBattle, retour, réveil, quête et sauvegarde.");GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
