using Godot;
using System.Text.Json;

public partial class TempleScene : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    enum Target { None, Inscription, Prayer, Blessing, Door, Pause, DiscoveryLesson, DiscoveryResolvedLesson, CampReturn, Hearth, CompanionsLesson, Pencil, BlueStone }
    static readonly int[] Rows = [0, 1, 2, 4, 3];
    static readonly string[] HeroKeys = ["porteur", "mina", "thomas", "mane"];
    internal const float HeroCellSize=125f;
    const float FollowScale = 1.82f, TravelSpeed = 185;

    readonly Queue<Vector2> _path = new();
    readonly List<Vector2> _trail = [];
    readonly List<Sprite2D> _heroes = [];
    readonly List<Button> _choices = [];
    Node2D _world = null!;
    TempleAtriumScenery _scenery = null!;
    CampGrid Grid => _scenery.Grid;
    bool _observed,_introDiscoveryAfterReading;
    bool IsDiscoveryLesson=>_panel is Target.DiscoveryLesson or Target.DiscoveryResolvedLesson;
    const float DiscoveryLessonDelay=1f;
    Target _queuedDiscoveryLesson;
    float _discoveryLessonRemaining;
    bool DiscoveryLessonPending=>_queuedDiscoveryLesson!=Target.None;
    const string DiscoveryLessonText="Les éléments remarqués durant votre exploration sont consignés dans les Découvertes du Carnet. Vous pouvez y relire les indices sans revenir sur vos pas.";
    const string DiscoveryResolvedText="Un sceau doré indique qu’une suite d’événements est terminée. Le résultat restera dans votre journal, même après utilisation de la récompense.";
    Vector2 _extent, _viewportSize, _player, _start, _inscription, _threshold, _exit;
    Rect2 _slateHit, _doorHit,_campHit;
    Button _campBubble=null!;
    int _campArrival=2;
    PicturalCharacterLight _characterLight=null!;
    Control _gui = null!;
    NativeConversationOverlay _dialog = null!;
    ExplorationStatus _status = null!;
    Button _menuButton=null!;
    string _dialogSpeaker="";
    string[] _dialogPages=[];
    int _dialogPage;
    string CurrentDialoguePage=>_dialogPages.Length==0?"":_dialogPages[_dialogPage];
    Button _slateBubble = null!, _doorBubble = null!, _notebookButton = null!, _artsButton = null!;
    ExplorerNotebook _notebook = null!;
    Label _prayerQuestMarker=null!;
    Button _slateReadMarker=null!,_prayerReadMarker=null!;
    Target _pending, _panel;
    string _sentence = "";
    float _elapsed, _zoom = 1f, _fromZoom = 1f, _changedAt = -1f, _letterTime, _steps;
    bool _follow, _flip, _arrived;
    int _row = 3;
    readonly bool _reduced=PlayerPreferences.Current.Reduced;
    float _airDelta;

    public override void _Ready()
    {
        try
        {
            ExplorationSoundscape.Attach(this,"vestibule",()=>_player);
            using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/atrium.json"));
            var data = doc.RootElement;
            _extent = new(F(data, "width"), F(data, "height"));
            _start = Point(data.GetProperty("entrance"));
            _inscription = Point(data.GetProperty("inscription"));
            _threshold = Point(data.GetProperty("threshold"));
            _exit = Point(data.GetProperty("exit"));
            _player = _start;
            _campHit=new Rect2(_start-new Vector2(100,65),new Vector2(200,130));
            for (int i = 0; i < 23; i++) _trail.Add(_start);
            _world = new(); AddChild(_world);
            _scenery=new(_world,data,_extent,_reduced);
            _characterLight=new(_scenery.Plate);
            var stele=_scenery.Pieces.Single(p=>p.Id=="stele-ouest");
            _slateHit=new(stele.Foot-new Vector2(stele.Size.X/2,stele.Size.Y),stele.Size);
            _doorHit=new(_threshold-new Vector2(_extent.X*.055f,_extent.Y*.30f),_extent*new Vector2(.11f,.30f));
            foreach (var id in HeroKeys)
            {
                var sprite = new Sprite2D
                {
                    Centered = false,
                    Texture = new AtlasTexture { Atlas = GD.Load<Texture2D>($"res://assets/{id}-walk.png"), Region = new(0, 0, 128, 128) },
                };
                ExplorationCharsets.Configure(sprite);
                _world.AddChild(sprite); _heroes.Add(sprite);
            }
            BuildUi();BuildPriestess(data);BuildHearth(data);BuildHiddenFinds(data);
            MountAtriumPassages();
            var resume = NativeProfile.Resume;
            NativeProfile.Resume = null;
            if (resume is {Scene:"temple"}) {Restore(resume);if(NativeProfile.Inventory.VisitTempleRoom("temple")){NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.TempleExplorationQuest,_player);SaveCheckpoint();}}
            else SaveCheckpoint();
            StartTempleArrival(resume);
            ExplorationEnduranceGauge.Attach(this,()=>_heroes[0],()=>NativeProfile.Inventory,()=>!TempleArrivalActive&&!_arrived&&!_notebook.IsOpen&&_panel==Target.None&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition&&!_hearthPlaced&&!quickTempleArts.BlocksMovement);
            WorldTimePresentation.Attach(this,_world,WorldTimePresentation.Exposure.Windowed,()=>_player,
                ()=>!TempleArrivalActive&&!_arrived&&!_notebook.IsOpen&&_panel==Target.None&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition&&!_hearthPlaced&&!quickTempleArts.BlocksMovement,
                SaveCheckpoint,()=>WorldTimePresentation.Lamps(_scenery),_scenery.SetNaturalLight,radarGrid:()=>Grid);
            if(!_arrived&&NativeProfile.Inventory.CompanionsTutorialPending)QueueDiscoveryLesson(Target.CompanionsLesson);
            ApplyLayout(0);
            if(!TempleArrivalActive)NativePrologueTravel.Arrive(this,"temple",DiscoveryLessonPending,TempleLeg(TempleAnnexLinks.ArrivalDoor("temple",_player,_player==_start?_start+new Vector2(0,72):_exit),_player));
            var args = OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Start(this,_world,Grid,_extent,_start,"vestibule",_exit,_inscription,_threshold))return;
            if(args.Contains("--passage-visual-smoke")){CallDeferred(nameof(VisualWalkToGallery));return;}
            if(args.Contains("--desktop-flow-smoke")&&NativePrologueTravel.Stage(GetTree())=="temple-after-gallery")
            {
                NativePrologueTravel.VerifyBag(GetTree());
                Require(_player==NativePrologueTravel.TempleGalleryReturn&&!_arrived&&_panel==Target.None&&!TempleArrivalActive&&
                    _observed&&!CanPray&&_blessingAura.Visible&&NativeProfile.Inventory.CompanionsTutorialSeen,
                    "retour depuis la galerie au vrai seuil, sans rejouer les événements");
                _notebook.VerifyDiscoveries(true,true);
                _notebook.VerifyCompanionNotes(true);
                quickTempleArts.VerifyKeyboardPalette("thomas");ApplyLayout(0);
                Require(quickTempleArts.Projected&&quickTempleArts.Caster.Visible,"Palette disponible dans le vestibule.");
                quickTempleArts.CancelContext();ApplyLayout(0);
                GD.Print("TEMPLE_GALLERY_RETURN_OK : retour au seuil du vestibule avec journal et bénédiction préservés.");
                CallDeferred(nameof(VerifyReturnToCamp));return;
            }
            if(args.Contains("--desktop-flow-smoke")&&NativePrologueTravel.Stage(GetTree())=="temple-after-camp")
            {
                NativePrologueTravel.VerifyBag(GetTree());
                Require(_player==_start&&!_arrived&&_panel==Target.None&&_observed&&!CanPray&&!_follow&&_zoom==1,
                    "retour au Temple sans rejouer la découverte ni la bénédiction");
                _notebook.VerifyDiscoveries(true,true);
                _notebook.VerifyCompanionNotes(true);
                Require(NativeProfile.Inventory.CompanionsTutorialSeen,"tutoriel Compagnons non rejoué après retour");
                GD.Print("PROLOGUE_BACKTRACK_OK : Galerie → Temple → Camp → Clairière → Camp → Temple, sauvegarde et inventaire préservés, récupération de marche autorisée.");
                GetTree().Quit();return;
            }
            if (args.Contains("--temple-smoke") || args.Contains("--prologue-smoke") || args.Contains("--desktop-flow-smoke"))
            {
                Smoke();
                if (args.Contains("--desktop-flow-smoke"))
                {
                    VerifySavedPassage();
                    NativePrologueTravel.UpdateProofBag(GetTree());
                    NativePrologueTravel.SetStage(GetTree(),"gallery-after-temple");
                }
                else NativePrologueTravel.SetStage(GetTree(),"gallery-after-temple-smoke");
                CallDeferred(nameof(VerifyEnterGallery));return;
            }
            if(args.Contains("--temple-layer-preview"))StartLayerPreview();
            _priestessPreview=args.Contains("--temple-priestess-preview");
            var capture = Array.IndexOf(args, "--temple-capture");
            if (capture >= 0) CallDeferred(MethodName.ExportCapture, args.ElementAtOrDefault(capture + 1) ?? "user://temple.png");
            var hearthCapture=Array.IndexOf(args,"--temple-hearth-capture");
            if(hearthCapture>=0)CallDeferred(nameof(ExportHearthCapture),args.ElementAtOrDefault(hearthCapture+1)??"user://hearth.png");
            var lootCapture=Array.IndexOf(args,"--temple-loot-capture");
            if(lootCapture>=0)CallDeferred(nameof(ExportLootCapture),args.ElementAtOrDefault(lootCapture+1)??"user://loot.png");
            var companionsCapture=Array.IndexOf(args,"--temple-companions-capture");
            if(companionsCapture>=0)CallDeferred(nameof(ExportCompanionsCapture),args.ElementAtOrDefault(companionsCapture+1)??"user://companions.png");
        }
        catch (Exception e) { GD.PushError($"Temple: {e}"); GetTree().Quit(1); }
    }

    void Restore(NativePrologueSave.Snapshot save)
    {
        NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
        _observed=save.Observed||NativeProfile.Inventory.PriestessInscriptionRead;
        _campArrival=save.CampArrival==0?2:save.CampArrival;
        // A v1 vestibule checkpoint uses the old coordinate space. Resume
        // safely at the new entrance rather than inside newly placed decor.
        var position=save.TempleLayout==NativePrologueSave.AtriumLayout?new Vector2(save.X,save.Y):_start;
        // Completed was only the old prototype boundary. Resume at the
        // atrium side of the door; never enter another map automatically.
        if(save.Completed||position.DistanceTo(_exit)<22)
            position=NativePrologueTravel.TempleGalleryReturn;
        _player=Grid.Recover(position,_start);
        _follow=false;_zoom=1f;_changedAt=-1f;
        for(int i=0;i<_trail.Count;i++)_trail[i]=_player;
        _arrived=false;
        if(position==NativePrologueTravel.TempleGalleryReturn){_row=0;_flip=false;}
        if(save.Completed)SaveCheckpoint();
    }

    NativePrologueSave.Snapshot TempleCheckpoint()=>new(NativePrologueSave.Version,"temple",NativeProfile.Name,
        _player.X,_player.Y,false,4,_observed,true,false,CampArrival:_campArrival,Bag:NativeProfile.Inventory.Export(),TempleLayout:NativePrologueSave.AtriumLayout,WorldTime:NativeProfile.WorldTime.Export());
    bool TrySaveCheckpoint()
    {
        if(NativePrologueSave.SuppressWrites)return true;
        if(_arrived||_hearthPlaced||_hearthTransition)return false;
        var saved=NativePrologueSave.Write(TempleCheckpoint());
        if(!saved)GD.PushWarning("Impossible d’enregistrer la progression dans le Temple.");
        return saved;
    }
    void SaveCheckpoint()=>TrySaveCheckpoint();
    void OpenManualSave()
    {
        if(_arrived||TempleArrivalActive||_preview!=null||_priestessPreview||_prayerAnimating||DiscoveryLessonPending||_hearthTransition||_hearthPlaced||_notebook.IsOpen||quickTempleArts.BlocksMovement||_panel!=Target.None&&_panel!=Target.Pause)return;
        if(_panel==Target.Pause)ClosePanel();
        Stop();NativeManualSaveOverlay.Open(this,TempleCheckpoint());
    }

    static float F(JsonElement e,string key)=>e.GetProperty(key).GetSingle();
    static Vector2 Point(JsonElement e)=>new(F(e,"x"),F(e,"y"));

    void BuildUi()
    {
        _viewportSize = GetViewportRect().Size;
        var canvas = new CanvasLayer{Layer=2}; AddChild(canvas);
        _gui = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Size = _viewportSize }; canvas.AddChild(_gui);
        _status=new ExplorationStatus{VeilTimer=_templeVeil,MouseFilter=Control.MouseFilterEnum.Ignore,Size=_viewportSize};
        _gui.AddChild(_status);
        _menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,()=>ShowPanel(Target.Pause));
        _menuButton.TooltipText="Ouvrir le menu du prologue (Échap)";
        _gui.AddChild(_menuButton);
        _slateBubble = ButtonAt(_gui, "E · Stèle gravée", Vector2.Zero, new(176, 42), () => Approach(Target.Inscription));
        _prayerQuestMarker=QuestUi.CreateMarker("!","PriestessQuestMarker");
        _gui.AddChild(_prayerQuestMarker);
        _slateReadMarker=ObservationMarker.Create("Relire la stèle gravée",()=>Approach(Target.Inscription));
        _prayerReadMarker=ObservationMarker.Create("Observer la statue de la prêtresse",()=>Approach(Target.Prayer));
        _gui.AddChild(_slateReadMarker);_gui.AddChild(_prayerReadMarker);

        _campBubble=ButtonAt(_gui,"Camp des fouilles  ›",Vector2.Zero,new(224,42),()=>Approach(Target.CampReturn));
        _doorBubble = ButtonAt(_gui, "E · Porte de pierre", Vector2.Zero, new(238, 42), () => Approach(Target.Door));
        _dialog=new NativeConversationOverlay(_viewportSize);
        _dialog.GuiInput+=e=>
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})
            {
                AdvanceConversation(false);_dialog.AcceptEvent();
            }
        };
        _gui.AddChild(_dialog);_dialog.Hide();
        _notebookButton = NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        _gui.AddChild(_notebookButton);
        _notebookButton.TooltipText = $"Ouvrir le Carnet des explorateurs ({GameControls.Label(GameControls.Book)})";
        _notebook = new ExplorerNotebook(_notebookButton, () => ExplorerNotebook.Party(NativeProfile.DisplayName, 4),SaveCheckpoint,()=>_templeVeil.Unlocked,ToggleTempleVeil,()=>_templeVeil.Active);
        _gui.AddChild(_notebook);
        _notebook.BindExplorationXp(()=>_player,p=>_world.GetGlobalTransformWithCanvas()*p);
        _notebook.BindQuests(()=>QuestRegistry.Prologue("Explorez le vestibule et rejoignez la galerie.",NativeProfile.Inventory,"Vestibule du temple"),()=>!TempleArrivalActive&&_panel==Target.None&&!_arrived&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition&&quickTempleArts?.BlocksMovement!=true);
        _artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>quickTempleArts.TogglePalette());
        _gui.AddChild(_artsButton);
        _artsButton.TooltipText=NativeProfile.ArtsLockedReason;
        _artsButton.Disabled=!NativeProfile.ArtsIntroduced;
        quickTempleArts=new ExplorationArtPalette(this,_world,_gui,
            ()=>!TempleArrivalActive&&_panel==Target.None&&!_arrived&&!_notebook.IsOpen&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition,
            ()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4),_templeVeil,SaveCheckpoint,Stop,p=>Grid.Can(p),-1998,1,_reduced);
        NativeUi.VerifyExplorationNavigation(_notebookButton,_artsButton,_menuButton);
    }

    ExplorationArtPalette quickTempleArts=null!;

    sealed partial class ExplorationStatus : Control
    {
        internal string Objective=>NativeProfile.TempleDepthObjective;
        internal string Notice="";
        internal bool NoticesAllowed;
        internal ExplorationVeil VeilTimer=null!;
        public override void _Draw()
        {
            NativeUi.DrawExplorationTitle(this,"Le vestibule du temple");

            NativeUi.DrawVeilTimer(this,VeilTimer);
            if(NoticesAllowed&&Notice.Length>0)
            {
                NativeUi.DrawPanel(this,NativeUi.ExplorationNotification);
                DrawString(ThemeDB.FallbackFont,NativeUi.ExplorationNotification.Position+new Vector2(14,32),Notice,HorizontalAlignment.Left,NativeUi.ExplorationNotification.Size.X-28,NativeTypography.Body,NativeUi.Text);
            }
        }
    }

    static Button ButtonAt(Control parent,string name,Vector2 at,Vector2 sz,Action action)
    {
        var b=NativeUi.ExplorationButton(name,new Rect2(at,sz),action,sz.Y<=42?17:22);
        parent.AddChild(b);return b;
    }

    void ShowPanel(Target at)
    {
        if (TempleArrivalActive||DiscoveryLessonPending||_hearthTransition||_arrived || _prayerAnimating&&at!=Target.Blessing) return;
        if(at==Target.Hearth){PresentHearthLine();return;}
        Stop();
        _panel = at; GetViewport().GuiGetFocusOwner()?.ReleaseFocus();_dialog.Show(); _letterTime = 0;
        _dialogSpeaker = at switch { Target.Inscription => "Stèle gravée", Target.Prayer => "Statue de la prêtresse", Target.Blessing => "Bénédiction", Target.DiscoveryLesson or Target.DiscoveryResolvedLesson => "Journal des découvertes", Target.Door => "Porte de pierre", Target.CampReturn => "Camp des fouilles", Target.CompanionsLesson => "Carnet des explorateurs", _ => "Menu du prologue" };
        if (at == Target.Inscription){_introDiscoveryAfterReading=!NativeProfile.Inventory.PriestessInscriptionRead;_observed=true;NativeProfile.Inventory.ObservePriestessInscription();NativeProfile.Inventory.AnchorDiscovery("temple.inscription",_inscription);}
        _sentence = at switch
        {
            Target.Inscription => PriestessInscription,
            Target.Prayer => CanPray?"Souhaitez-vous vous agenouiller devant la prêtresse ?":"La statue demeure silencieuse.",
            Target.Blessing => PriestessReward,
            Target.DiscoveryLesson => DiscoveryLessonText,
            Target.DiscoveryResolvedLesson => DiscoveryResolvedText,
            Target.Door => "Le passage est ouvert.",
            Target.CampReturn => "Retourner au camp des fouilles ?",
            Target.CompanionsLesson => "Les informations apprises sur vos compagnons au fil des conversations sont consignées dans le chapitre Compagnons du Carnet. Vous pouvez les relire à tout moment pendant l’exploration.",
            _ => "Quitter le prologue ramène au menu. La progression du Temple est enregistrée.",
        };
        _dialogPages=NativeUi.Paginate(_sentence).ToArray();
        _dialogPage=0;
        foreach(var b in _choices){_dialog.Choices.RemoveChild(b);b.QueueFree();}
        _choices.Clear();
        _dialog.Choices.Hide();
        if(at==Target.Prayer&&CanPray)AddAnswer("S’agenouiller",AcceptPriestess);
        if (at == Target.Pause){AddAnswer("Sauvegarder",OpenManualSave);AddAnswer("Retour au menu",BackToMenu);}
        if(at==Target.CampReturn)AddAnswer("Retourner au camp",ReturnToCamp);
        if(at==Target.CompanionsLesson)AddAnswer("Ouvrir les compagnons",OpenCompanionsLesson);
        else if (IsDiscoveryLesson) AddAnswer("Ouvrir les découvertes",OpenDiscoveryLesson);
        else AddAnswer(at switch{Target.Pause=>"Reprendre",Target.Prayer or Target.CampReturn=>"Repartir",_=>"Fermer"}, ClosePanel);
        if(at==Target.Pause)
        {
            _letterTime=999;
            _dialog.PresentPause(_notebook,ClosePanel);
        }
        else RefreshConversation();
    }

    void AddAnswer(string text,Action action)
    {
        _choices.Add(_dialog.AddChoice(text,()=>{if(!RevealOrPage())action();}));
    }

    bool RevealOrPage()
    {
        if(NativeUi.VisibleCharacters(CurrentDialoguePage,_letterTime)<CurrentDialoguePage.Length)
        {
            _letterTime=999;RefreshConversation();return true;
        }
        if(_dialogPage+1<_dialogPages.Length)
        {
            _dialogPage++;_letterTime=0;RefreshConversation();return true;
        }
        return false;
    }

    void AdvanceConversation(bool confirmFocusedChoice)
    {
        if(_panel==Target.None||RevealOrPage())return;
        if(_choices.Count==1){_choices[0].EmitSignal(Button.SignalName.Pressed);return;}
        if(confirmFocusedChoice&&GetViewport().GuiGetFocusOwner() is Button b&&_choices.Contains(b))
            b.EmitSignal(Button.SignalName.Pressed);
    }

    void RefreshConversation()
    {
        if(!_dialog.Visible||_panel==Target.Pause)return;
        var page=CurrentDialoguePage;
        var count=NativeUi.VisibleCharacters(page,_letterTime);
        bool showChoices=count>=page.Length&&_dialogPage==_dialogPages.Length-1;
        string footer=showChoices?"":count<page.Length?"Entrée / clic : afficher":"Entrée / clic : continuer";
        _dialog.Present(_dialogSpeaker,page[..count],footer,_panel==Target.Hearth?HearthPortrait:null,showChoices);
    }

    void ClosePanel()
    {
        if(_hearthTransition)return;
        if(_panel==Target.Hearth&&_hearthPlaced){_hearthAccepted=false;StartHearthFade(true);return;}
        var previous = _panel;
        _panel = Target.None; _dialog.Hide();
        if(previous==Target.Blessing){_kneeling=false;_prayerAnimating=false;}
        if(previous==Target.CompanionsLesson){NativeProfile.Inventory.MarkCompanionsTutorialSeen();SaveCheckpoint();}
        if (previous is Target.Inscription or Target.Blessing) SaveCheckpoint();
        if(previous==Target.Inscription&&_introDiscoveryAfterReading)
        {
            _introDiscoveryAfterReading=false;QueueDiscoveryLesson(Target.DiscoveryLesson);
        }
        else if(previous==Target.Blessing)QueueDiscoveryLesson(Target.DiscoveryResolvedLesson);
    }

    void QueueDiscoveryLesson(Target lesson)
    {
        Stop();_queuedDiscoveryLesson=lesson;_discoveryLessonRemaining=DiscoveryLessonDelay;
        ApplyLayout(0);
    }

    void TickDiscoveryLesson(float dt)
    {
        if(!DiscoveryLessonPending)return;
        _discoveryLessonRemaining-=dt;
        if(_discoveryLessonRemaining>0)return;
        var lesson=_queuedDiscoveryLesson;_queuedDiscoveryLesson=Target.None;
        ShowPanel(lesson);
    }

    void OpenDiscoveryLesson()
    {
        if(!IsDiscoveryLesson)return;
        ClosePanel();ApplyLayout(0);_notebook.OpenDiscoveries();
    }

    void OpenCompanionsLesson()
    {
        if(_panel!=Target.CompanionsLesson)return;
        ClosePanel();ApplyLayout(0);_notebook.OpenCompanions();
    }

    void VerifyDiscoveryLesson(bool resolved)
    {
        Require(_panel==Target.None&&!_dialog.Visible,"une respiration doit séparer la fin du dialogue et le tutoriel");
        Require(DiscoveryLessonPending&&_notebookButton.Disabled&&!_doorBubble.Visible,"le délai garde les commandes verrouillées");
        var lockedPosition=_player;var lockedFollow=_follow;
        WalkTo(_exit);ShowPanel(Target.Pause);_notebookButton.EmitSignal(Button.SignalName.Pressed);
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        _UnhandledInput(new InputEventKey{Keycode=Key.V,Pressed=true});
        for(int i=0;i<18;i++)Tick(.05f,false);
        Require(_player==lockedPosition&&_follow==lockedFollow&&!_notebook.IsOpen&&_panel==Target.None&&!_dialog.Visible,
            "la respiration est silencieuse et dure au moins neuf dixièmes de seconde");
        for(int i=0;i<3;i++)Tick(.05f,false);
        Require(_panel==(resolved?Target.DiscoveryResolvedLesson:Target.DiscoveryLesson),"la bonne leçon du journal est affichée");
        var before=_player;var followBefore=_follow;
        _UnhandledInput(new InputEventKey{Keycode=Key.V,Pressed=true});
        Tick(.05f,false);
        Require(_player==before&&_follow==followBefore&&_panel!=Target.None,"la leçon verrouille le déplacement et la caméra");
        var answer=_choices.Single(b=>b.Text=="Ouvrir les découvertes");
        answer.EmitSignal(Button.SignalName.Pressed);
        Require(!_notebook.IsOpen&&IsDiscoveryLesson,"la première validation révèle le texte");
        for(int i=0;i<20&&IsDiscoveryLesson;i++)answer.EmitSignal(Button.SignalName.Pressed);
        Require(_notebook.DiscoveriesOpen&&_panel==Target.None,"le bouton ouvre directement les Découvertes");
        _notebook.VerifyDiscoveries(true,resolved);
    }

    void BackToMenu()
    {
        if(!TrySaveCheckpoint()){_sentence="Impossible d’enregistrer la partie. Réessayez avant de quitter.";_dialogPages=NativeUi.Paginate(_sentence).ToArray();_dialogPage=0;_letterTime=999;RefreshConversation();return;}
        var returnScene = ResourceLoader.Exists("res://MainMenu.tscn") ? "res://MainMenu.tscn" : "res://Camp.tscn";
        var error = GetTree().ChangeSceneToFile(returnScene);
        if (error != Error.Ok) GD.PushError($"Retour au menu : {error}");
    }

    void ReturnToCamp()
    {
        if(_arrived||_panel!=Target.None||!ExplorationPassageSequence.InReach(_player,_start,Grid))return;
        _arrived=true;Stop();quickTempleArts.CancelContext();if(_templeVeil.Active)_templeVeil.Toggle();
        CallDeferred(nameof(PassToCamp));
    }

    void PassToCamp()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("camp",NativePrologueTravel.CampTemple,4,_campArrival),TempleLeg(_player,_start));
    void Stop() { _path.Clear(); _pending = Target.None; }
    Vector2 ContactAnchor(Target target)=>target switch{
        Target.Hearth=>_scenery.Pieces.Single(p=>p.Id=="foyer-cendres").Foot,
        Target.Inscription=>_scenery.Pieces.Single(p=>p.Id=="stele-ouest").Foot,
        Target.Prayer=>_priestessStand,Target.Door=>_threshold,Target.CampReturn=>_start,_=>Vector2.Zero};
    bool ContactNear(Target target)=>target switch{
        Target.Hearth=>_scenery.ReachPiece(_player,_scenery.Pieces.Single(p=>p.Id=="foyer-cendres"),Grid),
        Target.Inscription=>_scenery.ReachPiece(_player,_scenery.Pieces.Single(p=>p.Id=="stele-ouest"),Grid),
        _=>InteractionApproach.Reaches(_player,ContactAnchor(target),Grid)};

    void Approach(Target target)
    {
        if(IsFind(target)&&!FindAvailable(Find(target)))return;
        WalkTo(target switch{Target.Inscription=>_inscription,Target.Prayer=>_priestessStand,Target.CampReturn=>_start,Target.Hearth=>_hearthStand,Target.Pencil or Target.BlueStone=>FindFoot(target),_=>_exit},target);
    }

    void WalkTo(Vector2 goal, Target onArrival = Target.None)
    {
        if (TempleArrivalActive||DiscoveryLessonPending||_hearthTransition||_panel != Target.None || _arrived || _prayerAnimating || !Grid.Can(goal)) return;
        var path = Grid.Path(_player, goal);
        if (path.Length == 0 && _player.DistanceTo(goal) > 10) return;
        Stop();
        foreach (var p in path) _path.Enqueue(p);
        _pending = onArrival;
        if (_path.Count == 0) Arrive();
    }

    void Arrive()
    {
        var target = _pending; _pending = Target.None;
        if (target == Target.Inscription) ShowPanel(Target.Inscription);
        if(target==Target.Prayer){_row=3;_flip=false;ShowPanel(Target.Prayer);}
        if(target==Target.Door)CrossThreshold();
        if(target==Target.CampReturn)ReturnToCamp();
        if(target==Target.Hearth)BeginHearth();
        if(IsFind(target))CollectTempleFind(target);
    }

    ExplorationPassageSequence.Walk TempleLeg(Vector2 from,Vector2 to)=>new(_world,_heroes[0],Grid,from,to,Light:(s,p)=>_characterLight.Apply(s,p/_extent,.42f));
    void CrossThreshold()
    {
        if(_arrived||!ExplorationPassageSequence.InReach(_player,_exit,Grid))return;
        // The only live crossing is a real scene handoff. Lock immediately,
        // then let Godot replace the scene outside the input/process stack.
        _arrived=true;Stop();quickTempleArts.CancelContext();if(_templeVeil.Active)_templeVeil.Toggle();CallDeferred(nameof(EnterGallery));
    }

    void EnterAnnex(TempleAnnexLinks.Link annex)
    {
        _arrived=true;Stop();quickTempleArts.CancelContext();if(_templeVeil.Active)_templeVeil.Toggle();
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination(annex.Key,annex.Entry,4,_campArrival),TempleLeg(_player,annex.Threshold));
    }

    void EnterGallery()
    {
        if(!_arrived)return;
        NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("gallery",NativePrologueTravel.GalleryEntrance,4,_campArrival),TempleLeg(_player,_exit));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if(!TempleArrivalActive&&!_arrived&&!_notebook.IsOpen&&_panel==Target.None&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition&&!_hearthPlaced&&!quickTempleArts.BlocksMovement&&explorationCamera.Handle(e,ExplorationCameraProfile.Close)){GetViewport().SetInputAsHandled();return;}
        if(_arrived||TempleArrivalActive||_preview!=null||_priestessPreview||_prayerAnimating||DiscoveryLessonPending||_hearthTransition)return;
        if (_panel == Target.None && quickTempleArts.HandleInput(e)) return;
        if (_panel == Target.None && _notebook.HandleHotkey(e)) return;
        if (_notebook.IsOpen) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (_panel != Target.None)
            {
                if (k.IsActionPressed(GameControls.Cancel)) ClosePanel();
                if(GameControls.Advance(k))AdvanceConversation(true);
                return;
            }
            switch (k.Keycode)
            {
                case var _ when GameControls.Interact(k):
                    if(FindNear() is var find&&find!=Target.None)CollectTempleFind(find,true);
                    else if(new[]{Target.Inscription,Target.Prayer,Target.Hearth}
                        .Where(ContactNear).OrderBy(t=>_player.DistanceSquaredTo(ContactAnchor(t))).FirstOrDefault() is var contact&&contact!=Target.None)Approach(contact);
                    break;
                case var _ when k.IsActionPressed(GameControls.Save): OpenManualSave(); break;
                case var _ when k.IsActionPressed(GameControls.Cancel): ShowPanel(Target.Pause); break;
            }
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _panel == Target.None)
        {
            if(_artsButton.GetGlobalRect().HasPoint(((InputEventMouseButton)e).Position))return;
            var p = _world.GetLocalMousePosition();
            if(FindAt(p) is var find&&find!=Target.None)Approach(find);
            else if(TempleAnnexLinks.At("temple",p) is {} annex)WalkTo(annex.Threshold);
            else if (_slateHit.HasPoint(p)) Approach(Target.Inscription);
            else if(_priestessHit.HasPoint(p))Approach(Target.Prayer);
            else if (_doorHit.HasPoint(p)) Approach(Target.Door);
            else if(_campHit.HasPoint(p))Approach(Target.CampReturn);
            else if(_hearthHit.HasPoint(p))Approach(Target.Hearth);
            else WalkTo(p);
        }
    }

    public override void _Process(double delta)
    {
        if (_world == null) return;
        var dt=(float)Math.Min(delta,.08);
        if(_preview!=null){TickLayerPreview(dt);return;}
        if(_priestessPreview){TickPriestessPreview(dt);return;}
        Tick(dt,controls:true);
    }

    void Tick(float dt, bool controls)
    {
        _elapsed += dt;
        _letterTime += dt;
        _airDelta=dt;
        if(!TempleArrivalActive&&_panel==Target.None&&!_arrived&&!_notebook.IsOpen&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition&&!quickTempleArts.IsOpen)_templeVeil.Advance(dt);
        if(TempleArrivalActive){TickTempleArrival(dt);ApplyLayout(0);return;}
        TickPriestess(dt);TickDiscoveryLesson(dt);
        if(_hearthTransition){TickHearthFade(dt);ApplyLayout(0);return;}
        var old = _player;
        if (_panel == Target.None && !_arrived && !_notebook.IsOpen&&!_prayerAnimating&&!DiscoveryLessonPending&&!quickTempleArts.BlocksMovement)
        {
            var keys = controls ? ExplorationMovement.Direction() : Vector2.Zero;
            if (keys != Vector2.Zero)
            {
                Stop(); _player=ExplorationMovement.MovePlayer(_player,keys,dt*TravelSpeed,Grid.Can,NativeProfile.Inventory,dt:dt);
            }
            else
            {
                _player=ExplorationMovement.FollowPlayer(_player,_path,TravelSpeed*dt,Grid.Can,out _,NativeProfile.Inventory,dt:dt);
                if (_path.Count == 0 && _pending != Target.None) Arrive();
            }
        }
        if(_panel==Target.None&&!_arrived&&!_notebook.IsOpen&&!_prayerAnimating&&!DiscoveryLessonPending&&!quickTempleArts.BlocksMovement)
        {
            if(TempleAnnexLinks.Reached("temple",old,_player,Grid) is {} annex){EnterAnnex(annex);return;}
            if(ExplorationPassageSequence.Reached(old,_player,_exit,Grid))CrossThreshold();
            else if(ExplorationPassageSequence.Reached(old,_player,_start,Grid))ReturnToCamp();
        }
        var displacement = _player - old;
        var distance = displacement.Length();
        if (distance > .01f)
        {
            if (_trail[0].DistanceTo(_player) >= 8) { _trail.Insert(0, _player); _trail.RemoveAt(_trail.Count - 1); }
            _steps += distance;
            _row = Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(displacement.X), displacement.Y) * 4 / Mathf.Pi)];
            _flip = displacement.X < 0;
        }
        ApplyLayout(distance);
    }

    void ApplyLayout(float moving)
    {
        if (_changedAt >= 0)
        {
            var t = Mathf.Clamp((_elapsed - _changedAt) / .32f, 0, 1);
            _zoom = Mathf.Lerp(_fromZoom, _follow ? FollowScale : 1, t * t * (3 - 2 * t));
            if (t >= 1) _changedAt = -1;
        }
        var fit = Math.Min(_viewportSize.X / _extent.X, _viewportSize.Y / _extent.Y);
        var margin = (_viewportSize - _extent * fit) * .5f;
        _world.Scale = Vector2.One * (_zoom * fit);
        _world.Position = margin + new Vector2(
            Mathf.Clamp(_extent.X * .5f - TempleCameraFocus.X * _zoom, _extent.X * (1 - _zoom), 0),
            Mathf.Clamp(_extent.Y * .5f - TempleCameraFocus.Y * _zoom, _extent.Y * (1 - _zoom), 0)) * fit;
        if(!TempleArrivalActive&&!_hearthPlaced&&!_hearthTransition&&_preview==null&&!_priestessPreview&&!_prayerAnimating)
            explorationCamera.Apply(_world,_viewportSize,_extent,_player,_airDelta,_reduced,ExplorationCameraProfile.Close);
        else explorationCamera.Suspend();
        var blend = Mathf.Clamp((_zoom - 1) / (FollowScale - 1), 0, 1);
        _scenery.Update(_player,_airDelta,blend,_flip,ShrineRadiance,
            _hearthPlaced?_hearthMarks.Select(p=>new MapAtmosphere.Body(p,27,0)).ToArray():null,TempleArrivalActive?TempleCameraFocus:null);
        foreach (var (fighter, i) in _heroes.Select((sprite, index) => (sprite, index)))
        {
            fighter.Visible = i == 0 || _hearthPlaced;
            if (!fighter.Visible) continue;
            var p = _hearthPlaced?_hearthMarks[i]:i == 0 ? _player : _trail[i * 6];
            var depth = Mathf.Clamp((p.Y / _extent.Y - .33f) / .63f, 0, 1);
            var perspective = Mathf.Lerp(.8f+.3f*depth,1,blend);
            var size=HeroCellSize*(_reduced?1:Mathf.Lerp(1,perspective,.45f));
            var cel=ExplorationCharsets.Frame(_steps,!_hearthPlaced&&moving>.01f);
            var (row,flip)=_hearthPlaced?HearthFacing(p):(_row,_flip);
            ExplorationCharsets.Place(fighter,p,size,row,cel,flip);
            _characterLight.Apply(fighter,p/_extent,i==0?.45f:.35f*Mathf.Max(0,1-p.DistanceTo(_player)/130));
            fighter.ZIndex=TempleAtriumScenery.Depth(p.Y)+1;
        }
        quickTempleArts?.Layout(_player,_heroes[0],_airDelta,applyLight:(sprite,at)=>_characterLight.Apply(sprite,at/_extent,.35f));
        PlacePriestessEffects(_heroes[0]);
        _notebookButton.Disabled = TempleArrivalActive||_panel != Target.None||_prayerAnimating||DiscoveryLessonPending||_hearthTransition;
        _artsButton.Disabled = _notebookButton.Disabled || !NativeProfile.ArtsIntroduced;
        _menuButton.Disabled=_notebookButton.Disabled;
        var worldFree = !TempleArrivalActive&&_panel == Target.None && !_arrived && !_notebook.IsOpen&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition;
        LayoutAtriumPassages(worldFree);
        _campBubble.Hide();
        _slateBubble.Visible = worldFree && ContactNear(Target.Inscription)&&!NativeProfile.Inventory.PriestessInscriptionRead;
        _doorBubble.Hide();
        _priestessBubble.Visible=worldFree&&InteractionApproach.Reaches(_player,_priestessStand,Grid)&&!NativeProfile.Inventory.PriestessReceived;
        // An available quest is identifiable without disclosing any hidden
        // object or the actual solution. Marker follows the live camera.
        var blessing=NativeProfile.Inventory;
        var questAnchor=blessing.PriestessInscriptionRead?_priestessHit:_slateHit;
        var markerAnchor=questAnchor.Position+new Vector2(questAnchor.Size.X*.5f,0);
        _prayerQuestMarker.Text=blessing.PriestessInscriptionRead?"?":"!";
        QuestUi.PlaceMarker(_prayerQuestMarker,_world.Transform,markerAnchor,_viewportSize,
            worldFree&&!blessing.PriestessReceived,offset:6);
        ObservationMarker.Place(_slateReadMarker,_world.Transform,_inscription,_viewportSize,
            worldFree&&blessing.PriestessInscriptionRead,true,near:ContactNear(Target.Inscription));
        ObservationMarker.Place(_prayerReadMarker,_world.Transform,_priestessStand,_viewportSize,
            worldFree&&blessing.PriestessReceived,true,near:ContactNear(Target.Prayer));

        PutBubble(_priestessBubble,_priestessStand);
        ObservationMarker.Place(_hearthBubble,_world.Transform,_hearthCenter,_viewportSize,
            worldFree&&quickTempleArts?.BlocksMovement!=true,NativeProfile.Inventory.KnowsConversation(NativeCompanionNotes.HearthSource),near:ContactNear(Target.Hearth));
        PutBubble(_slateBubble, _inscription);
        PutBubble(_doorBubble, _threshold);
        _doorBubble.Text = "Passage  ›";
        bool showHud=!_arrived&&!TempleArrivalActive&&_panel==Target.None&&!_hearthTransition;
        _status.NoticesAllowed=worldFree&&quickTempleArts?.BlocksMovement!=true;
        _status.Visible=showHud&&!_notebook.IsOpen;_notebookButton.Visible=showHud;_artsButton.Visible=showHud;_menuButton.Visible=showHud;
        LayoutTempleFinds();
        RefreshConversation();
    }

    void ToggleFollow()
    {
        _follow=!_follow;
        if(_reduced){_zoom=_follow?FollowScale:1;_changedAt=-1;}
        else{_fromZoom=_zoom;_changedAt=_elapsed;}
    }

    void PutBubble(Button button, Vector2 p)
    {
        var at = _world.Transform * (p - new Vector2(0, 114));
        button.Position = new(Mathf.Clamp(at.X - button.CustomMinimumSize.X / 2, 24, _viewportSize.X - button.CustomMinimumSize.X - 24),
            Mathf.Clamp(at.Y, 116, _viewportSize.Y - 140));
    }

    async void ExportCapture(string path)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var status = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"temple capture: {status}");
        GetTree().Quit(status == Error.Ok ? 0 : 1);
    }

    void Smoke()
    {
        VerifyTempleArrival();
        Require(_dialog.Frame==NativeUi.ConversationFrame,"Le Temple doit employer le cadre peint commun.");
        NativeUi.VerifyConversationContract();
        _menuButton.EmitSignal(Button.SignalName.Pressed);ApplyLayout(0);
        Require(_panel==Target.Pause&&_dialog.Visible&&!_status.Visible&&!_menuButton.Visible,
            "le Menu ouvre le cadre peint et masque le HUD");
        ClosePanel();ApplyLayout(0);
        Require(_panel==Target.None&&_status.Visible&&_menuButton.Visible,"le HUD revient après la fermeture");
        _notebook.Verify(4, () =>
        {
            var before = _follow;
            _UnhandledInput(new InputEventKey { Keycode = Key.V, Pressed = true });
            Require(_follow == before, "le Carnet bloque la caméra d’exploration");
        },_artsButton);
        Require(_status.Objective==NativeProfile.TempleDepthObjective,"objectif du rapport de Basile transmis au Temple");
        _scenery.Verify(_start,_exit,_inscription);
        VerifyHearth();
        Require(Grid.Can(_start)&&Grid.Can(_exit)&&Grid.Path(_start,_exit).Length>0,
            "passage ouvert sans lecture préalable de la stèle");
        Require(!_observed,"la stèle n’est pas observée à l’arrivée");
        _notebook.VerifyDiscoveries(false,false);
        Require(!_doorBubble.Visible&&_gui.FindChildren("*","Button",true,false).OfType<Button>()
            .Count(b=>b.Text.Contains("Passage  ›",StringComparison.Ordinal))==1,
            "aucun raccourci de passage global, uniquement les flèches au sol");
        var direct=NativePrologueTravel.Destination("gallery",NativePrologueTravel.GalleryEntrance,4,_campArrival);
        Require(NativePrologueSave.Valid(direct)&&NativePrologueTravel.ScenePath(direct.Scene)==NativeProfile.GalleryScene&&
            !_observed&&Grid.Path(_start,_exit).Length>0,"passage possible sans énigme");
        Approach(Target.Prayer);
        for(int i=0;i<480&&_panel==Target.None;i++)Tick(.05f,false);
        Require(_panel==Target.Prayer&&!_choices.Any(b=>b.Text=="S’agenouiller")&&!NativeProfile.Inventory.PriestessInscriptionRead,
            "avant la stèle aucune prière proposée");
        ClosePanel();
        Approach(Target.Inscription);
        for(int i=0;i<480&&_panel==Target.None;i++)Tick(.05f,false);
        Require(_panel==Target.Inscription&&_observed,"approche physique de la stèle facultative");
        ClosePanel();
        VerifyDiscoveryLesson(false);
        Approach(Target.Inscription);
        for(int i=0;i<480&&_panel==Target.None;i++)Tick(.05f,false);
        Require(_panel==Target.Inscription,"la stèle reste consultable");
        ClosePanel();
        Require(_panel==Target.None,"la présentation ne se répète pas à la relecture");
        VerifyPriestessEvent();
        ApplyLayout(0);
        Require(_slateReadMarker.Visible&&_prayerReadMarker.Visible&&!_prayerQuestMarker.Visible,
            "Les points consultables persistent après la quête, sans relancer la récompense.");
        _notebook.VerifyDiscoveries(true,true);
        var journalSave=NativeProfile.Inventory.Export();
        NativeProfile.Inventory=NativePrologueInventory.Restore(journalSave);
        ApplyLayout(0);
        _notebook.VerifyDiscoveries(true,true);
        GD.Print("DISCOVERIES_JOURNAL_OK : non révélée, observée, résolue, reprise sauvegardée.");
        GD.Print("DISCOVERIES_TUTORIAL_OK : lecture, respiration d’une seconde verrouillée, ouverture guidée, relecture, résolution et sceau.");
        _UnhandledInput(new InputEventKey{Keycode=Key.V,Pressed=true});
        Require(!_follow&&_zoom==1,"aucun zoom manuel dans le Temple");
        VerifyTempleLoot();
        WalkTo(_threshold);
        for(int i=0;i<480&&_path.Count>0;i++)Tick(.05f,false);
        Require(!_doorBubble.Visible&&_player.DistanceTo(_threshold)<72&&!_arrived&&atriumPassages.Any(p=>p.Node.Visible),
            "seules les flèches signalent le passage");
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
        Require(_path.Count==0&&!_arrived,"E ne déclenche pas un raccord automatique");
        Require(_heroes.Skip(1).All(h=>!h.Visible),"seul le Porteur en exploration libre");
        GD.Print("TEMPLE_SMOKE_OK : atrium 16 couches, passage ouvert, stèle facultative, deux cadrages, chemin libre.");
    }

    async void VisualWalkToGallery()
    {
        try{await ToSignal(GetTree().CreateTimer(.65),SceneTreeTimer.SignalName.Timeout);WalkTo(_exit);}
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void VerifyEnterGallery()
    {
        try
        {
            // Use the ordinary contextual interaction; the actual move to
            // the portal will issue the same scene handoff as player input.
            WalkTo(_exit);
            for(int i=0;i<480&&!_arrived;i++)Tick(.05f,false);
            Require(_arrived&&_panel==Target.None&&_status.Objective==NativeProfile.TempleDepthObjective,
                "franchissement après exploration et conservation de l'objectif");
            GD.Print("TEMPLE_CONTEXTUAL_PASSAGE_OK : marche libre et passage par contact sans confirmation.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    void VerifySavedPassage()
    {
        var camp=GetTree().Root.HasMeta("camp_inventory_verified")?
            JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(GetTree().Root.GetMeta("camp_inventory_verified").AsString()):null;
        var temple=NativeProfile.Inventory.Export();
        var expected=NativePrologueInventory.Restore(camp);
        expected.VisitTempleRoom("temple");
        if(!expected.KnowsConversation(NativeCompanionNotes.HearthSource))
            expected.RecordObservation(NativePrologueInventory.HearthObservationId,"Autour du foyer");
        expected.ObservePriestessInscription();
        expected.ReceivePriestessBlessing();
        expected.Collect(NativePrologueInventory.PencilSite);
        expected.Collect(NativePrologueInventory.BlueSite);
        Require(camp!=null&&CampDomainProof.EquivalentAfterWalking(camp with{Experience=expected.Experience.Export(),TempleRooms=expected.Export().TempleRooms,Quests=expected.Export().Quests},temple with{TemplePresented=camp.TemplePresented,Pickups=temple.Pickups.Where(p=>p.Site!=NativePrologueInventory.PencilSite&&p.Site!=NativePrologueInventory.BlueSite).ToArray(),PriestessReceived=false,PriestessPending=false,PriestessInscriptionRead=false,CompanionConversations=camp.CompanionConversations,CompanionsTutorialSeen=camp.CompanionsTutorialSeen})&&
            temple.PriestessInscriptionRead&&temple.PriestessReceived&&temple.PriestessPending&&temple.CompanionsTutorialSeen&&
            NativeProfile.Inventory.KnowsConversation(NativeCompanionNotes.HearthSource),
            "conservation exacte du Camp et acquisition unique de la bénédiction dans le Temple");
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"iw-temple-check-{Guid.NewGuid():N}.json");
        try
        {
            var save = new NativePrologueSave.Snapshot(NativePrologueSave.Version, "temple",
                NativeProfile.Name,_player.X,_player.Y,false,4,_observed,true,false,CampArrival:_campArrival,Bag:NativeProfile.Inventory.Export(),TempleLayout:NativePrologueSave.AtriumLayout);
            Require(NativePrologueSave.Write(save, path), "écriture du passage franchi");
            var loaded = NativePrologueSave.Read(path);
            Require(loaded!=null&&(loaded with{Bag=null})==(save with{Bag=null})&&NativePrologueInventory.Equivalent(loaded.Bag,save.Bag), "relecture du passage franchi et de l’inventaire");
            _observed=false;
            _player=_start;_arrived=false;_panel=Target.None;
            Restore(loaded! with{Completed=false,Open=false,Observed=false,TempleLayout=0,X=800,Y=792});
            Require(!_arrived&&_observed&&_player==_start&&
                NativePrologueInventory.Equivalent(NativeProfile.Inventory.Export(),save.Bag),
                "migration d’une ancienne sauvegarde vers l’entrée du nouvel atrium sans perte d’inventaire");
            Restore(loaded! with{Completed=false,Observed=false,X=_inscription.X,Y=_inscription.Y});
            Require(!_arrived&&_observed&&_player==_inscription,"reprise libre au point sauvegardé du nouvel atrium");
            Restore(loaded! with{Completed=true,X=_exit.X,Y=_exit.Y});
            Require(!_arrived && _observed && _player==NativePrologueTravel.TempleGalleryReturn
                && _panel == Target.None && NativeProfile.DisplayName == "Alix"&&
                NativePrologueInventory.Equivalent(NativeProfile.Inventory.Export(),save.Bag),
                "reprise native du Temple sans retour au Camp ni lancement du Hall");
            GD.Print("PROLOGUE_INVENTORY_CARRY_OK : les identifiants, les usages et les ressources survivent au passage et à la reprise du Temple.");
            GD.Print("DESKTOP_FLOW_OK");
        }
        finally { File.Delete(path); }
    }

    void VerifyReturnToCamp()
    {
        try
        {
            NativePrologueTravel.BeginProof(GetTree());
            Require(_panel==Target.None&&!_arrived,"le seuil reste libre après le retour de la galerie");
            var departure=NativePrologueTravel.Destination("camp",NativePrologueTravel.CampTemple,4,_campArrival);
            NativePrologueTravel.VerifyCheckpoint(departure);
            WalkTo(_start);
            for(int i=0;i<600&&!_arrived;i++)Tick(.05f,false);
            Require(_arrived&&_panel==Target.None,"retour physique sans dialogue à l’entrée du Temple");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    static void Require(bool good, string fact) { if (!good) throw new InvalidOperationException(fact); }

}
