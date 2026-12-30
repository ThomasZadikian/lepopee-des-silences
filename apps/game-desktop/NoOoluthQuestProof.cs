using Godot;

// Reproducible, isolated in-engine example of the approved register. No user
// save is read or written; the existing campaign stores remain authoritative.
public partial class NoOoluth
{
    async void VerifyQuestRegister()
    {
        SetProcess(false);
        try
        {
            inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(NoOoluthSaveProof.CompletedFixture().Bag);
            var p=NativeProfile.NoOoluth;
            p.FinishOpening();p.RememberCityArrival(2);p.RememberHotelNight(true);p.RememberMinaDreamDuel();
            p.RememberMinaDreamWake();p.RememberCityLabBriefing();SyncStoryBarriers(terrain);
            connected=true;GrantNarrativeExplorerEquipment();
            p.ObserveConvoy(NoOoluthProgress.Convoy.Wake);
            inventory.Quests.Discover("pump");
            p.TraceCalf(NoOoluthProgress.Track.Roof);
            var projected=ReadQuests();
            if(new[]{"pump","convoy","calf"}.Any(id=>!inventory.Quests.IsFollowed(id))||
                inventory.Quests.EffectiveActive(projected)!=QuestTracking.Main)
                throw new InvalidOperationException("Les nouvelles quêtes doivent être suivies automatiquement, sans changer l’objectif sélectionné.");
            // Fixture: visited waypoints, not a bypass of exploration in normal play.
            foreach(var at in new[]{terrain.Arrival,RoofTracks,PoolTracks,PumpAt,NoOoluthLabLocation.DoorFoot,WakeAt,CleftAt})
                cartography.UpdateLocation(at,terrain.Region(at).RegionId);
            pose=GroundAt(PumpAt+Vector2.Right*72);focus=Foot;UpdateProgress(false);
            inventory.Quests.Select("convoy",ReadQuests());inventory.Quests.Select("pump",ReadQuests());
            RefreshClimateMap();Layout(0,0);hud.QueueRedraw();
            CampaignPerformanceProof.VerifyRegionLookup(terrain);
            if(mapQuestTarget?.Id!="pump"||mapQuestTarget.Destination!=PumpAt)
                throw new InvalidOperationException("Objectif du registre et projection cartographique divergents.");
            SelectQuestFromMap("convoy");
            if(mapQuestTarget!=null)throw new InvalidOperationException("Une quête en attente ne doit pas fournir de route.");
            SelectQuestFromMap("pump");
            if(mapQuestTarget?.Id!="pump"||mapQuestTarget.Destination!=PumpAt)
                throw new InvalidOperationException("Projection cartographique non actualisée.");
            GD.Print("QUEST_MARKER_PROJECTION_OK");
            var folder=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-quest-capture="))?.Split('=',2)[1];
            async Task Frame(string name)
            {
                for(int i=0;i<12;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(folder==null||DisplayServer.GetName()=="headless")return;
                Directory.CreateDirectory(folder);
                await ToSignal(GetTree().CreateTimer(.5),SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                if(image.SavePng(Path.Combine(folder,name+".png"))!=Error.Ok)throw new IOException("Capture de quête impossible.");
            }
            await Frame("01-registre");
            var register=hud.GetNode<QuestRegisterHud>("RegistreRPG");
            var followed=inventory.Quests.Visible(ReadQuests());
            var scroll=register.GetNode<ScrollContainer>("QuetesSuivies");
            var list=scroll.GetNode<Control>("ListeSuivie");
            if(!register.Visible||followed.Length<4||list.GetChildren().OfType<Button>().Count()!=followed.Length||
                register.Position.X<1000||register.GetGlobalRect().End.Y>941||register.Size.Y>414||
                scroll.GetVScrollBar().MaxValue<=scroll.GetVScrollBar().Page||!scroll.FollowFocus)
                throw new Exception("Le registre ne permet pas de consulter tous les suivis dans le cadre d’exploration.");
            scroll.ScrollVertical=(int)scroll.GetVScrollBar().MaxValue;await Frame("01b-registre-defile");
            if(scroll.ScrollVertical<=0)throw new Exception("Le registre doit réellement défiler jusqu’aux dernières quêtes.");
            scroll.ScrollVertical=0;
            GD.Print("QUEST_SCROLL_ALL_OK : tous les suivis visibles, défilement natif et focus clavier.");
            _UnhandledInput(new InputEventKey{Keycode=GameControls.QuestKey,Pressed=true});
            if(!notebook.IsOpen)throw new Exception("Le raccourci de quête ne fonctionne pas.");
            Layout(0,0);hud.QueueRedraw();
            await Frame("02-journal");
            notebook.VerifyQuestPage("pump");
            OpenQuestMap();
            if(!cartography.IsOpen||cartography.EventAccess("quest-pump")!=NoOoluthCartography.Access.Open||
                cartography.EventAccess("quest-convoy")!=NoOoluthCartography.Access.Closed)
                throw new Exception("Les deux objectifs doivent être présents et distinguer la saison.");
            await Frame("03-atlas");
            if(folder!=null&&DisplayServer.GetName()!="headless")
            {
                cartography.RevealAllForPreview();RefreshQuestMarkers();await Frame("04-atlas-explore");
                cartography.CycleNames();await Frame("04b-atlas-lieux");cartography.CycleNames();await Frame("04c-atlas-sans-noms");cartography.CycleNames();
            }
            cartography.CloseMap();Layout(0,0);hud.QueueRedraw();
            var before=inventory.Export();var restored=NativePrologueInventory.Restore(before);
            if(!NativePrologueInventory.Equivalent(before,restored.Export())||restored.Quests.Active!="pump")
                throw new Exception("Reprise du registre interrompue.");
            inventory.Quests.ToggleCollapsed();await Frame("05-replie");
            if(register.Size.Y>60)throw new Exception("Le registre replié occupe toujours son espace complet.");
            GD.Print("QUEST_REGISTER_NATIVE_UI_OK");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
