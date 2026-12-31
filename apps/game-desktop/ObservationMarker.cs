using Godot;
using System.Globalization;

// The loupe is a reusable, conspicuous but compact world-map affordance.
// It remains anchored to the point of interest, even when the player is still
// far away. Interaction still walks to the existing, collision-aware stand.
internal static class ObservationMarker
{
    internal static string FormatPercent(decimal percent)=>percent.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"));
    internal static readonly Vector2 MarkerSize=new(40,40);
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
        if(button is ObservationButton loupe)loupe.SetCompleted(completed);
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
    bool completed;
    internal void SetCompleted(bool value)
    {
        if(completed==value)return;
        completed=value;QueueRedraw();
    }
    public override void _Draw()
    {
        var center=Size*.5f;
        var c=center-new Vector2(3,3);
        // Keep the 40 px input target while painting a discreet 34 px medallion.
        var ink=completed?new Color("d4dedb"):new Color("ffe6a9");
        DrawCircle(center+new Vector2(0,1.5f),18,new Color("0d0e18e8"));
        DrawCircle(center,16,new Color("283449f5"));
        DrawArc(center,16,0,Mathf.Tau,40,ink,IsHovered()||HasFocus()?2:1.4f,true);
        DrawArc(c,7.5f,0,Mathf.Tau,32,ink,2,true);
        DrawLine(c+new Vector2(5.5f,5.5f),c+new Vector2(11.5f,11.5f),ink,3,true);
        if(completed)
        {
            var badge=center+new Vector2(12,-12);
            DrawCircle(badge,6,new Color("26372f"));
            DrawPolyline([badge+new Vector2(-3,0),badge+new Vector2(-1,2),badge+new Vector2(3,-2)],new Color("d4dedb"),1.5f,true);
        }
        else DrawCircle(c-new Vector2(2.5f,2.5f),1.2f,Colors.White);
    }
}
