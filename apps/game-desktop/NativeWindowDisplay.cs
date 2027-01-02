using Godot;

// The OS owns the work area (including its taskbar and title bar).
// The logical canvas remains the same in every window mode; Godot keeps
// its aspect ratio instead of clipping the HUD at a physical pixel target.
public partial class NativeWindowDisplay : Node
{
    bool wasDown;
    internal static DisplayServer.WindowMode Mode(bool fullscreen)=>fullscreen?
        DisplayServer.WindowMode.Fullscreen:DisplayServer.WindowMode.Maximized;

    internal static void Apply(bool fullscreen)
    {
        if(DisplayServer.GetName()=="headless")return;
        var mode=Mode(fullscreen);
        if(DisplayServer.WindowGetMode()!=mode)DisplayServer.WindowSetMode(mode);
    }

    public override void _Ready()
    {
        ProcessMode=ProcessModeEnum.Always;
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        // Explicit native capture / developer launch arguments take priority
        // over device preferences; the game itself always uses the safe default.
        var args=OS.GetCmdlineArgs();
        if(!args.Any(a=>a is "--windowed" or "--fullscreen" or "--maximized" or "--resolution"))
            Apply(PlayerPreferences.Current.Fullscreen);
    }

    // Poll the non-rebindable physical key once per edge, independently of
    // modal input capture and paused scenes. Never repeat while held.
    public override void _Process(double delta)
    {
        bool down=Input.IsPhysicalKeyPressed(Key.F11);
        if(down&&!wasDown&&GetWindow().HasFocus())
        {
            bool fullscreen=DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
            var next=PlayerPreferences.Current with{Fullscreen=!fullscreen};
            if(next.Save())Apply(next.Fullscreen);
            else GD.PushWarning("Impossible d’enregistrer le mode d’affichage.");
        }
        wasDown=down;
    }

    internal static void Verify()
    {
        if(ProjectSettings.GetSetting("display/window/size/mode").AsInt32()!=(int)DisplayServer.WindowMode.Maximized||
            ProjectSettings.GetSetting("display/window/stretch/aspect").AsString()!="keep"||
            ProjectSettings.GetSetting("display/window/size/window_width_override").AsInt32()>1600||
            ProjectSettings.GetSetting("display/window/size/window_height_override").AsInt32()>900||
            Mode(false)!=DisplayServer.WindowMode.Maximized||Mode(true)!=DisplayServer.WindowMode.Fullscreen)
            throw new InvalidOperationException("La fenêtre par défaut doit respecter la zone de travail et conserver le ratio Horizon.");
        GD.Print("HORIZON_DISPLAY_MODE_OK");
    }
}
