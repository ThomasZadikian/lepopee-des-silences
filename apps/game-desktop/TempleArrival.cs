using Godot;

// Mise en scène de l'arrivée dans le vestibule sur la vraie carte. La caméra
// explore les volumes du temple sans déplacer le Porteur ni modifier les Arts.
public partial class TempleScene
{
    const float TempleArrivalZoom=1.65f;
    const float TempleArrivalPanStart=.85f,TempleArrivalPanEnd=3.10f,TempleArrivalPullbackStart=3.60f,
        TempleArrivalPullbackEnd=5.20f,TempleArrivalEnd=5.80f,TempleArrivalReducedEnd=.70f;
    float _templeArrivalClock;
    Vector2 _templeArrivalFocus;
    ColorRect? _templeArrivalVeil;
    bool TempleArrivalActive{get;set;}
    Vector2 TempleCameraFocus=>TempleArrivalActive?_templeArrivalFocus:_player;

    void StartTempleArrival(NativePrologueSave.Snapshot? resume)
    {
        if(NativeProfile.Inventory.TemplePresented||TempleArrivalActive)return;
        // A pre-existing checkpoint deeper in the vestibule must resume
        // normally, even if it predates the new presentation flag.
        if(_arrived||_observed||_player.DistanceTo(_start)>1||
            NativeProfile.Inventory.KnowsConversation(NativeCompanionNotes.HearthSource))
        {
            NativeProfile.Inventory.MarkTemplePresented();
            SaveCheckpoint();
            return;
        }
        // Static captures and dedicated staging previews retain their own
        // camera policies; playable arrivals and all smokes exercise this one.
        if(OS.GetCmdlineUserArgs().Any(a=>a is "--temple-capture" or "--temple-hearth-capture"
            or "--temple-companions-capture" or "--temple-loot-capture" or "--temple-layer-preview" or "--temple-priestess-preview"))
            return;

        Stop();_changedAt=-1;_follow=false;
        TempleArrivalActive=true;_templeArrivalClock=0;
        _zoom=_reduced?1:TempleArrivalZoom;
        _templeArrivalFocus=_player;
        var layer=new CanvasLayer{Layer=21};AddChild(layer);
        _templeArrivalVeil=new ColorRect{Color=Colors.Black,Size=_viewportSize,MouseFilter=Control.MouseFilterEnum.Ignore};
        layer.AddChild(_templeArrivalVeil);
    }

    void TickTempleArrival(float dt)
    {
        _templeArrivalClock+=dt;
        if(!_reduced)
        {
            // Le premier plan révèle les détails de l'entrée, puis le
            // travelling remonte l'axe du passage jusqu'aux hautes voûtes.
            var pan=Mathf.SmoothStep(0,1,(_templeArrivalClock-TempleArrivalPanStart)/(TempleArrivalPanEnd-TempleArrivalPanStart));
            var pullback=Mathf.SmoothStep(0,1,(_templeArrivalClock-TempleArrivalPullbackStart)/(TempleArrivalPullbackEnd-TempleArrivalPullbackStart));
            var destination=_threshold+new Vector2(0,-_extent.Y*.08f);
            _templeArrivalFocus=_player.Lerp(destination,pan).Lerp(_player,pullback);
            _zoom=Mathf.Lerp(TempleArrivalZoom,1,pullback);
        }
        float fadeEnd=_reduced?TempleArrivalReducedEnd:.55f;
        _templeArrivalVeil!.Modulate=new Color(1,1,1,1-Mathf.SmoothStep(0,fadeEnd,_templeArrivalClock));
        if(_templeArrivalClock<(_reduced?TempleArrivalReducedEnd:TempleArrivalEnd))return;

        TempleArrivalActive=false;_zoom=1;_follow=false;_changedAt=-1;
        _templeArrivalVeil.GetParent().QueueFree();_templeArrivalVeil=null;
        NativeProfile.Inventory.MarkTemplePresented();
        SaveCheckpoint();
        NativePrologueTravel.Arrive(this,"temple",false,TempleLeg(_start+new Vector2(0,72),_player));
    }

    void VerifyTempleArrival()
    {
        Require(TempleArrivalActive&&!NativeProfile.Inventory.TemplePresented&&_panel==Target.None,
            "le vestibule est présenté avant exploration");
        var position=_player;var originalObjective=_status.Objective;
        var initialWorld=_world.Position;bool cameraTravelled=false,wholeRoom=false;
        Require(!_status.Visible&&!_menuButton.Visible&&!_notebookButton.Visible&&!_artsButton.Visible&&
            _notebookButton.Disabled&&_menuButton.Disabled&&!_campBubble.Visible&&!_doorBubble.Visible&&!_hearthBubble.Visible,
            "les commandes et bulles sont masquées pendant la présentation du vestibule");

        var held=new InputEventKey{Keycode=Key.Right,PhysicalKeycode=Key.Right,Pressed=true};
        Input.ParseInputEvent(held);Input.FlushBufferedEvents();
        try
        {
            Require(Input.IsKeyPressed(Key.Right),"la touche de marche est maintenue pendant le test");
            for(int i=0;i<150&&TempleArrivalActive;i++)
            {
                WalkTo(_exit);
                ShowPanel(Target.Pause);
                foreach(var key in new[]{Key.E,Key.C,Key.Escape,Key.F5,Key.V})
                    _UnhandledInput(new InputEventKey{Keycode=key,Pressed=true});
                _UnhandledInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=new(820,400)});
                Tick(.05f,true);
                Require(_player==position&&_panel==Target.None&&!_notebook.IsOpen&&_status.Objective==originalObjective,
                    "la présentation bloque le déplacement, les interactions et le carnet");
                if(_world.Position.DistanceTo(initialWorld)>2)cameraTravelled=true;
                if(_zoom==1)wholeRoom=true;
                if(TempleArrivalActive)
                    Require(!_status.Visible&&!_menuButton.Visible&&!_hearthBubble.Visible,
                        "le HUD ne revient pas avant la dernière image du travelling");
            }
        }
        finally{Input.ParseInputEvent(new InputEventKey{Keycode=Key.Right,PhysicalKeycode=Key.Right,Pressed=false});Input.FlushBufferedEvents();}

        Require(!TempleArrivalActive&&NativeProfile.Inventory.TemplePresented&&wholeRoom&&(_reduced||cameraTravelled)&&
            _zoom==1&&!_follow&&_status.Visible&&_menuButton.Visible&&_notebookButton.Visible&&
            _templeArrivalClock>=(_reduced?TempleArrivalReducedEnd:TempleArrivalEnd)&&
            _player==position&&_status.Objective==originalObjective,"retour à la vue entière, sans altérer la quête ou l'appui");
        var saved=NativeProfile.Inventory.Export();
        NativeProfile.Inventory=NativePrologueInventory.Restore(saved);
        StartTempleArrival(null);
        Require(!TempleArrivalActive&&NativeProfile.Inventory.TemplePresented&&
            NativePrologueInventory.Equivalent(saved,NativeProfile.Inventory.Export()),"la présentation ne se rejoue pas");
        GD.Print("TEMPLE_ARRIVAL_CAMERA_OK : travelling de l'entrée à la voûte, retour vue entière, commandes bloquées, reprise unique.");
    }
}
