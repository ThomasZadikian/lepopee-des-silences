using Godot;
using System.Text.Json;

public partial class TempleScene
{
    // One optional narrative gathering, not a rest node. The speaking lines
    // are intentionally not invented until the author supplies the scene.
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

    void BuildHearth(JsonElement data)
    {
        var hearth=data.GetProperty("hearth");
        _hearthCenter=Point(hearth.GetProperty("center"));
        _hearthStand=Point(hearth.GetProperty("stand"));
        _hearthMarks=hearth.GetProperty("marks").EnumerateArray().Select(Point).ToArray();
        _hearthHit=new Rect2(_hearthCenter-new Vector2(76,45),new Vector2(152,90));
        if(_hearthMarks.Length!=HeroKeys.Length||_hearthMarks[0]!=_hearthStand||
           _hearthMarks.Distinct().Count()!=HeroKeys.Length||_hearthMarks.Any(p=>!Grid.Can(p)))
            throw new InvalidDataException("Appuis du foyer invalides.");
        _hearthBubble=ButtonAt(_gui,"E · Foyer éteint",Vector2.Zero,new(192,42),()=>Approach(Target.Hearth));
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
        _panel=Target.Hearth;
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
        if(_hearthClosing){_panel=Target.None;_dialog.Hide();}
        else ShowPanel(Target.Hearth);
    }

    void VerifyHearth()
    {
        var ashes=_scenery.Pieces.Single(p=>p.Id=="foyer-cendres");
        Require(ashes.Sprite.ZIndex==-1999&&!Grid.Can(_hearthCenter)&&Grid.Can(_hearthStand)&&
            _scenery.Pieces.Count(p=>p.Id.StartsWith("foyer-pierre-"))==8,"foyer froid ancré, bordé de pierres et contournable");
        var before=NativeProfile.Inventory.Export();var objective=_status.Objective;
        Require(!_hearthBubble.Visible&&Grid.Path(_start,_hearthStand).Length>0,"foyer facultatif, visible dans le décor sans raccourci global");
        WalkTo(_hearthStand);
        for(int i=0;i<480&&_path.Count>0;i++)Tick(.05f,false);
        Require(_hearthBubble.Visible&&_panel==Target.None,"bulle de proximité sans déclenchement imposé");
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        for(int i=0;i<30&&!_hearthTransition;i++)Tick(.05f,false);
        Require(_hearthTransition&&!_hearthPlaced&&!_hearthBubble.Visible,"approche réelle puis fondu avant placement");
        var original=_player;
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
        while(RevealOrPage()){}
        _choices.Single(b=>b.Text=="Reprendre l’exploration").EmitSignal(Button.SignalName.Pressed);
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        Require(!_hearthPlaced&&!_hearthTransition&&_panel==Target.None&&_player==original&&_heroes.Skip(1).All(h=>!h.Visible)&&
            _zoom==1&&_status.Objective==objective&&NativePrologueInventory.Equivalent(before,NativeProfile.Inventory.Export()),
            "retour exact au Porteur seul, sans repos, gain, verrou ou progression");
        WalkTo(_start);
        for(int i=0;i<480&&_path.Count>0;i++)Tick(.05f,false);
        Require(_player==_start&&_panel==Target.None,"quitter librement le foyer");
        GD.Print("TEMPLE_HEARTH_OK : foyer froid, collision, approche, fondu, quatre regards, verrouillage et retour libre.");
    }

    // Capture of the actual staged interaction, not a separate illustration.
    async void ExportHearthCapture(string path)
    {
        Approach(Target.Hearth);
        for(int i=0;i<480&&!_hearthTransition;i++)Tick(.05f,false);
        for(int i=0;i<30&&_hearthTransition;i++)Tick(.05f,false);
        while(RevealOrPage()){}
        ApplyLayout(0);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print("hearth capture: "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
