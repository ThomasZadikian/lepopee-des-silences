using Godot;

// Root-owned veil survives a scene replacement, so even expensive _Ready
// work has a painted loading indication already presented on screen.
internal partial class PrologueLoadingVeil:CanvasLayer
{
    ColorRect shade=null!;
    Label title=null!,status=null!;
    float elapsed;
    bool failed;
    internal void Build(string room)
    {
        Layer=100;ProcessMode=ProcessModeEnum.Always;Name="PassageChargement";
        shade=new ColorRect{Color=new Color("171421"),MouseFilter=Control.MouseFilterEnum.Stop};
        AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        title=new Label{Text=room,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Position=new Vector2(0,402),Size=new Vector2(1672,58),MouseFilter=Control.MouseFilterEnum.Ignore};
        title.AddThemeFontOverride("font",Veilles.Title);title.AddThemeFontSizeOverride("font_size",NativeTypography.Title);
        title.Modulate=NativeUi.Gold;shade.AddChild(title);
        status=new Label{Text="Chargement…",Position=new Vector2(0,472),Size=new Vector2(1672,40),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore};
        status.AddThemeFontSizeOverride("font_size",NativeTypography.Body);status.Modulate=NativeUi.Text;shade.AddChild(status);
    }
    public override void _Process(double delta)
    {
        if(failed)return;
        elapsed+=(float)delta;
        status.Text="Chargement"+new string('.',1+(int)(elapsed*2)%3);
    }
    public override void _Input(InputEvent e)
    {
        // Mouse / keyboard events must not activate any world UI beneath us.
        GetViewport().SetInputAsHandled();
    }
    internal void Error(string message,Action retry)
    {
        failed=true;status.Text=message;
        title.Text="Le passage est interrompu";
        var action=new Button{Text="Réessayer",Position=new Vector2(716,540),Size=new Vector2(240,48)};
        shade.AddChild(action);action.Pressed+=()=>{QueueFree();retry();};
        // Let the retry button receive its GUI input.
        SetProcessInput(false);
    }
}
