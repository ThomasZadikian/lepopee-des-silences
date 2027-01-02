using Godot;

// Reproducible, isolated in-engine example of the approved register. No user
// save is read or written; the existing campaign stores remain authoritative.
public partial class NoOoluth
{
    static void VerifyQuestNotices()
    {
        static void Check(bool condition,string message)
        {if(!condition)throw new InvalidOperationException(message);}
        var camp=CampaignQuestCatalog.Require(NativePrologueInventory.CampTeamQuest);
        var expedition=CampaignQuestCatalog.Require(NativePrologueInventory.ExpeditionStoryQuest);
        var original=camp.Project(QuestState.InProgress,"",[],EntryId:QuestTracking.Main);
        var completed=camp.Project(QuestState.Complete,"",[],EntryId:"camp-team-history");
        var next=expedition.Project(QuestState.InProgress,"",[],EntryId:QuestTracking.Main);
        string[] kinds=["temple-exploration","alex","convoy","bell","hunter"]; // secondary, tertiary, expedition, mystery, hunt
        var opened=kinds.Select(id=>CampaignQuestCatalog.Require(id).Project(QuestState.InProgress,"",[])).ToArray();
        var closed=kinds.Select(id=>CampaignQuestCatalog.Require(id).Project(QuestState.Complete,"",[])).ToArray();
        var fresh=new QuestNoticeQueue(announceInitial:true);
        fresh.Observe([original]);Check(fresh.PendingCount==1,"Une nouvelle partie annonce la première quête.");
        fresh.Tick(0,true);
        Check(fresh.VisibleNotices.Single().Notice is {Completed:false} first&&first.Id==camp.Id,"Annonce de l’acceptation initiale.");

        var queue=new QuestNoticeQueue();
        queue.Observe([original]); // Resume: do not replay history.
        Check(queue.PendingCount==0&&queue.VisibleNotices.Count==0,"La reprise a rejoué une quête historique.");
        queue.Observe([next,completed,..opened]);
        queue.Observe([next,completed,..opened]);
        Check(queue.PendingCount==kinds.Length+2,"Acceptations simultanées ou changement de chapitre perdus/dupliqués.");
        var displayed=new List<QuestNoticeQueue.Notice>();
        // Three independent timed cards in arrival order, with the most recent
        // displayed more prominently. No notice can be displaced by overflow.
        queue.Tick(0,true);
        Check(queue.VisibleNotices.Count==3&&queue.VisibleNotices[0].Notice is {Completed:true} end&&end.Id==camp.Id&&
            queue.VisibleNotices[1].Notice.Id==expedition.Id&&queue.VisibleNotices[2].Notice.Id==kinds[0],
            "Les trois premières notifications doivent s’afficher ensemble, dans l’ordre.");
        displayed.AddRange(queue.VisibleNotices.Select(card=>card.Notice));
        queue.Tick(4.99,true);
        Check(queue.VisibleNotices.Count==3&&queue.VisibleNotices.All(card=>card.Remaining>0),"Notification affichée moins de cinq secondes.");
        var remainders=queue.VisibleNotices.Select(card=>card.Remaining).ToArray();
        queue.Tick(20,false);
        Check(queue.VisibleNotices.Select(card=>card.Remaining).SequenceEqual(remainders),"Le temps de lecture a été consommé pendant une cinématique.");
        queue.Tick(1,true);
        Check(queue.VisibleNotices.Select(card=>card.Notice.Id).SequenceEqual(kinds.Skip(1).Take(3))&&
            queue.VisibleNotices.All(card=>card.Remaining==QuestNoticeQueue.DisplayDuration),
            "Les notifications en file doivent conserver leur durée complète.");
        displayed.AddRange(queue.VisibleNotices.Select(card=>card.Notice));
        queue.Tick(20,true);
        Check(queue.VisibleNotices.Single().Notice.Id==kinds[^1],"Dernière acceptation perdue.");
        displayed.AddRange(queue.VisibleNotices.Select(card=>card.Notice));
        Check(displayed.Select(n=>n.Id).SequenceEqual(new[]{camp.Id,expedition.Id}.Concat(kinds)),"Une acceptation est perdue ou doublée.");
        // Fill only empty slots, independently of already visible cards.
        queue.Tick(2,true);
        queue.Observe([next,completed,..closed]);queue.Observe([next,completed,..closed]);
        Check(queue.PendingCount==kinds.Length,"Validations multiples ou répétées incorrectes.");
        queue.Tick(0,true);
        Check(queue.VisibleNotices.Count==3&&!queue.VisibleNotices[0].Notice.Completed&&
            queue.VisibleNotices.Skip(1).All(card=>card.Notice.Completed&&card.Remaining>=5),"Les nouvelles validations ne remplacent pas une acceptation visible.");
        queue.Tick(4,true);
        Check(queue.VisibleNotices.Count==3&&queue.VisibleNotices[0].Notice.Id==kinds[0]&&
            queue.VisibleNotices[0].Remaining>0&&queue.VisibleNotices[2].Notice.Id==kinds[2]&&
            queue.VisibleNotices[2].Remaining==QuestNoticeQueue.DisplayDuration,"Les durées doivent rester indépendantes.");
        var validations=new List<string>();
        while(queue.VisibleNotices.Count>0)
        {
            foreach(var card in queue.VisibleNotices)
            {
                Check(card.Notice.Completed,"Validation attendue.");
                if(!validations.Contains(card.Notice.Id))validations.Add(card.Notice.Id);
            }
            queue.Tick(20,true);
        }
        Check(validations.SequenceEqual(kinds)&&queue.PendingCount==0,"Une validation manque ou la file ne s’épuise pas.");
        for(int age=0;age<QuestNoticeQueue.VisibleLimit;age++)
        {
            var box=QuestRegisterHud.NoticeBounds(340,age);
            Check(box.Position.X==HorizonExplorationLayout.ToastBottom.X&&box.End.Y<=HorizonExplorationLayout.ToastBottom.Y,
                "Les notifications doivent rester alignées dans leur rail inférieur gauche.");
            Check(new Rect2(0,0,1672,941).Encloses(box)&&!box.Intersects(NativeUi.ExplorationNotification)&&
                !box.Intersects(HorizonExplorationLayout.MiniMap)&&!box.Intersects(NativeUi.MenuSlot),
                "Les notifications sortent de l’écran ou recouvrent un autre panneau.");
            if(age>0)
            {
                var newer=QuestRegisterHud.NoticeBounds(340,age-1);
                Check(box.Size.X<newer.Size.X&&box.Size.Y<newer.Size.Y&&box.End.Y<newer.Position.Y,
                    "Une notification plus ancienne doit être légèrement plus petite et sans chevauchement.");
            }
        }
        // A real pickup and quest event share the same three-slot capacity, with
        // repeated tangible items kept rather than deduplicated by display name.
        var mixed=new QuestNoticeQueue();
        mixed.Observe([original]);mixed.Acquire("Herbe ×1");mixed.Acquire("Herbe ×1");
        mixed.Observe([next,completed]);mixed.Inform("Compagnon recruté");
        mixed.Tick(0,true);
        Check(mixed.VisibleNotices.Count==3&&mixed.VisibleNotices.Take(2).All(x=>x.Notice.Acquisition)&&
            mixed.VisibleNotices[2].Notice.Completed&&mixed.PendingCount==2,"Une file commune mélange les types sans les confondre.");
        mixed.Tick(20,true);
        Check(mixed.VisibleNotices.Count==2&&mixed.VisibleNotices[0].Notice.Id==expedition.Id&&
            mixed.VisibleNotices[1].Notice.Information&&mixed.VisibleNotices.All(x=>x.Remaining>=5),
            "Les notifications d’information et de quête doivent attendre les places disponibles.");
        mixed.Tick(20,true);Check(mixed.VisibleNotices.Count==0&&mixed.PendingCount==0,"File commune non épuisée.");
        // Same quest represented under a different history ID after travel;
        // restoration initializes a new baseline, never historical notices.
        var resumed=new QuestNoticeQueue();
        resumed.Observe([next,completed,..closed]);
        resumed.Observe([next,completed,..closed]);
        Check(resumed.PendingCount==0&&resumed.VisibleNotices.Count==0,"Notifications répétées après sauvegarde/reprise.");
        GD.Print("QUEST_NOTICE_QUEUE_OK : trois cartes, durées indépendantes, ordre et reprise.");
    }

