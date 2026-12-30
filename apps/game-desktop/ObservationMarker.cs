using Godot;
using System.Globalization;

// The loupe is a reusable, conspicuous but compact world-map affordance.
// It remains anchored to the point of interest, even when the player is still
// far away. Interaction still walks to the existing, collision-aware stand.
internal static class ObservationMarker
{
    internal static string FormatPercent(decimal percent)=>percent.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"));
    internal static readonly Vector2 MarkerSize=new(58,58);
    internal static Button Create(string caption,Action action)
    {
        var button=new ObservationButton{Name="LoupeObservation",TooltipText=caption,AccessibilityName=caption,
            Size=MarkerSize,CustomMinimumSize=MarkerSize,Visible=false};
        button.Pressed+=action;
        return button;
    }

    // Do not clamp an off-screen object to a false position. Screen-space
    // size keeps the affordance legible on both overview and close cameras.
    // The projected anchor itself determines whether the marker is onscreen.
    internal static void Place(Button button,Transform2D transform,Vector2 anchor,Vector2 viewport,
        bool available,bool completed=false,float offset=12)
    {
        var at=transform*anchor;
        button.Visible=available&&new Rect2(Vector2.Zero,viewport).HasPoint(at);
        button.Modulate=new Color(1,1,1,completed?.70f:1f);
        if(!button.Visible)return;
        var size=button.CustomMinimumSize;
        button.Position=new Vector2(Mathf.Clamp(at.X-size.X*.5f,12,Mathf.Max(12,viewport.X-size.X-12)),
            Mathf.Clamp(at.Y-size.Y-offset,105,Mathf.Max(105,viewport.Y-size.Y-12)));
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
        var center=Size*.5f;
        var c=center-new Vector2(4,4);
        var gold=new Color("ffe6a9");
        DrawCircle(center+new Vector2(0,2),28,new Color("0d0e18e8"));
        DrawCircle(center,25,new Color("283449f5"));
        DrawArc(center,25,0,Mathf.Tau,48,gold,IsHovered()||HasFocus()?3.5f:2.5f,true);
        DrawArc(c,12,0,Mathf.Tau,40,gold,3.5f,true);
        DrawLine(c+new Vector2(8.5f,8.5f),c+new Vector2(18,18),gold,5,true);
        DrawCircle(c-new Vector2(4,4),2,new Color("ffffff"));
    }
}
