using Godot;

// Genuine keyboard/mouse Button, with the same painted ink and gilt border
// as the dialogue it belongs to. No rectangular StyleBoxFlat fallback.
internal sealed partial class NativeDialogueButton : Button
{
    internal int CaptionFontSize {get;set;}=NativeTypography.Body;
    internal NativeDialogueButton()
    {
        ClipText=true;FocusMode=FocusModeEnum.All;MouseDefaultCursorShape=CursorShape.PointingHand;
        foreach(var state in new[]{"normal","hover","pressed","disabled","focus"})
            AddThemeStyleboxOverride(state,new StyleBoxEmpty());
        foreach(var color in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_disabled_color","font_hover_pressed_color"})
            AddThemeColorOverride(color,Colors.Transparent);
        AddThemeFontSizeOverride("font_size",NativeTypography.Body);
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;FocusEntered+=QueueRedraw;FocusExited+=QueueRedraw;
        ButtonDown+=QueueRedraw;ButtonUp+=QueueRedraw;
    }
    public override void _Draw()
    {
        bool focused=!Disabled&&(IsHovered()||HasFocus()||ButtonPressed);
        var bounds=new Rect2(Vector2.Zero,Size);
        DrawRect(bounds,new Color(new Color(focused?"4e3b2b":"111525"),PlayerPreferences.Current.Contrast?1:.80f));
        DrawRect(bounds,new Color(NativeUi.Gold,Disabled?.30f:focused?.92f:.50f),false,1,true);
        DrawString(ThemeDB.FallbackFont,new Vector2(0,Size.Y*.5f+CaptionFontSize*.34f),Text,HorizontalAlignment.Center,
            Size.X,CaptionFontSize,new Color(NativeUi.Text,Disabled?.48f:1));
    }
}