    async void VerifyQuestRegister()
    {
        SetProcess(false);
        try
        {
            VerifyQuestNotices();
            inventory=NativeProfile.Inventory=NativePrologueInventory.Restore(NoOoluthSaveProof.CompletedFixture().Bag);
            var p=NativeProfile.NoOoluth;
            p.FinishOpening();p.RememberCityArrival(2);p.RememberHotelNight(true);p.RememberMinaDreamDuel();
            p.RememberMinaDreamWake();p.RememberCityLabBriefing();SyncStoryBarriers(terrain);
            connected=true;GrantNarrativeExplorerEquipment();
            NativeProfile.QuestNotices=new();NativeProfile.QuestNotices.Observe(ReadQuests());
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
            // Assert the real receipt rail at its first presentation, before
            // PNG capture delays and the additional fifth-quest fixture can
            // naturally consume the five-and-a-half-second lifetimes.
            if(NativeProfile.QuestNotices.VisibleNotices.Count!=QuestNoticeQueue.VisibleLimit||NativeProfile.QuestNotices.VisibleNotices.Any(card=>card.Notice.Completed))
                throw new Exception("Le HUD ne présente pas les nouvelles quêtes simultanées.");
            var register=hud.GetNode<QuestRegisterHud>("RegistreRPG");
            var followed=inventory.Quests.Visible(ReadQuests());
            var scroll=register.GetNode<ScrollContainer>("QuetesSuivies");
            var list=scroll.GetNode<Control>("ListeSuivie");
            var initialCards=list.GetChildren().OfType<Button>().ToArray();
            if(!register.Visible||followed.Length!=4||initialCards.Length!=followed.Length||
                register.Position!=HorizonExplorationLayout.Dock(register,HorizonExplorationLayout.Quest).Position||register.Size.X>212||register.GetGlobalRect().End.Y>941||register.Size.Y>414||
                scroll.GetVScrollBar().MaxValue>scroll.GetVScrollBar().Page||!scroll.FollowFocus)
                throw new Exception("Les quatre cartes séparées doivent être visibles sans défilement.");
            for(int i=0;i<initialCards.Length;i++)
            {
                var card=initialCards[i];
                if(card.GetNodeOrNull<Label>("Titre")==null||card.GetNodeOrNull<Label>("Objectif")==null||
                    card.TooltipText.Contains(followed[i].Objective)==false||
                    !scroll.GetGlobalRect().Encloses(card.GetGlobalRect())||
                    (i>0&&initialCards[i-1].GetGlobalRect().End.Y>=card.GetGlobalRect().Position.Y))
                    throw new Exception("Chaque quête doit disposer d’une vraie carte indépendante, sélectionnable, séparée et lisible.");
            }
            // Exercise the real world-to-screen projection at both edges,
            // without moving the character to an invalid terrain position.
            var originalPosition=world.Position;
            var mini=cartography.GetNode<Control>("CartographieNoOoluth/AtlasEtMinicarte/MinicarteNord");
            var mapClick=cartography.GetNode<Button>("CartographieNoOoluth/AtlasEtMinicarte/OuvrirCarte");
            void ProjectFoot(Vector2 screen)=>world.Position+=screen-world.GetGlobalTransformWithCanvas()*Foot;
            try
            {
                ProjectFoot(new Vector2(1510,420));
                for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(!HorizonExplorationLayout.IsLeft(register)||register.Position.X>200||
                    mini.Position!=HorizonExplorationLayout.At(HorizonExplorationLayout.MiniMap,true).Position||mapClick.Position!=mini.Position||
                    !notebook.QuestHudContains(register.GetGlobalRect().GetCenter()))
                    throw new Exception("Carte, bouton carte et registre ne suivent pas le même côté.");
                var card=initialCards.Single(c=>c.Name=="Quete-calf");
                var point=card.GetGlobalRect().GetCenter();
                GetViewport().PushInput(new InputEventMouseMotion{Position=point,GlobalPosition=point},true);
                GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left},true);
                GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=false},true);
                if(inventory.Quests.EffectiveActive(ReadQuests())!="calf")throw new Exception("Le clic réel du registre déplacé est perdu.");
                var click=mapClick.GetGlobalRect().GetCenter();
                GetViewport().PushInput(new InputEventMouseMotion{Position=click,GlobalPosition=click},true);
                GetViewport().PushInput(new InputEventMouseButton{Position=click,GlobalPosition=click,ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left},true);
                GetViewport().PushInput(new InputEventMouseButton{Position=click,GlobalPosition=click,ButtonIndex=MouseButton.Left,Pressed=false},true);
                if(!cartography.IsOpen)throw new Exception("La minicarte déplacée n'est plus cliquable.");
                cartography.CloseMap();
                ProjectFoot(new Vector2(835,420));
                for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(!HorizonExplorationLayout.IsLeft(register))throw new Exception("Le HUD oscille après avoir libéré le joueur.");
                ProjectFoot(new Vector2(125,420));
                for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(HorizonExplorationLayout.IsLeft(register)||mini.Position!=HorizonExplorationLayout.MiniMap.Position||
                    mapClick.Position!=mini.Position||register.Position!=HorizonExplorationLayout.Quest.Position)
                    throw new Exception("Le HUD ne revient pas à droite quand le joueur entre dans la marge gauche.");
                GD.Print("HORIZON_DOCK_AVOIDANCE_INPUT_OK");
            }
            finally{world.Position=originalPosition;SelectQuestFromMap("pump");}
            // Quest selection can refresh the cards; read the live children again.
            scroll=register.GetNode<ScrollContainer>("QuetesSuivies");
            list=scroll.GetNode<Control>("ListeSuivie");
            initialCards=list.GetChildren().OfType<Button>().ToArray();
            if(initialCards[0].GetThemeStylebox("normal") is not StyleBoxFlat mainFrame||mainFrame.BorderWidthLeft<=mainFrame.BorderWidthRight)
                throw new Exception("La quête principale doit posséder son liseré doré.");
            initialCards.Single(c=>c.Name=="Quete-calf").EmitSignal(Button.SignalName.Pressed);
            if(inventory.Quests.EffectiveActive(ReadQuests())!="calf")throw new Exception("Le clic sur la carte ne sélectionne pas la quête.");
            SelectQuestFromMap("pump");
            // A fifth real authored quest proves overflow without sacrificing the four-card default.
            if(!p.SurveySite(NoOoluthProgress.Survey.Alignment))throw new Exception("Fixture de cinquième quête impossible.");
            await Frame("01a-cinq-quetes");
            followed=inventory.Quests.Visible(ReadQuests());
            scroll=register.GetNode<ScrollContainer>("QuetesSuivies");
            list=scroll.GetNode<Control>("ListeSuivie");
            if(followed.Length!=5||list.GetChildren().OfType<Button>().Count()!=5||
                scroll.GetVScrollBar().MaxValue<=scroll.GetVScrollBar().Page)
                throw new Exception("Le registre doit permettre de consulter les quêtes supplémentaires.");
            scroll.ScrollVertical=(int)scroll.GetVScrollBar().MaxValue;await Frame("01b-registre-defile");
            if(scroll.ScrollVertical<=0)throw new Exception("Le registre doit réellement défiler jusqu’aux dernières quêtes.");
            scroll.ScrollVertical=0;
            register.GetNode<Button>("ToggleQuestTracker").EmitSignal(Button.SignalName.Pressed);
            await Frame("01c-registre-reduit");
            if(!inventory.Quests.Collapsed||register.Size.Y>50||register.Position!=HorizonExplorationLayout.Dock(register,HorizonExplorationLayout.Quest).Position)
                throw new Exception("Le registre doit se réduire sous la minicarte sans déplacer les notifications.");
            register.GetNode<Button>("ToggleQuestTracker").EmitSignal(Button.SignalName.Pressed);
            await Frame("01d-registre-deplie");
            if(inventory.Quests.Collapsed||register.GetNode<ScrollContainer>("QuetesSuivies").GetNode<Control>("ListeSuivie").GetChildren().OfType<Button>().Count()!=followed.Length)
                throw new Exception("Le registre déplié doit restituer tous les suivis.");
            GD.Print("HORIZON_QUEST_COLLAPSE_OK");
            GD.Print("HORIZON_QUEST_CARDS_OK");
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
            // Counter cards also use the actual Temple projections, not a parsed
            // label or an independent save counter. Exercise a real change.
            var templeBag=new NativePrologueInventory();
            templeBag.VisitTempleRoom("temple");templeBag.IntroduceArtsFromStory();templeBag.ObserveLibraryBook();
            var counterHud=new QuestRegisterHud(()=>QuestRegistry.Prologue("Explorer",templeBag,"Vestibule"),
                ()=>templeBag.Quests,()=>true,()=>{},()=>{});
            hud.AddChild(counterHud);counterHud._Process(.2);
            Button CounterCard(string id)=>counterHud.GetNode<ScrollContainer>("QuetesSuivies")
                .GetNode<Control>("ListeSuivie").GetNode<Button>("Quete-"+id);
            if(CounterCard(NativePrologueInventory.TempleExplorationQuest).GetNode<Label>("Objectif").Text!="1/11"||
                CounterCard(NativePrologueInventory.LibraryQuest).GetNode<Label>("Progression").Text!="0/3")
                throw new Exception("Les vrais compteurs doivent rester lisibles sans révéler les entrées.");
            templeBag.VisitTempleRoom(NativePrologueInventory.TempleRoomKeys.First(k=>k!="temple"));
            counterHud._Process(.2);
            if(CounterCard(NativePrologueInventory.TempleExplorationQuest).GetNode<Label>("Objectif").Text!="2/11")
                throw new Exception("Le compteur doit s’actualiser avec le fait acquis.");
            counterHud.QueueFree();
            GD.Print("HORIZON_QUEST_COUNTER_CARDS_OK");
            GD.Print("QUEST_REGISTER_NATIVE_UI_OK");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
