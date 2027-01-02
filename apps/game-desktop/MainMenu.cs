using Leds.GameEngine.Domain.Combats.Tactical;
using Godot;

public partial class MainMenu : Control
{
    readonly string[] discoveryLabels = ["Nouvelle traversée","Reprendre","Retour"];
    AudioStreamPlayer music = null!;
    VBoxContainer choices = null!;
    Button sound = null!;
    bool busy;
    PreferencesPanel preferences=null!;
    Control titleIdentity=null!, commandHost=null!;
    Label subheading=null!;
    Control sectionMark=null!;
    Action? returnTo;
    string draftName="";
    const string PublicTitle="Le tome des silences — Infinity way";

    public override void _Input(InputEvent e)
    {
        if(busy||titleMaterial==null||preferences?.Visible==true||e is not InputEventKey{Pressed:true,Echo:false} k)return;
        if(k.Keycode==Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            (returnTo??ConfirmQuit)();
        }
        else if(k.Keycode==Key.M && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            GetViewport().SetInputAsHandled();
            sound.EmitSignal(Button.SignalName.Pressed);
        }
    }

    ShaderMaterial titleMaterial=null!;
    float titleTime;
    bool reduced=>PlayerPreferences.Current.Reduced;
    NativeSaveArchive.ImportResult migration;
    NativeSaveArchive menuArchive=null!;
    string? drawPreviewDirectory;
    readonly List<Button> loadRows=[];
    const string TitleArt="res://assets/title/entre-les-pages.webp";
    public override void _Process(double delta)
    {
        if(titleMaterial==null)return;
        titleTime+=(float)delta;
        titleMaterial.SetShaderParameter("elapsed",titleTime);
    }
    void OpenNoOoluthPreview()=>GetTree().ChangeSceneToFile(NativeProfile.NoOoluthScene);
    void OpenNoOoluthCartographyProof()=>GetTree().ChangeSceneToFile("res://NoOoluthCartographyProof.tscn");
    public override void _Ready()
    {
        CampaignMusic.From(this)?.ResetCampaign();
        GameControls.Initialize();
        var args=OS.GetCmdlineUserArgs();
        if(args.Contains("--experience-smoke"))
        {
            try{ExperienceProof.Verify();ExplorerNotebook.VerifyExperience(this);}
            catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
            return;
        }
        if(args.Contains("--ghost-preview-smoke")){CallDeferred(nameof(OpenGhostPreview));return;}
        if(args.Contains("--passage-visual-smoke")){CallDeferred(nameof(StartPassageVisualProof));return;}
        if(args.Contains("--faille-flow-smoke")&&!GetTree().Root.HasMeta("fern_flow_started"))
        {
            GetTree().Root.SetMeta("fern_flow_started",true);CallDeferred(nameof(OpenGrottoPreview));return;
        }
        if(args.Any(a=>a is "--faille-preview" or "--faille-smoke" or "--faille-capture" or "--faille-tour" or "--faille-story-preview" or "--faille-story-film" or "--faille-story-smoke")&&!GetTree().Root.HasMeta("fern_preview_started"))
        {
            GetTree().Root.SetMeta("fern_preview_started",true);CallDeferred(nameof(OpenFernPreview));return;
        }
        if(args.Contains("--grotte-flow-smoke")&&!GetTree().Root.HasMeta("grotto_flow_started"))
        {
            GetTree().Root.SetMeta("grotto_flow_started",true);
            CallDeferred(nameof(StartGrottoFlowProof));return;
        }
        if((args.Contains("--folie-flow-smoke")||args.Contains("--folie-encounter-flow-smoke"))&&!GetTree().Root.HasMeta("folie_flow_started"))
        {
            GetTree().Root.SetMeta("folie_flow_started",true);
            CallDeferred(nameof(StartFolieFlowProof));return;
        }
        if(args.Any(a=>a is "--corridor-preview" or "--corridor-smoke" or "--corridor-tour" or "--corridor-capture")&&!GetTree().Root.HasMeta("corridor_preview_started"))
        {GetTree().Root.SetMeta("corridor_preview_started",true);CallDeferred(nameof(OpenCorridorPreview));return;}
        if(args.Contains("--faille-flow-smoke")&&NativePrologueTravel.Stage(GetTree())=="title-after-prologue")
        {
            try
            {
                Build();
                var path=GetTree().Root.GetMeta("prologue_completed_save").AsString();
                try
                {
                    var checkpoint=NativePrologueSave.Read(path);
                    if(checkpoint is not {Scene:"corridor",Completed:true,X:2928,Y:682}||
                        !NativePrologueInventory.Equivalent(checkpoint.Bag,NativeProfile.Inventory.Export()))
                        throw new InvalidOperationException("Reprise finale et inventaire non conservés.");
                    ((Button)choices.GetChild(0)).EmitSignal(Button.SignalName.Pressed);
                    Discovery(path);
                    if(!((Button)choices.GetChild(1)).Disabled||!choices.GetChildren().OfType<Label>().Any(l=>l.Text==PrologueConclusion.EndMessage))
                        throw new InvalidOperationException("La reprise ne doit pas rejouer le carton d’Acte II ni lancer une pièce inexistante.");
                    GD.Print("PROLOGUE_END_TITLE_OK : sauvegarde finale relue, titre réel, suite verrouillée.");
                }
                finally{System.IO.File.Delete(path);}
                GetTree().Quit();
            }
            catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
            return;
        }
        if(args.Contains("--noooluth-resume-smoke")&&!GetTree().Root.HasMeta("noooluth_resume_started"))
        {
            GetTree().Root.SetMeta("noooluth_resume_started",true);Build();CallDeferred(nameof(VerifyNoOoluthResume));return;
        }
        if(args.Contains("--noooluth-cartography-smoke"))
        {
            CallDeferred(nameof(OpenNoOoluthCartographyProof));return;
        }
        // All direct developer previews are write-denied by NativePrologueSave.
        if(args.Any(a=>a is "--noooluth-opening-smoke" or "--noooluth-opening-film" or "--noooluth-smoke" or "--noooluth-regional-smoke" or "--noooluth-basin-smoke" or "--noooluth-passage" or "--noooluth-ecology-smoke" or "--noooluth-traversals-smoke" or "--noooluth-rest-smoke" or "--noooluth-regional-route-smoke" or "--noooluth-tour" or "--noooluth-capture" or "--noooluth-preview" or "--noooluth-hotel-smoke" or "--noooluth-story-gates-smoke" or "--noooluth-lab-smoke" or "--noooluth-quest-smoke"
                     ||a.StartsWith("--noooluth-quest-capture=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-opening-samples=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-basin-samples=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-gallery=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-clips=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-at=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-world-capture=",StringComparison.Ordinal)
                     ||a.StartsWith("--noooluth-preview-route=",StringComparison.Ordinal))
            &&!GetTree().Root.HasMeta("noooluth_preview_started"))
        {
            GetTree().Root.SetMeta("noooluth_preview_started",true);NativeProfile.Resume=null;
            CallDeferred(nameof(OpenNoOoluthPreview));return;
        }
        if(args.Contains("--title-load-preview-smoke"))
        {
            Build();OpenPreviewArchive();return;
        }
        if(args.Contains("--title-smoke"))
        {
            Build();
            try
            {
                if(choices.GetChildCount()!=5 || !((Button)choices.GetChild(2)).Disabled ||
                    !ResourceLoader.Exists(TitleArt) ||
                    !ResourceLoader.Exists("res://assets/title/noctis-memoria-title.ogg"))
                    throw new InvalidOperationException("Écran titre incomplet");
                if(choices.Position.X+choices.Size.X/2!=836 || !ResourceLoader.Exists("res://assets/title/logotype.png"))
                    throw new InvalidOperationException("Accueil du Tome non centré.");
                Discovery();
                if(!choices.GetChildren().OfType<Button>().Select(b=>b.Text).SequenceEqual(discoveryLabels)) throw new InvalidOperationException("Entrées du Scénario");
                ((Button)choices.GetChild(0)).EmitSignal(Button.SignalName.Pressed);
                if(subheading.Text!="Le Porteur"||titleIdentity.Visible)throw new Exception("Saisie du prénom inaccessible.");
                void Escape()=>_Input(new InputEventKey{Pressed=true,Keycode=Key.Escape});
                draftName="Alix";
                ConfirmNewJourney(()=>throw new Exception("Écrasement déclenché sans validation."));
                Escape();
                if(choices.GetChildren().OfType<LineEdit>().Single().Text!="Alix")throw new Exception("Prénom perdu en annulant.");
                draftName="";
                Escape();Escape();
                if(!titleIdentity.Visible)throw new Exception("Retour au titre impossible.");
                VerifyPreferences();
                ((Button)choices.GetChild(4)).EmitSignal(Button.SignalName.Pressed);
                if(subheading.Text!="Quitter le jeu ?"||busy)throw new Exception("Confirmation de sortie absente.");
                Escape();
                sound.EmitSignal(Button.SignalName.Pressed);sound.EmitSignal(Button.SignalName.Pressed);
                GD.Print("TITLE_INFINITY_NAVIGATION_OK");
                PrologueVisualChecks.VerifyRuntimeAssets();
                PrologueVisualChecks.VerifyLive(this,"title");
                NativePrologueSave.Smoke();
                NativeSaveArchiveProof.Verify();
                NoOoluthSaveProof.Verify();
                NativeManualSaveOverlay.Verify(this);
                VerifyArchiveMenu();
                ExplorationMovement.Verify();
                ExplorationSoundscape.Verify();
                CallDeferred(nameof(VerifyAudioAndFinishTitle));
            }
            catch(Exception e){GD.PushError(e.Message);GetTree().Quit(1);}
            return;
        }
        if (args.Contains("--desktop-flow-smoke"))
        {
            Build();
            if(NativePrologueTravel.Stage(GetTree()) is "title-after-clearing" or "title-after-gallery")
            {
                try
                {
                    bool gallery=NativePrologueTravel.Stage(GetTree())=="title-after-gallery";
                    var path=GetTree().Root.GetMeta(gallery?"prologue_gallery_save":"prologue_backtrack_save").AsString();
                    var checkpoint=NativePrologueSave.Read(path)??throw new InvalidOperationException("Point de reprise du parcours de test absent.");
                    drawPreviewDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-title-flow-"+Guid.NewGuid().ToString("N"));
                    var testArchive=new NativeSaveArchive(drawPreviewDirectory);
                    if(testArchive.CreateManual(checkpoint,180)==null)throw new InvalidOperationException("Création manuelle du parcours de test refusée.");
                    OpenLoadMenu(testArchive);
                    var resume=loadRows.Single();
                    if(resume.Disabled)throw new InvalidOperationException("Charger doit proposer la carte déjà traversée.");
                    NativePrologueTravel.SetStage(GetTree(),gallery?"gallery-after-title":"clearing-after-title");
                    resume.EmitSignal(Button.SignalName.Pressed);
                    if(NativeProfile.Resume is null||NativeProfile.Resume.Scene!=checkpoint.Scene||!NativePrologueInventory.Equivalent(NativeProfile.Resume.Bag,checkpoint.Bag))
                        throw new InvalidOperationException("La sélection de l’archive doit préparer la vraie reprise.");
                    GD.Print("TITLE_MANUAL_LOAD_FLOW_OK : sélection native, reprise de "+checkpoint.Scene+" et sac conservé.");
                    System.IO.File.Delete(path);
                }
                catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
                return;
            }
            PrologueVisualChecks.VerifyRuntimeAssets();
            PrologueVisualChecks.VerifyLive(this,"title");
            ((Button)choices.GetChild(0)).EmitSignal(Button.SignalName.Pressed);
            ((Button)choices.GetChild(0)).EmitSignal(Button.SignalName.Pressed);
            var input = choices.GetChildren().OfType<LineEdit>().Single();
            input.Text = "Alix";
            input.EmitSignal(LineEdit.SignalName.TextSubmitted, input.Text);
            return;
        }
        // User arguments survive scene changes. Consume the preview once so Escape returns to the title.
        var root=GetTree().Root;
        if(args.Contains("--battle-depth-lab")&&!root.HasMeta("battle_depth_lab_started"))
        {root.SetMeta("battle_depth_lab_started",true);CallDeferred(nameof(OpenBattleDepthLab));return;}
        if(args.Any(a=>a is "--grotte-preview" or "--grotte-smoke" or "--grotte-capture" or "--grotte-tour" or "--grotte-story-smoke" or "--grotte-story-preview" or "--grotte-aftermath-smoke" or "--grotte-aftermath-preview" or "--grotte-aftermath-film")&&!root.HasMeta("grotte_preview_started"))
        {root.SetMeta("grotte_preview_started",true);CallDeferred(nameof(OpenGrottoPreview));return;}
        if(args.Any(a=>a is "--folie" or "--folie-smoke" or "--folie-capture" or "--folie-arrival-preview" or "--folie-arrival-capture")&&!root.HasMeta("folie_preview_started"))
        {root.SetMeta("folie_preview_started",true);CallDeferred(nameof(OpenFoliePreview));return;}
        if(args.Any(a=>a is "--lentilles" or "--lentilles-smoke" or "--lentilles-preview" or "--lentilles-capture" or "--lentilles-arrival-preview" or "--lentilles-arrival-capture" or "--lentilles-story-preview" or "--lentilles-story-capture" or "--lentilles-puzzle-capture" or "--lentilles-quick-input-smoke")&&!root.HasMeta("lentilles_started"))
        {root.SetMeta("lentilles_started",true);CallDeferred(nameof(OpenLensRoom));return;}
        if(args.Contains("--native-campaign-smoke")){CallDeferred(nameof(OpenCampaignSmoke));return;}
        if(args.Any(a=>a is "--clearing-intro-preview" or "--clearing-intro-smoke" or "--clearing-intro-autoplay" or "--clearing-duel"))
        {
            if (!root.HasMeta("clearing_preview_started"))
            {
                root.SetMeta("clearing_preview_started",true);
                CallDeferred(args.Contains("--clearing-duel") ? nameof(OpenDuel) : nameof(OpenClearingIntro));
                return;
            }
            if (args.Contains("--clearing-intro-smoke"))
            {
                Build();
                if(!GetTree().Root.HasMeta("clearing_arrival_verified"))
                {GD.PushError("La victoire doit repasser par la clairière jouable puis l’entrée ouest du Camp.");GetTree().Quit(1);return;}
                GD.Print("CLEARING_RETURN_OK");
                GetTree().Quit();
                return;
            }
        }
        if(args.Contains("--prologue-enemies-preview")&&!root.HasMeta("prologue_enemy_preview"))
        {root.SetMeta("prologue_enemy_preview",true);CallDeferred(nameof(OpenPrologueEnemies));return;}
        if(args.Any(a=>a is "--training" or "--training-smoke" or "--horizon-proof-smoke" || a.StartsWith("--horizon-capture=")) && !root.HasMeta("training_started"))
        { root.SetMeta("training_started",true); CallDeferred(nameof(OpenTraining)); return; }
        if(args.Contains("--decommission-palais-smoke"))
        {
            try
            {
                if(ResourceLoader.Exists("res://PalacePaintLab.tscn")||
                    ResourceLoader.Exists("res://assets/battle-stage/hall-vitraux.webp")||
                    ResourceLoader.Exists("res://assets/battle-stage/palier-archives.webp"))
                    throw new InvalidOperationException("Ancien Palais présent dans le livrable.");
                if(CampaignEnemyCatalog.All.Count!=11)
                    throw new InvalidOperationException("Bestiaire actif modifié.");
                GD.Print("PALACE_DECOMMISSION_NATIVE_OK : anciennes cartes retirées, onze ennemis de campagne conservés.");
                GetTree().Quit();
            }
            catch(Exception e){GD.PushError(e.Message);GetTree().Quit(1);}
            return;
        }
        if(args.Contains("--camp-arrival-preview"))
        {
            if(!root.HasMeta("camp_arrival_preview_started"))
            {root.SetMeta("camp_arrival_preview_started",true);NativeProfile.ArrivingFromClearing=true;CallDeferred(nameof(OpenCampSmoke));return;}
        }
        if(args.Contains("--smoke")||args.Contains("--camp-smoke")||args.Contains("--prologue-smoke")||args.Contains("--capture")||args.Any(a=>a.StartsWith("--camp-conversation-preview=",StringComparison.Ordinal)))
        { CallDeferred(nameof(OpenCampSmoke)); return; }
        Build();
    }

