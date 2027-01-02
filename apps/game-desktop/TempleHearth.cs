using Godot;
using System.Text.Json;

public partial class TempleScene
{
    // Optional authored narrative gathering, not a rest node.
    const float HearthClose=.24f,HearthBlack=.10f,HearthOpen=.34f;
    Vector2 _hearthCenter,_hearthStand,_hearthReturn;
    Vector2[] _hearthMarks=[];
    Rect2 _hearthHit;
    Button _hearthBubble=null!;
    ColorRect _hearthVeil=null!;
    bool _hearthPlaced,_hearthTransition,_hearthClosing,_hearthSwapped;
    float _hearthClock,_hearthReturnZoom;
    bool _hearthReturnFollow,_hearthReturnFlip;
    int _hearthReturnRow;
    sealed record HearthLine(string Speaker,string Text);
    HearthLine[] _hearthLines=[];
    readonly Dictionary<string,Texture2D> _hearthPortraits=new(StringComparer.Ordinal);
    int _hearthLine;
    bool _hearthAccepted;
    Texture2D? HearthPortrait=>_hearthPortraits.GetValueOrDefault(_hearthLines[_hearthLine].Speaker);
    string HearthSpeaker(string key)=>key switch
    {
        "porteur"=>Leds.GameEngine.Application.Runs.CampaignHeroNames.Display("character.player.self",NativeProfile.DisplayName),
        "mane"=>"Hizumi Mastore","thomas"=>"Satyr Omoncul","mina"=>"Mina Omoncul",_=>""
    };

    void BuildHearth(JsonElement data)
    {
        var hearth=data.GetProperty("hearth");
        _hearthLines=hearth.GetProperty("dialogue").EnumerateArray()
            .Select(line=>new HearthLine(line.GetProperty("speaker").GetString()!,line.GetProperty("text").GetString()!)).ToArray();
        if(_hearthLines.Length==0||_hearthLines.Any(line=>string.IsNullOrWhiteSpace(line.Text)||
            line.Speaker!="narration"&&!HeroKeys.Contains(line.Speaker)))
            throw new InvalidDataException("Dialogue du foyer invalide.");
        foreach(var key in HeroKeys)_hearthPortraits[key]=GD.Load<Texture2D>($"res://assets/{key}-neutral.webp")
            ??throw new InvalidDataException("Portrait du foyer absent : "+key);
        _hearthCenter=Point(hearth.GetProperty("center"));
        _hearthStand=Point(hearth.GetProperty("stand"));
        _hearthMarks=hearth.GetProperty("marks").EnumerateArray().Select(Point).ToArray();
        _hearthHit=new Rect2(_hearthCenter-new Vector2(76,45),new Vector2(152,90));
        if(_hearthMarks.Length!=HeroKeys.Length||_hearthMarks[0]!=_hearthStand||
           _hearthMarks.Distinct().Count()!=HeroKeys.Length||_hearthMarks.Any(p=>!Grid.Can(p)))
            throw new InvalidDataException("Appuis du foyer invalides.");
        _hearthBubble=ObservationMarker.Create("Observer le foyer éteint · E à proximité",()=>Approach(Target.Hearth));
        _gui.AddChild(_hearthBubble);
        var layer=new CanvasLayer{Layer=20};AddChild(layer);
        _hearthVeil=new ColorRect{Color=Colors.Black,Size=_viewportSize,Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore};
        layer.AddChild(_hearthVeil);
    }

