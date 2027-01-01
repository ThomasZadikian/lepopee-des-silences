using Godot;

public partial class TempleAnnex
{
    bool IsPrayerRoom=>RoomId=="quartiers";
    enum PrayerMode { None, Observation, Prompt, Reading }
    PrayerMode prayerMode;
    bool PrayerDialogueOpen=>prayerMode!=PrayerMode.None;
    NativeConversationOverlay? prayerDialog;
    Button? prayerArtMarker,prayerObservationMarker;
    Vector2 prayerFoot,prayerStand;
    bool prayerPending,prayerDirect;
    readonly DialogueCursor<(string Key,string Name,string Text)> prayerSpeech=new(l=>l.Text,NativeUi.Paginate);
    readonly List<Sprite2D> prayerCompanions=[];

    void BuildPrayerUi()
    {
        if(!IsPrayerRoom)return;
        // The inscription is on the central plinth; its reachable stand is on
        // the floor, just in front of the stone footprint.
        prayerFoot=extent*new Vector2(.5f,.565f);
        prayerStand=Grid.Recover(extent*new Vector2(.5f,.635f),link.Entry);
        if(Grid.Path(link.Entry,prayerStand).Length==0||!arts.Contains(prayerStand,prayerFoot))
            throw new InvalidDataException("Inscription de la salle de prière inaccessible.");
        void ApproachPrayer()
        {
            if(!CanExplore)return;
            if(PrayerNear||PrayerArtReady)OpenPrayer();
            else{Go(prayerStand);prayerPending=path.Count>0;}
        }
        prayerArtMarker=ArtInteractionMarker.Create("thomas",ApproachPrayer);
        prayerObservationMarker=ObservationMarker.Create("Observer la statue et son inscription",ApproachPrayer);
        hud.AddChild(prayerArtMarker);
        hud.AddChild(prayerObservationMarker);
        prayerDialog=new NativeConversationOverlay(GetViewportRect().Size,readingMode:true);hud.AddChild(prayerDialog);prayerDialog.Hide();
        prayerDialog.GuiInput+=e=>
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}&&prayerMode is PrayerMode.Observation or PrayerMode.Reading)
            {AdvancePrayer();prayerDialog.AcceptEvent();}
        };
    }

    void LayoutPrayerMarker()
    {
        if(prayerArtMarker==null||prayerObservationMarker==null)return;
        var bag=NativeProfile.Inventory;
        var viewport=GetViewportRect().Size;
        // A visible loupe at the foot of the statue remains readable even before
        // the Arts lesson. Keep the existing Art explanation alongside it.
        ObservationMarker.Place(prayerObservationMarker,world.Transform,prayerStand,viewport,CanExplore,
            bag.SilentPrayerRead,offset:0);
        ArtInteractionMarker.Place(prayerArtMarker,"thomas",world.Transform,prayerFoot,viewport,
            CanExplore&&!bag.SilentPrayerRead,bag.ArtsIntroduced,offset:44);
    }
    bool PrayerNear=>InteractionApproach.Reaches(foot,prayerFoot,p=>Grid.Can(p)||scenery.CanContactSurface(prayerFoot,p));
    bool PrayerArtReady=>IsPrayerRoom&&arts.ContextOwner=="thomas"&&arts.Contains(foot,prayerFoot);
    IEnumerable<Vector2> PrayerArtTargets()=>IsPrayerRoom&&!NativeProfile.Inventory.SilentPrayerRead&&arts.ContextOwner=="thomas"?[prayerFoot]:[];
    bool PrayerInput(InputEvent e)
    {
        if(!IsPrayerRoom)return false;
        if(PrayerDialogueOpen)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k)
            {
                if(k.IsActionPressed(GameControls.Cancel)){ClosePrayer();return true;}
                if(GameControls.Advance(k)&&prayerMode is PrayerMode.Observation or PrayerMode.Reading){AdvancePrayer();return true;}
            }
            return true;
        }
        if(!CanExplore)return false;
        bool Near()=>PrayerNear||PrayerArtReady;
        if(e is InputEventKey{Pressed:true,Echo:false} key&&GameControls.Interact(key)&&Near())
        {OpenPrayer();return true;}
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            var statue=new Rect2(extent*new Vector2(.408f,.15f),extent*new Vector2(.184f,.445f));
            if(statue.HasPoint(at))
            {
                if(Near())OpenPrayer();
                else{Go(prayerStand);prayerPending=path.Count>0;}
                return true;
            }
            prayerPending=false;
        }
        return false;
    }

    void TickPrayer()
    {
        if(prayerPending&&path.Count==0&&PrayerNear)
        {prayerPending=false;OpenPrayer();}
    }

    void OpenPrayer()
    {
        if(!IsPrayerRoom||!CanExplore)return;
        path.Clear();prayerPending=false;prayerDirect=PrayerArtReady;
        arts.CancelContext();if(veil.Active)veil.Toggle();
        // Reopening a translated inscription is a free re-read.
        if(NativeProfile.Inventory.SilentPrayerRead){ReadPrayer(false);return;}
        StagePrayerCompanions();
        prayerMode=PrayerMode.Observation;
        prayerSpeech.Start([("mane","Hizumi",SilentPrayerTexts.Observe)]);
        ShowPrayerPage();
    }

    void StagePrayerCompanions()
    {
        if(prayerCompanions.Count>0)return;
        var positions=new[]{prayerStand+new Vector2(-85,-20),prayerStand+new Vector2(85,10),prayerStand+new Vector2(150,45)};
        var keys=new[]{"mane","thomas","mina"};
        var occupied=new List<Vector2>{foot};
        for(int i=0;i<keys.Length;i++)
        {
            var at=Grid.Recover(positions[i],link.Entry);
            if(occupied.Any(p=>p.DistanceTo(at)<50))
                at=Grid.Recover(prayerStand+new Vector2(i==0?-140:85,i*70+40),link.Entry);
            if(occupied.Any(p=>p.DistanceTo(at)<50))continue;
            occupied.Add(at);
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(keys[i])),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);world.AddChild(sprite);
            ExplorationCharsets.Place(sprite,at,TempleScene.HeroCellSize,3,0,false);
            sprite.ZIndex=TempleAtriumScenery.Depth(at.Y)+1;light.Apply(sprite,at/extent,.42f);
            prayerCompanions.Add(sprite);
        }
    }

    void ClearPrayerChoices()
    {
        foreach(var c in prayerDialog!.Choices.GetChildren()){prayerDialog.Choices.RemoveChild(c);c.QueueFree();}
        prayerDialog.Choices.Hide();
    }

    void ShowPrayerPage()
    {
        ClearPrayerChoices();
        var line=prayerSpeech.Current;
        prayerDialog!.Present(line.Name,prayerSpeech.Page,"Entrée / clic : continuer",
            line.Key==""?null:GD.Load<Texture2D>($"res://assets/{line.Key}-neutral.webp"),false);
        prayerDialog.Show();
    }

    void AdvancePrayer()
    {
        if(prayerMode is not (PrayerMode.Observation or PrayerMode.Reading))return;
        var move=prayerSpeech.Advance();
        if(move is DialogueCursor<(string,string,string)>.Move.Page or DialogueCursor<(string,string,string)>.Move.Line){ShowPrayerPage();return;}
        if(move!=DialogueCursor<(string,string,string)>.Move.Completed)return;
        if(prayerMode==PrayerMode.Reading){ClosePrayer();return;}
        if(prayerDirect&&TryTranslatePrayer())return;
        ShowPrayerPrompt();
    }

    void ShowPrayerPrompt()
    {
        var bag=NativeProfile.Inventory;
        prayerMode=PrayerMode.Prompt;ClearPrayerChoices();
        prayerDialog!.AddChoice("Repartir",ClosePrayer);
        if(!bag.ArtsIntroduced)
        {
            prayerDialog.Present("Inscription ancienne",SilentPrayerTexts.Locked,"",null,true);
            return;
        }
        var analyse=prayerDialog.AddChoice("Analyse · 10 PM",()=>TryTranslatePrayer());
        analyse.Disabled=bag.ManaFor("thomas")<10||bag.VitalityFor("thomas")<=0;
        prayerDialog.Present("Inscription ancienne",
            "Une inscription est gravée sur le socle de la statue. Souhaitez-vous utiliser l’Analyse de Satyr ?","",null,true);
    }

    bool TryTranslatePrayer()
    {
        if(!NativeProfile.Inventory.TranslateSilentPrayer())return false;
        NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.SilentPrayerId,prayerFoot);
        ExplorationSoundscape.Cue(this,"rune",prayerFoot,-15);
        Save();ReadPrayer(true);return true;
    }

    void ReadPrayer(bool reactions)
    {
        var lines=new List<(string Key,string Name,string Text)>{("",SilentPrayerTexts.Title,SilentPrayerTexts.Inscription)};
        if(reactions)lines.AddRange(SilentPrayerTexts.Reactions);
        prayerMode=PrayerMode.Reading;prayerSpeech.Start(lines.ToArray());ShowPrayerPage();
    }

    void ClosePrayer()
    {
        prayerMode=PrayerMode.None;prayerSpeech.Clear();prayerPending=false;prayerDirect=false;
        foreach(var sprite in prayerCompanions){sprite.Hide();sprite.QueueFree();}
        prayerCompanions.Clear();
        if(prayerDialog!=null){ClearPrayerChoices();prayerDialog.Hide();}
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();Layout(0,0);
    }

    internal async Task VerifyPrayerDiscovery()
    {
        if(!IsPrayerRoom)throw new InvalidOperationException("Mauvaise salle.");
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        var priorBag=NativeProfile.Inventory;var priorFoot=foot;
        var args=OS.GetCmdlineUserArgs();int capture=Array.IndexOf(args,"--prayer-capture");
        string? directory=capture<0?null:args.ElementAtOrDefault(capture+1);
        async Task Capture(string name)
        {
            if(directory==null)return;
            System.IO.Directory.CreateDirectory(directory);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(directory,name+".png"));
        }
        void Press(string title)
        {
            var button=prayerDialog!.Choices.GetChildren().OfType<Button>().Single(b=>b.Text==title);
            Check(!button.Disabled,"Choix désactivé : "+title);button.EmitSignal(Button.SignalName.Pressed);
        }
        void Approach()
        {
            foot=prayerStand;Layout(0,0);
            Check(PrayerInput(new InputEventKey{Pressed=true,Keycode=Key.E}),"Interaction E indisponible.");
        }
        try
        {
            NativeProfile.Inventory=new NativePrologueInventory();
            var bag=NativeProfile.Inventory;int mana=bag.ManaFor("thomas");
            var legacy=Checkpoint() with{TempleLayout=9,X=1200,Y=1192};
            Check(NativePrologueSave.Valid(legacy)&&Grid.Can(link.RestoreFoot(legacy))
                &&link.RestoreFoot(legacy).DistanceTo(link.Entry)<8,"Ancienne géométrie de sauvegarde.");
            foot=extent*new Vector2(.31f,.765f);Layout(0,0);await Capture("salle-priere-echelle");
            foot=link.Entry;Layout(0,0);
            Check(prayerArtMarker is {Visible:true}&&prayerArtMarker.Text.Contains("À déchiffrer")&&prayerObservationMarker is {Visible:true}, "Loupe au pied de la statue et indice avant les Arts.");
            var click=world.GetGlobalTransformWithCanvas()*prayerFoot;
            Check(PrayerInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=click}),
                "Clic sur le socle indisponible.");
            for(int i=0;i<2000&&!PrayerDialogueOpen&&path.Count>0;i++)Tick(.05f,false);
            Check(prayerMode==PrayerMode.Observation,"Le clic distant doit approcher et examiner la statue.");
            while(prayerMode==PrayerMode.Observation)AdvancePrayer();
            Check(prayerMode==PrayerMode.Prompt&&prayerDialog!.Choices.GetChildren().OfType<Button>().All(b=>b.Text!="Analyse · 10 PM")
                &&!bag.SilentPrayerRead&&bag.ManaFor("thomas")==mana,"Indice avant les Arts, sans gain.");
            await Capture("inscription-avant-analyse");Press("Repartir");
            Check(CanExplore,"Retour exploration avant Arts.");
            bag.IntroduceArtsFromStory();Layout(0,0);
            Check(prayerArtMarker is {Visible:true}&&prayerArtMarker.Text.Contains("Érudition"),"Art de lecture identifiable après acquisition.");
            Approach();
            while(prayerMode==PrayerMode.Observation)AdvancePrayer();
            Check(prayerMode==PrayerMode.Prompt,"Proposition d'Analyse.");
            Press("Analyse · 10 PM");
            Check(prayerMode==PrayerMode.Reading&&bag.SilentPrayerRead&&bag.ManaFor("thomas")==mana-10,"Texte déchiffré.");
            await Capture("inscription-dechiffree");
            while(prayerMode==PrayerMode.Reading)AdvancePrayer();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(CanExplore&&bag.Experience.Read("porteur").Total==10&&bag.Experience.Read("mane").Total==10&&prayerObservationMarker is {Visible:true}&&prayerArtMarker is {Visible:false},"Gain unique de groupe et loupe de relecture.");
            var saved=bag.Export();NativeProfile.Inventory=NativePrologueInventory.Restore(saved);bag=NativeProfile.Inventory;
            Approach();
            Check(prayerMode==PrayerMode.Reading,"Relecture libre.");
            while(prayerMode==PrayerMode.Reading)AdvancePrayer();
            Check(NativePrologueInventory.Equivalent(saved,bag.Export()),"Dépense ou récompense dupliquée.");
            notebook.VerifySilentPrayerJournal();
            // The same contextual palette is available on return to the statue.
            NativeProfile.Inventory=new NativePrologueInventory();bag=NativeProfile.Inventory;bag.IntroduceArtsFromStory();
            foot=prayerStand;Layout(0,0);arts.VerifyKeyboardPalette("thomas");Layout(0,0);
            Check(PrayerArtReady,"Cible dans la portée d'Analyse.");
            Approach();while(prayerMode==PrayerMode.Observation)AdvancePrayer();
            Check(prayerMode==PrayerMode.Reading&&bag.SilentPrayerRead,"Analyse par palette rapide.");
            while(prayerMode==PrayerMode.Reading)AdvancePrayer();
            GD.Print("SILENT_PRAYER_NATIVE_OK : indice avant Arts, Analyse 10 PM, palette, 1 % unique et carnet.");
        }
        finally
        {
            if(PrayerDialogueOpen)ClosePrayer();
            NativeProfile.Inventory=priorBag;foot=priorFoot;Layout(0,0);
        }
    }
}
