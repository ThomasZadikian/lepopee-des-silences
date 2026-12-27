using Godot;

// Diagnostic only: this movie traverses the actual TempleScene, revealing
// the registered art groups and driving the same pathfinder as a player.
// Never enabled in the normal scenario and never writes a save.
public partial class TempleScene
{
    Label? _preview;
    float _previewClock;
    int _previewStage;
    void StartLayerPreview()
    {
        var canvas=new CanvasLayer{Layer=3};AddChild(canvas);
        _preview=new Label{Position=new(24,22),MouseFilter=Control.MouseFilterEnum.Ignore};
        _preview.AddThemeFontSizeOverride("font_size",25);
        _preview.AddThemeColorOverride("font_color",NativeUi.Gold);
        _preview.AddThemeColorOverride("font_shadow_color",new Color(.02f,.02f,.03f,1));
        _preview.AddThemeConstantOverride("shadow_offset_x",2);
        _preview.AddThemeConstantOverride("shadow_offset_y",2);
        canvas.AddChild(_preview);
        _gui.Hide();_heroes[0].Hide();
    }
    void TickLayerPreview(float dt)
    {
        _previewClock+=dt;
        if(_previewClock<4.8f)
        {
            Tick(dt,false);
            var count=Math.Clamp(2+(int)(_previewClock/0.30f),2,16);
            _scenery.ShowGroups(count);
            _heroes[0].Hide();
            _preview!.Text=$"ATRIUM · {count:00}/16 COUCHES   |   {TempleAtriumScenery.Groups[count-1].ToUpperInvariant()}";
            return;
        }
        if(_previewStage==0)
        {
            _previewStage=1;_scenery.ShowGroups(16);
            _preview!.Text="ATRIUM · 16 COUCHES · VUE D’ENSEMBLE";
            WalkTo(new Vector2(704,912));
        }
        if(_previewStage==1&&_path.Count==0)
        {
            _previewStage=2;ToggleFollow();
            _preview!.Text="VUE RAPPROCHÉE · OCCLUSIONS ET APPUIS";
            WalkTo(new Vector2(704,704));
        }
        if(_previewStage==2&&_path.Count==0)
        {
            _previewStage=3;WalkTo(new Vector2(960,656));
        }
        if(_previewStage==3&&_path.Count==0)
        {
            _previewStage=4;WalkTo(new Vector2(1440,672));
        }
        if(_previewStage==4&&_path.Count==0)
        {
            _previewStage=5;ToggleFollow();
            _preview!.Text="LE PASSAGE EST OUVERT";
            WalkTo(_threshold);
        }
        Tick(dt,false);
    }
}
