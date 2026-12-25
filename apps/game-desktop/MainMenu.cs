using Godot;

public partial class MainMenu : Control
{
    readonly string[] discoveryLabels = ["Nouvelle traversée","Reprendre","Retour"];
    AudioStreamPlayer music = null!;
    VBoxContainer choices = null!;
    Button sound = null!;
    bool busy;
    public override void _Ready()
    {
        var args=OS.GetCmdlineUserArgs();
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
        if(args.Contains("--title-smoke"))
        {
            Build();
            try
            {
                if(choices.GetChildCount()!=2 || !((Button)choices.GetChild(1)).Disabled ||
                    !ResourceLoader.Exists("res://assets/title/palace-arrival.webp") ||
                    !ResourceLoader.Exists("res://assets/title/noctis-memoria-title.ogg"))
                    throw new InvalidOperationException("Écran titre incomplet");
                Discovery();
                if(!choices.GetChildren().OfType<Button>().Select(b=>b.Text).SequenceEqual(discoveryLabels)) throw new InvalidOperationException("Entrées du Scénario");
                PrologueVisualChecks.VerifyRuntimeAssets();
                PrologueVisualChecks.VerifyLive(this,"title");
                NativePrologueSave.Smoke();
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
                    Discovery(path);
                    var resume=(Button)choices.GetChild(1);
                    if(resume.Disabled)throw new InvalidOperationException("Reprendre doit proposer la carte déjà traversée.");
                    NativePrologueTravel.SetStage(GetTree(),gallery?"gallery-after-title":"clearing-after-title");
                    resume.EmitSignal(Button.SignalName.Pressed);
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
        if(args.Any(a=>a is "--training" or "--training-smoke") && !root.HasMeta("training_started"))
        { root.SetMeta("training_started",true); CallDeferred(nameof(OpenTraining)); return; }
        if(args.Any(a=>a is "--hall-paint" or "--palier-paint" or "--palace-smoke"))
        { CallDeferred(nameof(OpenPalaceLab)); return; }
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
        NativeProfile.Resume=NativePrologueTravel.Destination("temple",NativePrologueTravel.TempleGalleryReturn,4,2);
        NativePrologueTravel.UpdateProofBag(GetTree());
        GetTree().ChangeSceneToFile(NativeProfile.TempleScene);
    }
    void StartGrottoFlowProof()
    {
        try
        {
            NativeProfile.Name="Alix";var bag=NativeProfile.Inventory=new NativePrologueInventory();
            bag.IntroduceArtsFromStory();bag.ObserveLensRock();
            if(!bag.MoveLensRock())throw new InvalidOperationException("Passage du temple fermé.");
            bag.FolieEncounters.MarkPresented();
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
        try{await ExplorationSoundscape.VerifyRuntime(this);GD.Print("TITLE_SMOKE_OK");GetTree().Quit();}
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void OpenTraining() => BattleScreen.OpenPreview(GetTree(),BattleStage.Training);
    void OpenPalaceLab() => Open("res://PalacePaintLab.tscn");

    void Build()
    {
        var image=new TextureRect {
            Texture=GD.Load<Texture2D>("res://assets/title/palace-arrival.webp"),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=MouseFilterEnum.Ignore,
        };
        AddChild(image);image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade=new ColorRect{Color=new Color(.025f,.02f,.045f,.4f), MouseFilter=MouseFilterEnum.Ignore};
        AddChild(shade);shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var host=new CenterContainer();AddChild(host);host.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var stack=new VBoxContainer{Alignment=BoxContainer.AlignmentMode.Center,CustomMinimumSize=new(580,0)};
        stack.AddThemeConstantOverride("separation",22);
        host.AddChild(stack);
        var heading=new Label{Text="Le tome des silences - Infinite way",HorizontalAlignment=HorizontalAlignment.Center};
        heading.AddThemeColorOverride("font_color",NativeUi.Text);
        heading.AddThemeFontSizeOverride("font_size",52);
        stack.AddChild(heading);
        var border=new ColorRect{Color=NativeUi.Gold,CustomMinimumSize=new(0,1),MouseFilter=MouseFilterEnum.Ignore};
        stack.AddChild(border);
        choices=new VBoxContainer(); choices.AddThemeConstantOverride("separation",12);stack.AddChild(choices);
        var stream=GD.Load<AudioStreamOggVorbis>("res://assets/title/noctis-memoria-title.ogg");
        stream.Loop=true;
        music=new AudioStreamPlayer{Stream=stream,VolumeDb=Mathf.LinearToDb(.22f)};
        AddChild(music);
        if(!OS.GetCmdlineUserArgs().Any(a=>a.EndsWith("-smoke",StringComparison.Ordinal)))music.Play();
        sound=new Button{Text="Musique : oui",Position=new Vector2(25,25)};
        NativeUi.StyleButton(sound); AddChild(sound);
        sound.Pressed+=()=>{music.StreamPaused=!music.StreamPaused;sound.Text=music.StreamPaused?"Musique : non":"Musique : oui";};
        Main();
    }

    void ResetChoices()
    {
        foreach(Node n in choices.GetChildren()){choices.RemoveChild(n);n.QueueFree();}
    }

    Button Command(string text, Action action, bool enabled=true)
    {
        var button=new Button{Text=text,CustomMinimumSize=new(0,64),Disabled=!enabled};
        NativeUi.StyleButton(button);choices.AddChild(button);
        button.Pressed+=()=>{if(!busy)action();};return button;
    }

    void Main()
    {
        ResetChoices();
        Command("✦  Découvrir Le Palais",Discovery).GrabFocus();
        Command("◇  Infinity Way   ·   En construction",()=>{},false);
    }

    void Discovery()=>Discovery(NativePrologueSave.Path);
    void Discovery(string checkpointPath)
    {
        ResetChoices();
        Command(discoveryLabels[0],PlayerName).GrabFocus();
        var checkpoint = NativePrologueSave.Read(checkpointPath);
        bool legacyCamp = checkpointPath==NativePrologueSave.Path && !File.Exists(NativePrologueSave.Path) && File.Exists(NativeProfile.CampSavePath);
        bool finished=checkpoint is {Scene:"corridor",Completed:true};
        Command(discoveryLabels[1], () =>
        {
            NativeProfile.NewPrologue=false;NativeProfile.ArrivingFromClearing=false;
            NativeProfile.Resume = checkpoint;
            NativeProfile.ResumeCamp = legacyCamp;
            NativeProfile.Name = checkpoint?.Name ?? "";
            TransitionTo(NativePrologueTravel.ScenePath(checkpoint?.Scene));
        }, !finished&&(checkpoint is not null || legacyCamp));
        Command(discoveryLabels[2],Main);
        if(finished)
        {
            var notice=new Label{Text=PrologueConclusion.EndMessage,HorizontalAlignment=HorizontalAlignment.Center};
            notice.AddThemeColorOverride("font_color",NativeUi.Gold);notice.AddThemeFontSizeOverride("font_size",22);choices.AddChild(notice);
        }
    }

    void PlayerName()
    {
        ResetChoices();
        var input=new LineEdit{PlaceholderText="Prénom du Porteur",Text=NativeProfile.Name,MaxLength=30,CustomMinimumSize=new(0,58)};
        input.AddThemeStyleboxOverride("normal",NativeUi.Surface());
        input.AddThemeFontSizeOverride("font_size",24);
        choices.AddChild(input);
        void Start(){
            if(busy)return;
            NativeProfile.ResumeCamp=false;NativeProfile.ArrivingFromClearing=false;
            NativeProfile.Resume=null;
            NativeProfile.NewPrologue=true;NativeProfile.Inventory=new();
            NativeProfile.Name=input.Text.Trim();
            TransitionTo(NativeProfile.ClearingScene);
        }
        Command("Entrer   ›",Start);
        Command("Retour",Discovery);
        input.TextSubmitted+=_=>Start();
        input.GrabFocus();
    }

    void TransitionTo(string scene)
    {
        busy=true;
        var cover=new ColorRect{Color=Colors.Black,Modulate=new Color(1,1,1,0)};
        AddChild(cover);cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var t=CreateTween();t.SetParallel(true);
        t.TweenProperty(cover,"modulate:a",1,.45).SetTrans(Tween.TransitionType.Sine);
        t.TweenProperty(music,"volume_db",-48,.45);
        t.SetParallel(false).TweenCallback(Callable.From(()=>Open(scene)));
    }

    void Open(string scene)
    {
        var status=GetTree().ChangeSceneToFile(scene);
        if(status!=Error.Ok){GD.PushError($"Ouverture impossible : {scene} ({status})");GetTree().Quit(1);}
    }
}
