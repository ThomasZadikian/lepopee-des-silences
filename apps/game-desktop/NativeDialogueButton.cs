using Godot;

// Genuine keyboard/mouse Button, with the same painted ink and gilt border
// as the dialogue it belongs to. No rectangular StyleBoxFlat fallback.
internal sealed partial class NativeDialogueButton : Button
{
    internal NativeDialogueButton()
    {
        ClipText=true;FocusMode=FocusModeEnum.All;MouseDefaultCursorShape=CursorShape.PointingHand;
        foreach(var state in new[]{"normal","hover","pressed","disabled","focus"})
            AddThemeStyleboxOverride(state,new StyleBoxEmpty());
        foreach(var color in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_disabled_color","font_hover_pressed_color"})
            AddThemeColorOverride(color,Colors.Transparent);
        AddThemeFontSizeOverride("font_size",17);
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;FocusEntered+=QueueRedraw;FocusExited+=QueueRedraw;
        ButtonDown+=QueueRedraw;ButtonUp+=QueueRedraw;
    }
    public override void _Draw()
    {
        bool focused=!Disabled&&(IsHovered()||HasFocus()||ButtonPressed);
        Veilles.Panel(this,new Rect2(Vector2.Zero,Size),new Color(focused?"42314b":"171527"),
            new Color(NativeUi.Gold,Disabled?.38f:focused?1:.76f));
        DrawString(ThemeDB.FallbackFont,new Vector2(0,Size.Y*.5f+6),Text,HorizontalAlignment.Center,
            Size.X,17,new Color(NativeUi.Text,Disabled?.48f:1));
    }
}
