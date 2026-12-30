using Godot;
using System.Globalization;

// Discreet, reusable discovery affordance. It is an actual clickable button,
// separate from the legend, XP ledger and narrative text.
internal static class ObservationMarker
{
    internal static string FormatPercent(decimal percent)=>percent.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"));
    internal static Button Create(string caption,Action action)
    {
        var button=new ObservationButton{Name="LoupeObservation",TooltipText=caption,
            Size=new(40,40),CustomMinimumSize=new(40,40)};
        button.Pressed+=action;
        return button;
    }
}
internal sealed partial class ObservationButton:Button
{
    internal ObservationButton()
    {
        FocusMode=FocusModeEnum.All;MouseDefaultCursorShape=CursorShape.PointingHand;
        foreach(var state in new[]{"normal","hover","pressed","disabled","focus"})
            AddThemeStyleboxOverride(state,new StyleBoxEmpty());
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;FocusEntered+=QueueRedraw;FocusExited+=QueueRedraw;
    }
    public override void _Draw()
    {
        var c=Size*.5f-new Vector2(3,3);
        var gold=new Color("e6c58e");
        DrawCircle(Size*.5f,18,new Color("192333e8"));
        if(IsHovered()||HasFocus())DrawArc(Size*.5f,18,0,Mathf.Tau,40,gold,1,true);
        DrawArc(c,9,0,Mathf.Tau,32,gold,2,true);
        DrawLine(c+new Vector2(6.5f,6.5f),c+new Vector2(14,14),gold,3,true);
    }
}
