using Godot;

// Common logical HUD anchors. No scene owns an alternative positioning scheme.
internal static class HorizonExplorationLayout
{
    internal static readonly Rect2 MiniMap=new(1435,24,198,198);
    internal static readonly Rect2 Clock=new(1428,218,212,37);
    internal static readonly Rect2 Quest=new(1428,263,212,0);
    internal static readonly Vector2 ToastBottom=new(25,914);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Viewport,DockState> docks=new();
    private sealed class DockState
    {
        internal ulong Owner;
        internal bool Left;
    }
    // Move the entire group, not individual overlays. The opposite side stays
    // selected until the player's projected body enters that side's margin.
    // Even when the player is exactly under a corner this cannot oscillate.
    internal static bool Avoid(bool left,Vector2 foot,float questHeight)
    {
        if(!float.IsFinite(foot.X)||!float.IsFinite(foot.Y))return left;
        var body=new Rect2(foot-new Vector2(48,120),new Vector2(96,150));
        var zone=At(new Rect2(NativeUi.ExplorationTitle.Position.X,0,NativeUi.ExplorationTitle.Size.X,
            Quest.Position.Y+Mathf.Max(37,questHeight)+16),left).Grow(28);
        return body.Intersects(zone)?!left:left;
    }
    internal static Rect2 At(Rect2 right,bool left)
    {
        if(left)right.Position-=new Vector2(1396,0);
        return right;
    }
    internal static bool IsLeft(CanvasItem canvas)=>docks.GetValue(canvas.GetViewport(),_=>new DockState()).Left;
    internal static Rect2 Dock(CanvasItem canvas,Rect2 right)=>At(right,IsLeft(canvas));
    internal static void Follow(Control owner,Vector2 foot,float questHeight)
    {
        var state=docks.GetValue(owner.GetViewport(),_=>new DockState());
        if(state.Owner!=owner.GetInstanceId()){state.Owner=owner.GetInstanceId();state.Left=false;}
        state.Left=Avoid(state.Left,foot,questHeight);
    }
    internal static void DrawClock(CanvasItem c,float elapsed,NoOoluthWeather.Climate? current=null,NoOoluthWeather.Climate? next=null)
    {
        var clock=Dock(c,Clock);
        NativeUi.DrawPanel(c,clock,.90f);
        string time=WorldClock.Clock(elapsed);
        c.DrawString(Veilles.Title,clock.Position+new Vector2(57,27),time,HorizontalAlignment.Center,98,25,NativeUi.Gold);
        if(current is {} climate)DrawClimate(c,clock.Position+new Vector2(25,18),climate);
        else DrawClimate(c,clock.Position+new Vector2(25,18),WorldClock.IsNight(elapsed)?NoOoluthWeather.Climate.Darkness:NoOoluthWeather.Climate.Calm);
        if(next is {} forecast)DrawClimate(c,clock.Position+new Vector2(188,18),forecast);
    }
    static void DrawClimate(CanvasItem c,Vector2 at,NoOoluthWeather.Climate climate)
    {
        Color color=climate switch {NoOoluthWeather.Climate.Frost=>new("b4dff2"),NoOoluthWeather.Climate.Storm=>new("98c4ff"),NoOoluthWeather.Climate.Darkness=>new("bcb3ed"),NoOoluthWeather.Climate.Drought=>new("e6a16c"),NoOoluthWeather.Climate.Transition=>new("9bd4b6"),_=>NativeUi.Gold};
        switch(climate)
        {
            case NoOoluthWeather.Climate.Frost:
                for(int i=0;i<6;i++){var d=Vector2.FromAngle(i*Mathf.Tau/6);c.DrawLine(at,at+d*11,color,2,true);c.DrawLine(at+d*7,at+d*10+d.Orthogonal()*3,color,1.3f,true);c.DrawLine(at+d*7,at+d*10-d.Orthogonal()*3,color,1.3f,true);}break;
            case NoOoluthWeather.Climate.Storm:
                c.DrawArc(at-new Vector2(0,4),9,Mathf.Pi,Mathf.Tau,18,color,2,true);
                c.DrawLine(at-new Vector2(9,4),at+new Vector2(10,-4),color,2,true);
                c.DrawColoredPolygon([at+new Vector2(1,-2),at+new Vector2(-4,6),at+new Vector2(1,6),at+new Vector2(-1,13),at+new Vector2(7,3),at+new Vector2(2,3)],color);break;
            case NoOoluthWeather.Climate.Darkness:
                c.DrawCircle(at,10,color);c.DrawCircle(at+new Vector2(4,-4),9,new Color("111525"));break;
            case NoOoluthWeather.Climate.Transition:
                c.DrawArc(at,10,.4f,Mathf.Pi*1.35f,28,color,2,true);c.DrawArc(at,10,Mathf.Pi*1.4f,Mathf.Tau+.25f,22,color,2,true);
                c.DrawColoredPolygon([at+new Vector2(9,4),at+new Vector2(11,-1),at+new Vector2(5,2)],color);break;
            default:
                c.DrawCircle(at,5,color);for(int i=0;i<8;i++){var d=Vector2.FromAngle(i*Mathf.Tau/8);c.DrawLine(at+d*8,at+d*12,color,1.7f,true);}break;
        }
    }
    internal static void Verify()
    {
        if(MiniMap.Position.Y>25||MiniMap.End.Y>Clock.End.Y||Clock.End.Y>=Quest.Position.Y||NativeUi.MenuSlot.Position.Y<800||
            NativeUi.MenuSlot.Intersects(Clock)||NativeUi.ExplorationTitle.Position.Y>5||NativeUi.ExplorationTitle.End.Y>MiniMap.Position.Y+5)
            throw new InvalidOperationException("Ancres du HUD Horizon incohérentes.");
        var rightFoot=new Vector2(1520,440);
        var leftFoot=new Vector2(126,440);
        bool side=Avoid(false,rightFoot,260);
        if(!side||!Avoid(side,rightFoot,260)||!Avoid(side,new Vector2(800,440),260)||
            Avoid(side,leftFoot,260)||Avoid(false,leftFoot,260)||Avoid(false,new Vector2(1520,850),260)||
            At(Quest,true).Position.X!=At(Clock,true).Position.X||
            At(NativeUi.ExplorationTitle,true).Position.X<12)
            throw new InvalidOperationException("Le HUD doit changer de côté en bloc sans oscillation.");
        GD.Print("HORIZON_EXPLORATION_LAYOUT_OK");
    }
}