    void StartPassageVisualProof()
    {
        NativeProfile.Name="Alix";var bag=NativeProfile.Inventory=new NativePrologueInventory();bag.MarkTemplePresented();
        // This fixture resumes inside the already explored vestibule. Preserve
        // that visit in the baseline so VerifyBag still checks every other field.
        bag.VisitTempleRoom("temple");
        // A resumed vestibule already presents its active quests. Populate the
        // persisted automatic tracking before capturing the round-trip baseline,
        // just as a real player would have seen the journal on the previous map.
        QuestRegistry.Prologue("Explorez le vestibule et rejoignez la galerie.",bag,"Vestibule du temple");
        if(bag.Quests.IsFollowed(NativePrologueInventory.TempleSecretsQuest)||
           !bag.Quests.IsFollowed(NativePrologueInventory.TempleExplorationQuest))
            throw new InvalidOperationException("Seule l’exploration facultative du temple doit être suivie avec la principale.");
        NativeProfile.Resume=NativePrologueTravel.Destination("temple",NativePrologueTravel.TempleGalleryReturn,4,2);
        NativePrologueTravel.UpdateProofBag(GetTree());
        GetTree().ChangeSceneToFile(NativeProfile.TempleScene);
    }
    void StartGrottoFlowProof()
    {
        try
        {
            NativeProfile.Name="Alix";var bag=NativeProfile.Inventory=new NativePrologueInventory();
            if(OS.GetCmdlineUserArgs().Contains("--gear-balance"))
            {
                bag.GrantPrologueKit();bag.RestoreAtInn(["porteur","mina","thomas","mane"]);
                if(bag.EffectiveStatsFor("porteur").MaxVitality!=950)throw new InvalidOperationException("Équipement initial du test Salamandre absent.");
                GD.Print("SALAMANDER_STARTER_KIT_OK : quatre héros équipés, ressources pleines.");
            }
            bag.IntroduceArtsFromStory();bag.ObserveLensRock();
            if(!bag.MoveLensRock())throw new InvalidOperationException("Passage du temple fermé.");
            bag.FolieEncounters.MarkPresented();
            var wounded=bag.Export();
            bag=NativeProfile.Inventory=NativePrologueInventory.Restore(wounded with{
                Vitality=1,Mana=0,Companions=wounded.Companions!.Select(c=>c with{Vitality=1,Mana=0}).ToArray()});
            NativePrologueTravel.SetStage(GetTree(),"grotto-proof-folie");
            var checkpoint=NativePrologueTravel.Destination("folie",NativePrologueTravel.FolieGrottoReturn,4,2);
            NativePrologueTravel.VerifyCheckpoint(checkpoint);NativePrologueTravel.Pass(GetTree(),checkpoint);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void StartFolieFlowProof()
    {
        try
        {
            NativeProfile.Name="Alix";NativeProfile.Inventory=new NativePrologueInventory();
            NativeProfile.Inventory.IntroduceArtsFromStory();
            NativeProfile.Inventory.ObserveLensRock();
            if(!NativeProfile.Inventory.MoveLensRock())throw new InvalidOperationException("Impossible de préparer le passage dégagé.");
            bool encounter=OS.GetCmdlineUserArgs().Contains("--folie-encounter-flow-smoke");
            if(encounter)
            {
                var meter=NativeProfile.Inventory.FolieEncounters;
                meter.MarkPresented();
                meter.ObserveMovement(meter.ThresholdSteps*FolieEncounterMeter.UnitsPerStep-20);
            }
            NativePrologueTravel.UpdateProofBag(GetTree());
            NativePrologueTravel.SetStage(GetTree(),encounter?"folie-proof-encounter-lentilles":"folie-proof-first-lentilles");
            var checkpoint=NativePrologueTravel.Destination("lentilles",NativePrologueTravel.LentillesEntrance,4,2);
            NativePrologueTravel.VerifyCheckpoint(checkpoint);
            NativePrologueTravel.Pass(GetTree(),checkpoint);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void OpenFoliePreview()=>Open("res://TempleFolie.tscn");
    void OpenFernPreview()=>Open(NativeProfile.FernScene);
    void OpenCorridorPreview()=>Open(NativeProfile.CorridorScene);
    void OpenGrottoPreview()=>Open("res://TempleGrotto.tscn");
    void OpenBattleDepthLab()
    {
        var inventory=new NativePrologueInventory();
        inventory.IntroduceArtsFromStory();
        BattleScreen.OpenGrotto(GetTree(),inventory,null);
    }
    void OpenLensRoom()=>Open("res://TempleLentilles.tscn");
    void OpenCampaignSmoke()=>Open("res://NativeCampaignSmoke.tscn");
    void OpenCampSmoke() => Open(NativeProfile.CampScene);
    void OpenClearingIntro() => Open(NativeProfile.ClearingScene);
    void OpenDuel() => BattleScreen.OpenPreview(GetTree(),BattleStage.Clearing);
    void OpenPrologueEnemies()=>BattleScreen.OpenProloguePreview(GetTree());
    async void VerifyAudioAndFinishTitle()
    {
        try{await NativePrologueTravel.VerifyAmbientPrewarm(GetTree());await ExplorationSoundscape.VerifyRuntime(this);await NativePickupSound.VerifyRuntime(this);await CampaignMusic.VerifyRuntime(this);GD.Print("TITLE_SMOKE_OK");GetTree().Quit();}
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void OpenTraining() => BattleScreen.OpenPreview(GetTree(),BattleStage.Training);

    void Build()
    {
        NativePrologueSave.StopClock();
        migration=NativePrologueSave.InitializeArchive();
        menuArchive=NativePrologueSave.Archive;
        titleMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://assets/title/palace-veilles.gdshader")};
        titleMaterial.SetShaderParameter("motion_scale",reduced?0f:1f);
        var image=new TextureRect {
            Texture=GD.Load<Texture2D>(TitleArt),Material=titleMaterial,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=MouseFilterEnum.Ignore,
        };
        AddChild(image);image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        titleIdentity=new Control{MouseFilter=MouseFilterEnum.Ignore};
        AddChild(titleIdentity);titleIdentity.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        GetWindow().Title=PublicTitle;
        var logo=GD.Load<Texture2D>("res://assets/title/logotype.png");
        titleIdentity.AddChild(new TextureRect{Texture=logo,Position=new(500,0),Name="Logotype",
            MouseFilter=MouseFilterEnum.Ignore,AccessibilityName=PublicTitle});
        commandHost=new Control{MouseFilter=MouseFilterEnum.Ignore};
        AddChild(commandHost);commandHost.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        sectionMark=new Control{MouseFilter=MouseFilterEnum.Ignore};
        commandHost.AddChild(sectionMark);
        sectionMark.AddChild(new TextureRect{Texture=new AtlasTexture{Atlas=logo,Region=new Rect2(0,0,672,147)},
            Position=new(500,0),MouseFilter=MouseFilterEnum.Ignore});
        sectionMark.AddChild(TitleMenuStyle.Label("L E   T O M E   D E S   S I L E N C E S",new Rect2(536,159,600,48),23,TitleMenuStyle.Gold));
        subheading=TitleMenuStyle.Label("",new Rect2(493,224,686,95),33,TitleMenuStyle.Ivory);
        commandHost.AddChild(subheading);
        commandHost.Draw+=()=>{
            float y=titleIdentity.Visible?783:335;
            float w=titleIdentity.Visible?105:208;
            foreach(int side in new[]{-1,1})
                commandHost.DrawLine(new(836+side*14,y),new(836+side*w,y),new Color("dcb56f99"),1,true);
            commandHost.DrawColoredPolygon([new(836,y-8),new(840,y),new(836,y+8),new(832,y)],TitleMenuStyle.Gold);
        };
        choices=new VBoxContainer();commandHost.AddChild(choices);
        preferences=new PreferencesPanel(this,(_,next)=>titleMaterial.SetShaderParameter("motion_scale",next.Reduced?0f:1f));
        var stream=GD.Load<AudioStreamOggVorbis>("res://assets/title/noctis-memoria-title.ogg");
        stream.Loop=true;
        music=new AudioStreamPlayer{Stream=stream,Bus=GameAudio.Music,VolumeDb=Mathf.LinearToDb(.22f)};
        AddChild(music);
        if(!OS.GetCmdlineUserArgs().Any(a=>a.EndsWith("-smoke",StringComparison.Ordinal)))music.Play();
        sound=new Button{Text="♫   Noctis Memoria   ·   M",Position=new Vector2(34,872),Size=new Vector2(290,54),Flat=true,Alignment=HorizontalAlignment.Left,FocusMode=FocusModeEnum.None};
        sound.AddThemeFontSizeOverride("font_size",NativeTypography.Body);sound.AddThemeColorOverride("font_color",TitleMenuStyle.Ivory);
        commandHost.AddChild(sound);
        sound.Pressed+=()=>{music.StreamPaused=!music.StreamPaused;sound.Text=music.StreamPaused?"♫   Musique coupée   ·   M":"♫   Noctis Memoria   ·   M";};
        var hints=TitleMenuStyle.Label("↑ ↓   Naviguer    ·    Entrée   Valider    ·    Échap   Retour",new Rect2(1110,876,525,42),NativeUi.ShortcutFontSize,NativeUi.ShortcutInk,ThemeDB.FallbackFont);
        hints.HorizontalAlignment=HorizontalAlignment.Right;commandHost.AddChild(hints);
        Main();
    }

    void ResetChoices(string heading="",Action? back=null,bool archive=false)
    {
        foreach(Node n in choices.GetChildren()){choices.RemoveChild(n);n.QueueFree();}
        loadRows.Clear();
        returnTo=back;
        bool home=heading=="";
        titleIdentity.Visible=home;
        sectionMark.Visible=subheading.Visible=!home;
        subheading.Text=heading;
        subheading.AddThemeFontSizeOverride("font_size",NativeTypography.Title);
        titleMaterial.SetShaderParameter("submenu",home?0f:1f);
        float width=archive?668:510;
        choices.AddThemeConstantOverride("separation",home?3:archive?7:10);
        choices.CustomMinimumSize=new(width,0);
        choices.Size=new(width,0);
        choices.Position=new(836-width/2,home?496:archive?356:heading=="Découvrir le Palais"?456:395);
        commandHost.QueueRedraw();
    }

    void ConfirmQuit()
    {
        ResetChoices("Quitter le jeu ?",Main);
        Command("Quitter",QuitFromTitle);
        Command("Retour",Main).GrabFocus();
    }

    async void QuitFromTitle()
    {
        busy=true;
        music.Stop();
        music.Stream=null;
        // Allow the audio server to release the title stream before shutdown.
        await ToSignal(GetTree().CreateTimer(.15),SceneTreeTimer.SignalName.Timeout);
        if(IsInsideTree())GetTree().Quit();
    }

    Button Command(string text, Action action, bool enabled=true)
    {
        var button=TitleMenuStyle.Command(text,()=>{if(!busy)action();},enabled,text.Length>22?24:34);
        choices.AddChild(button);
        return button;
    }

    void Main()
    {
        if(busy)return;
        ResetChoices();
        Command("Découvrir le Palais",Discovery).GrabFocus();
        Command("Charger une partie",()=>OpenLoadMenu(menuArchive));
        var locked=Command("Infinity way",()=>{},false);
        locked.FocusMode=FocusModeEnum.None;
        locked.TooltipText="En construction";
        locked.Draw+=()=>{
            var at=new Vector2(locked.Size.X/2-109,locked.Size.Y/2);
            locked.DrawArc(at,5,Mathf.Pi,Mathf.Tau,18,TitleMenuStyle.Muted,2,true);
            locked.DrawRect(new Rect2(at.X-8,at.Y,16,12),TitleMenuStyle.Muted,false,2);
        };
        Command("Paramètres",preferences.Open);
        Command("Quitter",ConfirmQuit);
        foreach(var b in choices.GetChildren().OfType<Button>())b.CustomMinimumSize=new(0,51);
    }

    void Discovery()
    {
        ResetChoices("Découvrir le Palais",Main);
        Command(discoveryLabels[0],PlayerName).GrabFocus();
        NativeSaveArchive.Entry? latest=null;
        bool archiveUnreadable=false;
        try{latest=menuArchive.Latest();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){archiveUnreadable=true;}
        bool available=NativePrologueTravel.CanResume(latest?.Snapshot);
        Command(discoveryLabels[1],()=>{if(latest!=null)ResumeEntry(latest,menuArchive,Discovery);},available);
        Command(discoveryLabels[2],Main);
        if(NativePrologueTravel.CompletedCorridor(latest?.Snapshot))Notice(available?"Poursuivre vers No’Ooluth · Acte II":PrologueConclusion.EndMessage);
        else if(latest?.Snapshot.Scene=="noooluth"&&!available)Notice("La région de No’Ooluth est indisponible. Votre sauvegarde a été conservée.");
        if(archiveUnreadable)Notice("Impossible de lire les sauvegardes. Aucun fichier n’a été modifié.");
    }
    // Existing genuine return-through-title proofs use an explicit path rather
    // than reading or writing a player’s real archive.
    void Discovery(string checkpointPath)
    {
        ResetChoices("Découvrir le Palais",Main);
        Command(discoveryLabels[0],PlayerName).GrabFocus();
        var checkpoint=NativePrologueSave.Read(checkpointPath);
        bool available=NativePrologueTravel.CanResume(checkpoint);
        Command(discoveryLabels[1],()=>{if(NativePrologueTravel.PrepareResume(checkpoint) is {} prepared)ResumeSnapshot(prepared);},available);
        Command(discoveryLabels[2],Main);
        if(NativePrologueTravel.CompletedCorridor(checkpoint))Notice(available?"Poursuivre vers No’Ooluth · Acte II":PrologueConclusion.EndMessage);
    }
    void Notice(string text)
    {
        var notice=new Label{Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new(choices.Size.X,44),HorizontalAlignment=HorizontalAlignment.Center};
        notice.AddThemeColorOverride("font_color",TitleMenuStyle.Gold);notice.AddThemeFontSizeOverride("font_size",NativeTypography.Body);choices.AddChild(notice);
    }

    void OpenLoadMenu(NativeSaveArchive archive)
    {
        ResetChoices("Charger une partie",Main,true);
        var caption=new Label{Text="Sélectionnez une traversée",HorizontalAlignment=HorizontalAlignment.Center};
        caption.AddThemeColorOverride("font_color",TitleMenuStyle.Gold);
        caption.AddThemeFontSizeOverride("font_size",NativeTypography.Section);choices.AddChild(caption);
        if(migration is NativeSaveArchive.ImportResult.Unreadable or NativeSaveArchive.ImportResult.Failed)
            Notice("L’ancienne sauvegarde n’a pas pu être importée. Son fichier a été conservé.");
        var scroll=new ScrollContainer{CustomMinimumSize=new(668,303),FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical=SizeFlags.ExpandFill};
        choices.AddChild(scroll);
        var rows=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};rows.AddThemeConstantOverride("separation",8);scroll.AddChild(rows);
        bool failed=false;
        try
        {
            // One manifest probe per listing. Selecting a slot revalidates it.
            var forest=new Lazy<bool>(()=>NativePrologueTravel.NoOoluthReady);
            var automatic=archive.Automatic();
            if(automatic.Occupied)AddLoadRow(rows,"Sauvegarde automatique",automatic,archive,forest);
            foreach(var manual in archive.Manuals())AddLoadRow(rows,$"Sauvegarde {manual.Id:00}",manual.Save,archive,forest);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            failed=true;
            caption.Text="Lecture impossible";
            rows.AddChild(TitleMenuStyle.Label("Impossible de lire le dossier de sauvegardes.",new Rect2(12,12,630,55),30,TitleMenuStyle.Ivory));
        }
        if(!failed&&loadRows.Count==0)
        {
            caption.Text="Aucune sauvegarde disponible.";
            rows.AddChild(TitleMenuStyle.Label("Commencez une traversée pour retrouver ici votre progression.",new Rect2(0,0,630,70),22,TitleMenuStyle.Ivory));
        }
        var back=Command("Retour",Main);
        var focus=loadRows.Where(row=>!row.Disabled).Append(back).ToArray();
        for(int i=0;i<focus.Length;i++)
        {
            if(i>0)focus[i].FocusNeighborTop=focus[i].GetPathTo(focus[i-1]);
            if(i+1<focus.Length)focus[i].FocusNeighborBottom=focus[i].GetPathTo(focus[i+1]);
        }
        focus[0].GrabFocus();
    }
    void AddLoadRow(VBoxContainer rows,string name,NativeSaveArchive.ReadResult result,NativeSaveArchive archive,Lazy<bool> forest)
    {
        var entry=result.Entry;
        bool available=NativePrologueTravel.CanResume(entry?.Snapshot,forest);
        bool finished=NativePrologueTravel.CompletedCorridor(entry?.Snapshot);
        string details=entry==null?"Sauvegarde illisible · fichier préservé":
            $"{NativeSavePresentation.Name(entry)}   ·   {NativeSavePresentation.Location(entry)}";
        string time=entry==null?"":$"{NativeSavePresentation.Date(entry)}    ·    {NativeSavePresentation.Duration(entry)}";
        if(finished)time+=available?"    ·    Acte II disponible":"    ·    Suite à venir";
        else if(entry?.Snapshot.Scene=="noooluth"&&!available)time+="    ·    Région indisponible";
        if(result.Status==NativeSaveArchive.Status.Recovered)time+="    ·    Copie de secours";
        var row=new HBoxContainer{CustomMinimumSize=new(630,94)};row.AddThemeConstantOverride("separation",12);rows.AddChild(row);
        if(entry!=null&&TitleMenuStyle.Thumbnail(entry.Snapshot.Scene) is {} source&&ResourceLoader.Exists(source))
        {
            var thumbnail=new TextureRect{Texture=GD.Load<Texture2D>(source),CustomMinimumSize=new(112,91),
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,MouseFilter=MouseFilterEnum.Ignore};
            row.AddChild(thumbnail);
        }
        var button=TitleMenuStyle.Command($"{name}\n{details}\n{time}",()=>{if(!busy&&entry!=null)ResumeEntry(entry,archive,()=>OpenLoadMenu(archive));},available,20,true);
        button.CustomMinimumSize=new(492,91);button.SizeFlagsHorizontal=SizeFlags.ExpandFill;button.ClipText=true;button.TooltipText=button.Text;
        row.AddChild(button);loadRows.Add(button);
    }

    void ResumeEntry(NativeSaveArchive.Entry entry,NativeSaveArchive archive,Action back)
    {
        if(!NativePrologueTravel.CanResume(entry.Snapshot))return;
        void Resume()
        {
            // Prepare only after the actual choice. Do not write to the source
            // save or the auto; the forest writes after a valid arrival.
            if(NativePrologueTravel.PrepareResume(entry.Snapshot) is not {} checkpoint)
            {Notice("La région est indisponible. Votre sauvegarde a été conservée.");return;}
            NativePrologueSave.ResumeClock(entry);
            ResumeSnapshot(checkpoint);
        }
        if(archive.Automatic().Status==NativeSaveArchive.Status.Unreadable)
            ConfirmShelter(archive,Resume,back);
        else Resume();
    }
    void ConfirmShelter(NativeSaveArchive archive,Action continuation,Action back)
    {
        ResetChoices("Sauvegarde automatique illisible",back);
        Notice("L’enregistrement automatique est illisible ou appartient à une version incompatible. Pour poursuivre, le jeu peut le mettre à l’abri dans un dossier de récupération. Les fichiers d’origine seront conservés et les sauvegardes manuelles ne seront pas modifiées.");
        Command("Mettre à l’abri et continuer",()=>
        {
            if(archive.ShelterUnreadableAutomatic())continuation();
            else Notice("La mise à l’abri a échoué. Les fichiers n’ont pas été effacés.");
        });
        Command("Annuler",back).GrabFocus();
    }
    void ResumeSnapshot(NativePrologueSave.Snapshot checkpoint)
    {
        var bag=NativePrologueInventory.Restore(checkpoint.Bag);
        if((checkpoint.Scene!="noooluth"||bag.PrologueEquipmentGranted)&&bag.GrantPrologueKit())
            checkpoint=checkpoint with{Bag=bag.Export()};
        NativeProfile.NewPrologue=false;NativeProfile.ArrivingFromClearing=false;
        NativeProfile.QuestNotices=new();NativeProfile.VeilCycle=new();
        NativeProfile.Resume=checkpoint;NativeProfile.ResumeCamp=false;
        NativeProfile.Name=checkpoint.Name??"";
        NativeProfile.NoOoluth=NoOoluthProgress.Restore(checkpoint.NoOoluth);
        if(checkpoint.Scene=="noooluth")NativeProfile.WorldTime=NativeProfile.NoOoluth.Time;
        else{NativeProfile.WorldTime=new();NativeProfile.WorldTime.Restore(checkpoint.WorldTime);}
        TransitionTo(NativePrologueTravel.ScenePath(checkpoint.Scene));
    }

    void ConfirmNewJourney(Action launch)
    {
        ResetChoices("Nouvelle traversée",PlayerName);
        Notice("La prochaine sauvegarde automatique remplacera la précédente. Les sauvegardes manuelles resteront disponibles.");
        Command("Commencer",launch);
        Command("Annuler",PlayerName).GrabFocus();
    }

    void PlayerName()
    {
        ResetChoices("Le Porteur",Discovery);
        choices.AddChild(TitleMenuStyle.Label("Prénom du Porteur",new Rect2(0,0,510,45),30,TitleMenuStyle.Gold));
        var input=new LineEdit{Text=draftName,PlaceholderText="Votre prénom",MaxLength=30,
            Alignment=HorizontalAlignment.Center,CustomMinimumSize=new(510,62)};
        input.TextChanged+=value=>draftName=value;
        var automatic=menuArchive.Automatic();
        if(automatic.Status==NativeSaveArchive.Status.Unreadable)
            Notice("La sauvegarde automatique est illisible. Vous pourrez choisir de la mettre à l’abri avant de commencer.");

        var field=new StyleBoxFlat{BgColor=new Color("10192b90"),BorderWidthBottom=2,BorderColor=TitleMenuStyle.Gold};
        input.AddThemeStyleboxOverride("normal",field);
        input.AddThemeStyleboxOverride("focus",new StyleBoxEmpty());
        input.AddThemeColorOverride("font_color",TitleMenuStyle.Ivory);
        input.AddThemeFontOverride("font",Veilles.Title);
        input.AddThemeFontSizeOverride("font_size",NativeTypography.Body);
        choices.AddChild(input);
        void Start(){
            if(busy)return;
            string name=input.Text.Trim();
            void Launch()
            {
                NativeProfile.ResumeCamp=false;NativeProfile.ArrivingFromClearing=false;
                NativeProfile.Resume=null;
                NativeProfile.NewPrologue=true;NativeProfile.QuestNotices=new(announceInitial:true);NativeProfile.VeilCycle=new();NativeProfile.Inventory=new();NativeProfile.Inventory.GrantPrologueKit();NativeProfile.Inventory.RestoreAtInn(["porteur","mina","thomas","mane"]);NativeProfile.NoOoluth=new();NativeProfile.WorldTime=new();
                NativeProfile.Name=name;
                NativePrologueSave.StartNewClock();
                TransitionTo(NativeProfile.ClearingScene,true);
            }
            draftName=input.Text;
            var current=menuArchive.Automatic();
            if(current.Status==NativeSaveArchive.Status.Unreadable)
                ConfirmShelter(menuArchive,Launch,PlayerName);
            else if(current.Occupied)ConfirmNewJourney(Launch);
            else Launch();
        }
        Command("Commencer",Start);
        Command("Retour",Discovery);
        input.TextSubmitted+=_=>Start();
        input.GrabFocus();
    }

    void TransitionTo(string scene,bool enterGate=false)
    {
        busy=true;
        var cover=new ColorRect{Color=Colors.Black,Modulate=new Color(1,1,1,0)};
        AddChild(cover);cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        float duration=enterGate&&!reduced?1.75f:.55f;
        var t=CreateTween();t.SetParallel(true);
        t.TweenProperty(titleIdentity,"modulate:a",0,.45).SetTrans(Tween.TransitionType.Sine);
        t.TweenProperty(commandHost,"modulate:a",0,.45).SetTrans(Tween.TransitionType.Sine);
        if(enterGate&&!reduced)t.TweenMethod(Callable.From<float>(value=>titleMaterial.SetShaderParameter("entrance_zoom",value)),0f,1f,1.35f).SetDelay(.40f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        var fade=t.TweenProperty(cover,"modulate:a",1,enterGate&&!reduced?.70f:.55f).SetTrans(Tween.TransitionType.Sine);
        if(enterGate&&!reduced)fade.SetDelay(1.05f);
        t.TweenProperty(music,"volume_db",-48,duration);
        t.SetParallel(false).TweenCallback(Callable.From(()=>Open(scene)));
    }

    void OpenPreviewArchive()
    {
        drawPreviewDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-title-preview-"+Guid.NewGuid().ToString("N"));
        var store=new NativeSaveArchive(drawPreviewDirectory);
        var bag=new NativePrologueInventory();
        var camp=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"camp","Alix",208,864,false,3,CampArrival:2,Bag:bag.Export());
        store.CreateManual(camp,620);
        bag.IntroduceArtsFromStory();bag.ObserveLensRock();bag.MoveLensRock();
        var grotto=camp with{Scene="grotte",Phase=4,TempleLayout=NativePrologueSave.GrottoLayout,X=320,Y=450,Bag=bag.Export()};
        store.CreateManual(grotto,1190);
        store.WriteAutomatic(grotto,1320);
        OpenLoadMenu(store);
    }
    public override void _ExitTree()
    {
        if(drawPreviewDirectory==null)return;
        try{if(Directory.Exists(drawPreviewDirectory))Directory.Delete(drawPreviewDirectory,true);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){GD.PushWarning("Nettoyage de la prévisualisation impossible.");}
    }

    void VerifyNoOoluthResume()
    {
        try
        {
            if(!NativePrologueTravel.NoOoluthReady)throw new InvalidOperationException("Le territoire de No’Ooluth doit être réellement disponible pour la preuve de reprise.");
            var checkpoint=NoOoluthSaveProof.CompletedFixture();
            drawPreviewDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-title-noooluth-"+Guid.NewGuid().ToString("N"));
            var store=new NativeSaveArchive(drawPreviewDirectory);
            if(store.CreateManual(checkpoint,7200)==null||!store.WriteAutomatic(checkpoint,7200))throw new InvalidOperationException("Préparation de l’ancienne archive complétée refusée.");
            var manual=store.FilePath(1,NativeSaveArchive.Kind.Manual);var automatic=store.FilePath(0,NativeSaveArchive.Kind.Automatic);
            byte[] originalManual=System.IO.File.ReadAllBytes(manual),originalAuto=System.IO.File.ReadAllBytes(automatic);
            OpenLoadMenu(store);
            if(loadRows.Count!=2||loadRows.Any(row=>row.Disabled)||loadRows.Any(row=>!row.Text.Contains("Acte II disponible"))||
                !originalManual.SequenceEqual(System.IO.File.ReadAllBytes(manual))||!originalAuto.SequenceEqual(System.IO.File.ReadAllBytes(automatic)))
                throw new InvalidOperationException("Ouvrir la liste ne doit ni bloquer ni réécrire l’ancienne archive complétée.");
            NativeProfile.Inventory=NativePrologueInventory.Restore(checkpoint.Bag);
            NativePrologueTravel.UpdateProofBag(GetTree());NativePrologueTravel.SetStage(GetTree(),"noooluth-resume-title");
            loadRows[1].EmitSignal(Button.SignalName.Pressed);
            if(NativeProfile.Resume is not {Scene:"noooluth",NoOoluth.RegionId:"canopy",NoOoluth.Layer:"ground",Completed:false} resumed||
                !NativePrologueInventory.Equivalent(checkpoint.Bag,resumed.Bag)||!originalManual.SequenceEqual(System.IO.File.ReadAllBytes(manual))||
                !originalAuto.SequenceEqual(System.IO.File.ReadAllBytes(automatic))||NativePrologueSave.PlaySeconds is not >=7200)
                throw new InvalidOperationException("La migration à la sélection doit préserver la progression, la durée et les fichiers source.");
            GD.Print("NOOOLUTH_LEGACY_ARCHIVE_OK : sélection native, même sac, même durée et archives complétées d’origine intactes.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    void VerifyArchiveMenu()
    {
        string directory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-title-archive-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new NativeSaveArchive(directory);
            OpenLoadMenu(store);
            if(loadRows.Count!=0)throw new InvalidOperationException("Archive vide non reconnue.");
            var camp=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"camp","Alix",208,864,false,3,
                CampArrival:2,Bag:new NativePrologueInventory().Export());
            if(store.CreateManual(camp,3720)==null||!store.WriteAutomatic(camp with{Name="Bérénice"},1234))
                throw new InvalidOperationException("Impossible de préparer deux sauvegardes indépendantes pour le titre.");
            OpenLoadMenu(store);
            if(loadRows.Count!=2||loadRows.Any(row=>row.Disabled)||!loadRows[0].Text.Contains("automatique")||
                !loadRows[0].Text.Contains("Bérénice")||!loadRows[1].Text.Contains("Alix")||
                !loadRows[1].Text.Contains("1 h 02"))throw new InvalidOperationException("Liste de chargement incomplète.");
            var bag=new NativePrologueInventory();bag.IntroduceArtsFromStory();bag.ObserveLensRock();bag.MoveLensRock();
            bag.Grotto.Present();bag.Grotto.Begin();bag.Grotto.Complete();bag.Grotto.FinishAftermath();bag.CompleteFernIntro();
            var finale=camp with{Scene="corridor",Phase=4,Completed=true,TempleLayout=NativePrologueSave.CorridorLayout,
                X=NativePrologueSave.PrologueEndX,Y=NativePrologueSave.PrologueEndY,Bag=bag.Export()};
            if(store.CreateManual(finale,7200)==null)throw new InvalidOperationException("Préparation du point final refusée.");
            OpenLoadMenu(store);
            bool forestReady=NativePrologueTravel.NoOoluthReady;
            if(loadRows.Count!=3||loadRows.Count(row=>row.Disabled)!=(forestReady?0:1)||
                !loadRows.Single(row=>row.Text.Contains("Prologue terminé")).Text.Contains(forestReady?"Acte II disponible":"Suite à venir"))
                throw new InvalidOperationException("La conclusion sauvegardée reste lisible et ne continue que vers une forêt réellement disponible.");
            string autoFile=store.FilePath(0,NativeSaveArchive.Kind.Automatic);
            System.IO.File.WriteAllText(autoFile,"fichier illisible de vérification");
            OpenLoadMenu(store);
            loadRows.Single(row=>!row.Disabled&&row.Text.Contains("Camp des fouilles")).EmitSignal(Button.SignalName.Pressed);
            if(!subheading.Text.Contains("illisible")||!System.IO.File.Exists(autoFile)||busy)
                throw new InvalidOperationException("La reprise manuelle avec auto illisible doit demander une confirmation avant chargement.");
            choices.GetChildren().OfType<Button>().Single(b=>b.Text=="Annuler").EmitSignal(Button.SignalName.Pressed);
            if(System.IO.File.ReadAllText(autoFile)!="fichier illisible de vérification"||loadRows.Count!=3||busy)
                throw new InvalidOperationException("Annuler la mise à l’abri doit préserver les fichiers et rendre le choix.");
            GD.Print("TITLE_SAVE_ARCHIVE_UI_OK : archive vide, automatique, manuelle, fin durable, refus et métadonnées réelles.");
            Main();
        }
        finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }

    void Open(string scene)
    {
        var status=GetTree().ChangeSceneToFile(scene);
        if(status!=Error.Ok){GD.PushError($"Ouverture impossible : {scene} ({status})");GetTree().Quit(1);}
    }
}