    (int Row,bool Flip) HearthFacing(Vector2 foot)
    {
        var toward=_hearthCenter-foot;
        return (Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(toward.X),toward.Y)*4/Mathf.Pi)],toward.X<0);
    }

    void BeginHearth()
    {
        if(_panel!=Target.None||_hearthTransition||_hearthPlaced||_notebook.IsOpen)return;
        Stop();
        _hearthReturn=_player;_hearthReturnRow=_row;_hearthReturnFlip=_flip;
        _hearthReturnZoom=_zoom;_hearthReturnFollow=_follow;
        _panel=Target.Hearth;_hearthLine=0;_hearthAccepted=false;
        StartHearthFade(false);
    }

    void StartHearthFade(bool closing)
    {
        Stop();_dialog.Hide();
        _hearthClosing=closing;_hearthSwapped=false;_hearthClock=0;_hearthTransition=true;
        _hearthVeil.Modulate=new Color(1,1,1,0);_hearthVeil.Show();
        ApplyLayout(0);
    }

    void TickHearthFade(float dt)
    {
        _hearthClock+=dt;
        if(_hearthClock>=HearthClose&&!_hearthSwapped)
        {
            _hearthSwapped=true;_hearthPlaced=!_hearthClosing;
            if(_hearthPlaced)
            {
                _player=_hearthMarks[0];(_row,_flip)=HearthFacing(_player);
                _zoom=_reduced?1:1.60f;
            }
            else
            {
                _player=_hearthReturn;_row=_hearthReturnRow;_flip=_hearthReturnFlip;
                _zoom=_hearthReturnZoom;_follow=_hearthReturnFollow;
            }
            _changedAt=-1;
            for(int i=0;i<_trail.Count;i++)_trail[i]=_player;
        }
        var opacity=_hearthClock<HearthClose
            ?Mathf.SmoothStep(0,1,_hearthClock/HearthClose)
            :1-Mathf.SmoothStep(0,1,(_hearthClock-HearthClose-HearthBlack)/HearthOpen);
        _hearthVeil.Modulate=new Color(1,1,1,Mathf.Clamp(opacity,0,1));
        if(_hearthClock<HearthClose+HearthBlack+HearthOpen)return;
        _hearthTransition=false;_hearthVeil.Hide();
        if(_hearthClosing)
        {
            _panel=Target.None;_dialog.Hide();
            if(_hearthAccepted)
            {
                var bag=NativeProfile.Inventory;
                // The old companion-note receipt remains authoritative:
                // previously completed conversations do not pay retroactively.
                if(bag.RecordCompanionConversation(NativeCompanionNotes.HearthSource)&&
                   bag.RecordObservation(NativePrologueInventory.HearthObservationId,"Autour du foyer"))
                    bag.AnchorDiscovery(NativePrologueInventory.HearthObservationId,_hearthCenter);
                SaveCheckpoint();
                if(NativeProfile.Inventory.CompanionsTutorialPending)QueueDiscoveryLesson(Target.CompanionsLesson);
            }
        }
        else ShowPanel(Target.Hearth);
    }

    void PresentHearthLine()
    {
        var line=_hearthLines[_hearthLine];
        _panel=Target.Hearth;_dialog.Show();_letterTime=0;
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        _dialogSpeaker=HearthSpeaker(line.Speaker);_sentence=line.Text;
        _dialogPages=NativeUi.Paginate(_sentence).ToArray();_dialogPage=0;
        foreach(var b in _choices){_dialog.Choices.RemoveChild(b);b.QueueFree();}
        _choices.Clear();_dialog.Choices.Hide();
        AddAnswer(_hearthLine==_hearthLines.Length-1?"Reprendre l’exploration":"Continuer",NextHearthLine);
        RefreshConversation();
    }

    void NextHearthLine()
    {
        if(_panel!=Target.Hearth||_hearthTransition)return;
        if(_hearthLine+1<_hearthLines.Length){_hearthLine++;PresentHearthLine();return;}
        _hearthAccepted=true;StartHearthFade(true);
    }

    void AdvanceAllHearthLines()
    {
        for(int i=0;i<200&&_panel==Target.Hearth&&!_hearthTransition;i++)
        {
            while(RevealOrPage()){}
            _choices.Single().EmitSignal(Button.SignalName.Pressed);
        }
    }

    void VerifyHearth()
    {
        var ashes=_scenery.Pieces.Single(p=>p.Id=="foyer-cendres");
        Require(ashes.Sprite.ZIndex==-1999&&!Grid.Can(_hearthCenter)&&Grid.Can(_hearthStand)&&
            _scenery.Pieces.Count(p=>p.Id.StartsWith("foyer-pierre-"))==8,"foyer froid ancré, bordé de pierres et contournable");
        var beforeApproach=NativeProfile.Inventory.Export();var objective=_status.Objective;
        _notebook.VerifyCompanionNotes(false);
        Require(_hearthBubble is ObservationButton&&_hearthBubble.Visible&&Grid.Path(_start,_hearthStand).Length>0,
            "loupe du foyer visible à distance, point facultatif accessible");
        WalkTo(_hearthStand);
        for(int i=0;i<480&&_path.Count>0;i++)Tick(.05f,false);
        Require(_hearthBubble.Visible&&_panel==Target.None,"bulle de proximité sans déclenchement imposé");
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        for(int i=0;i<30&&!_hearthTransition;i++)Tick(.05f,false);
        Require(_hearthTransition&&!_hearthPlaced&&!_hearthBubble.Visible,"approche réelle puis fondu avant placement");
        var before=NativeProfile.Inventory.Export();var original=_player;
        Require(CampDomainProof.EquivalentAfterWalking(beforeApproach,before),"approche : seule la récupération de marche est autorisée");
        WalkTo(_exit);
        _UnhandledInput(new InputEventKey{Keycode=Key.C,Pressed=true});
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        Tick(.10f,false);
        Require(!_hearthPlaced&&!_notebook.IsOpen&&_player==original&&!_dialog.Visible,"commandes verrouillées durant le fondu");
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        Require(_hearthPlaced&&_panel==Target.Hearth&&_dialog.Visible&&_heroes.All(h=>h.Visible),"quatre compagnons autour du foyer et dialogue commun");
        for(int i=0;i<_heroes.Count;i++)
        {
            var h=_heroes[i];var foot=_hearthMarks[i];var (row,flip)=HearthFacing(foot);
            Require(h.ZIndex==TempleAtriumScenery.Depth(foot.Y)+1&&
                ((AtlasTexture)h.Texture).Region.Position.Y==row*ExplorationCharsets.Cell&&h.FlipH==flip,
                "regard vers le foyer et profondeur pour "+HeroKeys[i]);
        }
        var position=_player;WalkTo(_exit);_UnhandledInput(new InputEventKey{Keycode=Key.C,Pressed=true});Tick(.05f,false);
        Require(_player==position&&!_notebook.IsOpen&&!_status.Visible,"exploration suspendue pendant l’échange");
        Require(_hearthLines.Length==15&&_hearthLines.Any(l=>l.Text.Contains("quinzième"))&&
            _hearthLines.Any(l=>l.Text.Contains("trois cent cinquante ans avant"))&&
            _hearthLines.Any(l=>l.Speaker=="narration"&&l.Text.Contains("rire")),"texte validé du foyer");
        ClosePanel();
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        Require(NativePrologueInventory.Equivalent(before,NativeProfile.Inventory.Export())&&!DiscoveryLessonPending,
            "annuler ne consigne pas de confidences non terminées");
        _notebook.VerifyCompanionNotes(false);
        Approach(Target.Hearth);
        for(int i=0;i<30&&!_hearthTransition;i++)Tick(.05f,false);
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        before=NativeProfile.Inventory.Export();
        while(_hearthLine<_hearthLines.Length-1)
        {
            while(RevealOrPage()){}
            _choices.Single().EmitSignal(Button.SignalName.Pressed);
            Require(!NativeProfile.Inventory.KnowsConversation(NativeCompanionNotes.HearthSource),"pas de note avant la dernière réplique");
        }
        AdvanceAllHearthLines();
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        var expected=NativePrologueInventory.Restore(before);
        expected.RecordCompanionConversation(NativeCompanionNotes.HearthSource);
        expected.RecordObservation(NativePrologueInventory.HearthObservationId,"Autour du foyer");
        Require(!_hearthPlaced&&!_hearthTransition&&_panel==Target.None&&_player==original&&_heroes.Skip(1).All(h=>!h.Visible)&&
            _zoom==1&&_status.Objective==objective&&DiscoveryLessonPending&&NativeProfile.Inventory.CompanionsTutorialPending&&
            NativePrologueInventory.Equivalent(expected.Export(),NativeProfile.Inventory.Export())&&
            NativeProfile.Inventory.LatestDiscovery is {Id:NativePrologueInventory.HearthObservationId,Percent:.5m,Gains.Count:4},
            "retour exact au Porteur seul, XP de découverte 0,5 % par héros, sans repos ni quête");
        for(int i=0;i<18;i++)Tick(.05f,false);
        Require(_panel==Target.None&&!_notebook.IsOpen&&_notebookButton.Disabled,"respiration avant le tutoriel");
        for(int i=0;i<3;i++)Tick(.05f,false);
        Require(_panel==Target.CompanionsLesson&&!_dialogSpeaker.Contains("Mina"),"tutoriel après retour à la carte");
        while(RevealOrPage()){}
        _choices.Single().EmitSignal(Button.SignalName.Pressed);
        Require(_notebook.CompanionsOpen&&NativeProfile.Inventory.CompanionsTutorialSeen,"ouvrir exactement le chapitre Compagnons");
        _notebook.VerifyCompanionNotes(true);
        var saved=NativeProfile.Inventory.Export();
        NativeProfile.Inventory=NativePrologueInventory.Restore(saved);_notebook.VerifyCompanionNotes(true);
        Require(!NativeProfile.Inventory.CompanionsTutorialPending&&NativePrologueInventory.Equivalent(saved,NativeProfile.Inventory.Export()),
            "notes et tutoriel persistent sans duplication");
        Approach(Target.Hearth);
        for(int i=0;i<30&&!_hearthTransition;i++)Tick(.05f,false);
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        var beforeReplay=NativeProfile.Inventory.Export();
        Require(CampDomainProof.EquivalentAfterWalking(saved,beforeReplay),"réapproche du foyer : récupération de marche uniquement");
        AdvanceAllHearthLines();
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        Require(_panel==Target.None&&!DiscoveryLessonPending&&NativePrologueInventory.Equivalent(beforeReplay,NativeProfile.Inventory.Export()),
            "relecture volontaire sans nouveau tutoriel ou doublon");
        GD.Print("COMPANION_NOTES_OK : conversation complète, tutoriel unique, notes sans divulgation et persistance.");
        GD.Print("HEARTH_OBSERVATION_OK : loupe, annulation, 0,5 % par héros, reprise sans doublon.");
        var interior=_start+new Vector2(0,-96);
        Require(Grid.Can(interior),"l’intérieur devant le seuil est praticable");
        WalkTo(interior);
        for(int i=0;i<480&&_path.Count>0;i++)Tick(.05f,false);
        Require(_player==interior&&!_arrived&&_panel==Target.None,"quitter librement le foyer sans emprunter le seuil");
        GD.Print("TEMPLE_HEARTH_OK : foyer froid, collision, approche, fondu, quatre regards, verrouillage et retour libre.");
    }

    // Capture of the actual staged interaction, not a separate illustration.
    async void ExportHearthCapture(string path)
    {
        Approach(Target.Hearth);
        for(int i=0;i<480&&!_hearthTransition;i++)Tick(.05f,false);
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        while(RevealOrPage()){}
        _choices.Single().EmitSignal(Button.SignalName.Pressed);
        while(RevealOrPage()){}
        ApplyLayout(0);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print("hearth capture: "+status);GetTree().Quit(status==Error.Ok?0:1);
    }

    async void ExportCompanionsCapture(string path)
    {
        Approach(Target.Hearth);
        for(int i=0;i<480&&!_hearthTransition;i++)Tick(.05f,false);
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        AdvanceAllHearthLines();
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        for(int i=0;i<30&&DiscoveryLessonPending;i++)Tick(.05f,false);
        while(RevealOrPage()){}
        _choices.Single().EmitSignal(Button.SignalName.Pressed);
        Require(_notebook.CompanionsOpen,"capture du chapitre par le tutoriel réel");
        await ToSignal(GetTree().CreateTimer(.6),SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print("companions capture: "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
